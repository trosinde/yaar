using System.Collections.ObjectModel;
using System.Globalization;
using Yaar.Application;
using Yaar.Core;
using Yaar.Core.Gym;
using Yaar.Manager.Core.Mvvm;

namespace Yaar.Manager.Core;

/// <summary>How a measurement ended (requirement "Gym page").</summary>
public enum MeasurementState
{
    Preparing,
    Running,
    Passed,
    NoModelPassed,
    Incomplete,
    Stopped,
    Failed,
}

/// <summary>A model row of the live table: one cell per case, then the result columns.</summary>
public sealed class ModelRowViewModel(string model, IEnumerable<CaseCell> cells) : ObservableObject
{
    private string _status = "waiting";
    private string _result = "";

    public string Model { get; } = model;

    public IReadOnlyList<CaseCell> Cells { get; } = [.. cells];

    /// <summary>"waiting", "running", "gate 1 passed", "gate 1 failed", "incomplete", "not measured: …".</summary>
    public string Status
    {
        get => _status;
        internal set => Set(ref _status, value);
    }

    /// <summary>"95 % · 0.004 USD · 0.8 s" after the measurement.</summary>
    public string Result
    {
        get => _result;
        internal set => Set(ref _result, value);
    }

    /// <summary>The model is done: runs still waiting were skipped.</summary>
    internal void Skip(string? reason)
    {
        foreach (var cell in Cells)
        {
            cell.Skip(reason);
        }
    }
}

/// <summary>One measurement of the gym page: live table, progress, stop and its ending with the next step.</summary>
public sealed class MeasurementViewModel : ObservableObject, IDisposable
{
    private const int LogLines = 8;
    private readonly ManagerContext _context;
    private readonly Project _project;
    private readonly ITrainNavigator _navigator;
    private readonly CancellationTokenSource _stop = new();
    private MeasurementState _state = MeasurementState.Preparing;
    private string _progress = "preparing …";
    private double _fraction;
    private string? _ending;
    private string? _proposal;
    private string? _message;

    public MeasurementViewModel(ManagerContext context, Project project, string ruleId, ITrainNavigator navigator)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(project);
        _context = context;
        _project = project;
        _navigator = navigator;
        RuleId = ruleId;
        StopCommand = new RelayCommand(Stop, () => _state is MeasurementState.Preparing or MeasurementState.Running);
        ReleaseCommand = new RelayCommand(() => _navigator.OpenRule(RuleId, release: true), () => _state == MeasurementState.Passed);
        ImproveCommand = new AsyncCommand(
            async () => Message = await OpenCodeLauncher.OpenAsync(_context, _project, AssistantService.ImprovePrompt(RuleId, _project.Name)).ConfigureAwait(true),
            () => _state == MeasurementState.NoModelPassed);
        AgainCommand = new RelayCommand(() => _navigator.Measure([RuleId]), () => _state is MeasurementState.Incomplete or MeasurementState.Stopped or MeasurementState.Failed);
    }

    /// <summary>Whether a model can be called; what needs one is hidden without it (decision 87).</summary>
    public ModelAccessViewModel Access => _context.Access;

    public string RuleId { get; }

    public string Title { get; private set; } = "";

    /// <summary>"3 cases · 5 runs · 2 models = up to 30 calls · cheapest first".</summary>
    public string Plan { get; private set; } = "";

    public ObservableCollection<string> Cases { get; } = [];

    public ObservableCollection<ModelRowViewModel> Models { get; } = [];

    /// <summary>The last progress lines: "[12/30] model-b · good: logged · run 2/5 · clean · 0.8 s".</summary>
    public ObservableCollection<string> Log { get; } = [];

    public MeasurementState State
    {
        get => _state;
        private set
        {
            if (Set(ref _state, value))
            {
                OnPropertyChanged(nameof(IsRunning));
                OnPropertyChanged(nameof(IsPreparing));
                StopCommand.Refresh();
                ReleaseCommand.Refresh();
                ImproveCommand.Refresh();
                AgainCommand.Refresh();
            }
        }
    }

    public bool IsRunning => _state is MeasurementState.Preparing or MeasurementState.Running;

    /// <summary>Calls done of all calls, 0 to 1 (change add-manager-progress-ring).</summary>
    public double Fraction
    {
        get => _fraction;
        private set => Set(ref _fraction, value);
    }

    /// <summary>True while the cases are read and no call is done yet: the bar runs without an amount.</summary>
    public bool IsPreparing => _state == MeasurementState.Preparing;

    /// <summary>"12 / 30 calls · about 1 min".</summary>
    public string Progress
    {
        get => _progress;
        private set => Set(ref _progress, value);
    }

    /// <summary>"Passed · model-b", "No model passed · bad 2/5", "Incomplete · 3 runs not done", "Stopped".</summary>
    public string? Ending
    {
        get => _ending;
        private set => Set(ref _ending, value);
    }

    /// <summary>The proposed model when one passed.</summary>
    public string? Proposal
    {
        get => _proposal;
        private set => Set(ref _proposal, value);
    }

    public string? Message
    {
        get => _message;
        private set => Set(ref _message, value);
    }

    public RelayCommand StopCommand { get; }

    public RelayCommand ReleaseCommand { get; }

    public AsyncCommand ImproveCommand { get; }

    public RelayCommand AgainCommand { get; }

    public void Dispose() => _stop.Dispose();

    /// <summary>Publish the result through a pull request when the measurement ends (change add-direct-push); off when the
    /// gym page publishes several measurements at once.</summary>
    public bool PublishAfter { get; set; } = true;

    /// <summary>Prepares and runs the measurement as a job; ends with one of the endings and never throws.</summary>
    public async Task RunAsync()
    {
        var root = _project.Rules;
        var id = RuleId;
        var gym = _context.Gym;
        var parallel = (_context.Settings.Automation ?? new()).Parallel;
        var dispatcher = _context.Dispatcher;
        var publish = PublishAfter;
        string? published = null;
        try
        {
            var result = await _context.Jobs.Run("Measure " + id, (step, jobToken) =>
            {
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(jobToken, _stop.Token);
                var events = new EventSink(e =>
                {
                    dispatcher.Post(() => OnEvent(e));
                    if (StepOf(e) is { } text)
                    {
                        if (e is GymRunFinished finished && finished.Total > 0)
                        {
                            step.Report(text, (double)finished.Done / finished.Total);
                        }
                        else
                        {
                            step.Report(text);
                        }
                    }
                });
                step.Report("preparing …");
                var prepared = gym.Prepare(new GymMeasureRequest(root, id, Parallel: parallel));
                if (prepared.Measurement is not { } measurement)
                {
                    throw new InvalidOperationException(string.Join(" ", new[] { prepared.Error }.Concat(prepared.Problems).Where(s => s is not null)));
                }

                using (measurement)
                {
                    dispatcher.Post(() => Start(measurement));
                    var measured = gym.Run(measurement, events, linked.Token);
                    var file = GymService.SaveResult(measurement, measured);
                    _context.Log.Info("gym", $"{id}: result {file}; proposal {measured.Proposal?.Model.Id ?? "none"}");
                    if (publish)
                    {
                        // One pull request per measurement (change add-direct-push, design D3); never fails the measurement.
                        step.Report("publishing the result …");
                        var outcome = _context.Publish.Publish(_project, PublishService.ResultFiles(root, [id]), "yaar gym: " + id,
                            $"Gym result of {id}, proposal {measured.Proposal?.Model.Id ?? "none"}. Opened by YAAR; completes by itself.", cancel: linked.Token);
                        published = outcome.Text;
                        _context.Log.Info("gym", $"{id}: {outcome.Text}");
                    }

                    return measured;
                }
            }, canStop: true);
            Finish(result);
            if (published is not null)
            {
                Message = published;
            }
        }
        catch (OperationCanceledException)
        {
            SkipAll("stopped");
            State = MeasurementState.Stopped;
            Ending = "Stopped · nothing saved";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Any other failure of the run: the job registry logged it with the stack; the page shows the reason.
            SkipAll(null);
            State = MeasurementState.Failed;
            Ending = "Not measured · " + ex.Message;
        }
    }

    public void Stop()
    {
        try
        {
            _stop.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // already done
        }

        Progress = "stopping …";
    }

    private void Start(GymMeasurement measurement)
    {
        Title = $"{measurement.Rule.Id} {measurement.Rule.Title}";
        Plan = string.Create(CultureInfo.InvariantCulture,
            $"{measurement.Cases.Count} cases · {measurement.Request.Runs} runs · {measurement.Models.Count} models = up to {measurement.Total} calls · cheapest first");
        Cases.Clear();
        foreach (var testCase in measurement.Cases)
        {
            Cases.Add(testCase.Name);
        }

        Models.Clear();
        foreach (var model in GymMeasure.CheapestFirst(measurement.Models))
        {
            Models.Add(new ModelRowViewModel(model.Id, measurement.Cases.Select(c => new CaseCell(c.Name, measurement.Request.Runs))));
        }

        State = MeasurementState.Running;
        Progress = string.Create(CultureInfo.InvariantCulture, $"0 / {measurement.Total} calls");
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Plan));
    }

    /// <summary>Applies one event of the measurement; public for tests.</summary>
    public void OnEvent(GymEvent gymEvent)
    {
        switch (gymEvent)
        {
            case GymRunFinished finished:
                var run = finished.Run;
                if (Models.FirstOrDefault(m => m.Model == run.Model) is { } row)
                {
                    // The models run one after the other: an earlier one with open boxes was stopped early.
                    foreach (var done in Models.TakeWhile(m => m != row).Where(m => m.Status == "running"))
                    {
                        done.Status = done.Cells.Any(c => c.IsOpen) ? "stopped early" : "measured";
                        done.Skip(null);
                    }

                    row.Status = "running";
                    row.Cells.FirstOrDefault(c => c.Case == run.Case)?.Set(run.Run,
                        run.Unavailable ? RunState.NotReached : run.Hit ? RunState.Hit : RunState.Miss);
                }

                Fraction = finished.Total > 0 ? (double)finished.Done / finished.Total : 0;
                Progress = string.Create(CultureInfo.InvariantCulture,
                    $"{finished.Done} / {finished.Total} calls{(finished.Left is { } left ? " · about " + Minutes(left) : "")}");
                AddLog(string.Create(CultureInfo.InvariantCulture,
                    $"[{finished.Done}/{finished.Total}] {run.Model} · {run.Case} · run {run.Run}/{run.Runs} · {(run.Unavailable ? "not run" : run.Hit ? "did what it should" : "did not")} · {run.Duration.TotalSeconds:0.0} s{(run.Error is null ? "" : " · " + run.Error)}"));
                break;
            case GymCasePreparing preparing:
                AddLog("reading the pull request of '" + preparing.Case.Name + "' …");
                break;
            case GymCacheMessage cache:
                AddLog(cache.Message);
                break;
        }
    }

    private void Finish(MeasureResult result)
    {
        foreach (var model in result.Models)
        {
            if (Models.FirstOrDefault(m => m.Model == model.Model.Id) is not { } row)
            {
                continue;
            }

            row.Skip(model.SkipReason);
            row.Status = model.Cases.Count == 0 ? model.Note ?? "not measured"
                : model.Incomplete ? "incomplete"
                : "gate 1 " + (model.PassesGate1 ? "passed" : "failed") + (model.Note is null ? "" : " · " + model.Note);
            row.Result = model.Cases.Count == 0 ? "" : string.Create(CultureInfo.InvariantCulture,
                $"{model.Percent} % · {(model.CostUsd is { } cost ? cost.ToString("0.000", CultureInfo.InvariantCulture) + " USD" : "no price")} · {model.MeanSeconds:0.0} s");
        }

        if (result.Proposal is { } proposal)
        {
            Proposal = proposal.Model.Id;
            State = MeasurementState.Passed;
            Ending = "Passed · " + proposal.Model.Id;
        }
        else if (result.Models.Any(m => m.Incomplete))
        {
            State = MeasurementState.Incomplete;
            Ending = string.Create(CultureInfo.InvariantCulture,
                $"Incomplete · {result.Models.Sum(m => m.UnavailableRuns)} runs could not reach the model");
        }
        else
        {
            State = MeasurementState.NoModelPassed;
            Ending = "No model passed gate 1";
        }

        Progress = "done";
    }

    private void SkipAll(string? reason)
    {
        foreach (var row in Models)
        {
            row.Skip(reason);
        }
    }

    private void AddLog(string line)
    {
        Log.Add(line);
        while (Log.Count > LogLines)
        {
            Log.RemoveAt(0);
        }
    }

    /// <summary>The job's step for an event: "12 / 40 calls · about 2 min left", or the cache message.</summary>
    public static string? StepOf(GymEvent gymEvent) => gymEvent switch
    {
        GymRunFinished f => string.Create(CultureInfo.InvariantCulture,
            $"{f.Done} / {f.Total} calls{(f.Left is { } left ? " · about " + Minutes(left) + " left" : "")}"),
        GymCacheMessage c => c.Message,
        _ => null,
    };

    private static string Minutes(TimeSpan left) => left.TotalMinutes < 1
        ? string.Create(CultureInfo.InvariantCulture, $"{Math.Max(1, (int)left.TotalSeconds)} s")
        : string.Create(CultureInfo.InvariantCulture, $"{(int)Math.Round(left.TotalMinutes)} min");

    private sealed class EventSink(Action<GymEvent> report) : IProgress<GymEvent>
    {
        public void Report(GymEvent value) => report(value);
    }
}

/// <summary>A line of the measurement list: running ones and those of the last day.</summary>
public sealed record MeasurementLine(string Rule, string State, string Detail);

/// <summary>"Train › Gym" (requirements "Gym page" and "Measure untested").</summary>
public sealed class GymPageViewModel : BusyViewModel
{
    private readonly ManagerContext _context;
    private readonly Func<Project?> _project;
    private readonly Func<ReviewSession?> _session;
    private readonly ITrainNavigator _navigator;
    private MeasurementViewModel? _current;
    private string? _message;
    private string _measuredText = "";
    private string _openPullRequests = "";

    public GymPageViewModel(ManagerContext context, Func<Project?> project, ITrainNavigator navigator, Func<ReviewSession?> session)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        _project = project;
        _session = session;
        _navigator = navigator;
        ShowCommand = new RelayCommand(m => Current = m as MeasurementViewModel, m => m is MeasurementViewModel);
        OpenRuleCommand = new RelayCommand(r => _navigator.OpenRule(((RuleRowViewModel)r!).Row.Id), r => r is RuleRowViewModel);
        CloseCurrentCommand = new RelayCommand(() => Current = null);
        MeasureUntestedCommand = new AsyncCommand(MeasureUntestedAsync, () => _project() is not null);
        MeasureUntestedCommand.Failed += (_, ex) => Message = ex.Message;
        ModelSettings = new GymModelSettingsViewModel(context, project, Refresh);
        Refresh();
    }

    /// <summary>Whether a model can be called; what needs one is hidden without it (decision 87).</summary>
    public ModelAccessViewModel Access => _context.Access;

    /// <summary>Measurements started in this manager, newest first.</summary>
    public ObservableCollection<MeasurementViewModel> Measurements { get; } = [];

    /// <summary>Measurements of the rule folder from the status files (also those of the command line).</summary>
    public ObservableCollection<MeasurementLine> Recent { get; } = [];

    /// <summary>Every rule with its last measurement from the rule repository, newest first (owner test 19.12.2026: the
    /// page showed only what ran in the last day on this computer).</summary>
    public ObservableCollection<RuleRowViewModel> Measured { get; } = [];

    /// <summary>"12 of 40 rules measured".</summary>
    public string MeasuredText
    {
        get => _measuredText;
        private set => Set(ref _measuredText, value);
    }

    /// <summary>Pull requests YAAR opened into the rule branch that are still active, with what blocks them (change
    /// add-direct-push, design D4); empty when none.</summary>
    public string OpenPullRequests
    {
        get => _openPullRequests;
        private set => Set(ref _openPullRequests, value);
    }

    public RelayCommand OpenRuleCommand { get; }

    /// <summary>Back to the overview after a measurement has ended.</summary>
    public RelayCommand CloseCurrentCommand { get; }

    /// <summary>The gym models and the default model, shown and chosen on the page (decision 69).</summary>
    public GymModelSettingsViewModel ModelSettings { get; }

    public MeasurementViewModel? Current
    {
        get => _current;
        set => Set(ref _current, value);
    }

    public string? Message
    {
        get => _message;
        private set => Set(ref _message, value);
    }

    public RelayCommand ShowCommand { get; }

    public AsyncCommand MeasureUntestedCommand { get; }

    /// <summary>The question before "Measure untested".</summary>
    public static string UntestedQuestion(IReadOnlyList<UntestedRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var again = rules.Count(r => r.Again);
        return (again == 0 ? "" : string.Create(CultureInfo.InvariantCulture, $"{again} of these rules {(again == 1 ? "was" : "were")} measured with an older prompt of YAAR.\n\n"))
            + string.Create(CultureInfo.InvariantCulture,
            $"Measure {rules.Count} rules ({string.Join(", ", rules.Select(r => r.RuleId))}) with up to {rules.Sum(r => r.Calls)} model calls?");
    }

    /// <summary>Reads the status files and the gym models of the current project in the background.</summary>
    public void Refresh()
    {
        if (_project() is not { } project || !Directory.Exists(project.Rules))
        {
            Recent.Clear();
            Measured.Clear();
            MeasuredText = "";
            ModelSettings.Clear();
            return;
        }

        var publish = _context.Publish;
        Loading = LoadLatest("Reading measurements …", () =>
            (status: _context.Gym.Status(project.Rules, null), config: RuleConfigFile.Load(project.Rules),
                rows: ProjectService.Overview(project.Rules, activeOnly: false).Rows, open: publish.Open()), loaded =>
        {
            _context.Waiting.Take(project.Name, loaded.rows);
            OpenPullRequests = loaded.open.Count == 0 ? "" : "Waiting to complete: " + string.Join(" · ", loaded.open.Select(p =>
                string.Create(CultureInfo.InvariantCulture, $"pull request {p.Id} ({p.Title}){(p.Blocking is { Count: > 0 } b ? " – " + string.Join(", ", b) : "")}")));
            Measured.Clear();
            foreach (var (row, i) in loaded.rows.Select((r, i) => (r, i)).Where(x => x.r.Measured is not null)
                .OrderByDescending(x => x.r.Measured, StringComparer.Ordinal).ThenBy(x => x.r.Id, StringComparer.Ordinal))
            {
                Measured.Add(new RuleRowViewModel(row, i + 1, _context.Access.IsAvailable));
            }

            MeasuredText = string.Create(CultureInfo.InvariantCulture, $"{Measured.Count} of {loaded.rows.Count} rules measured");
            Recent.Clear();
            foreach (var run in loaded.status.OrderByDescending(r => r.Updated))
            {
                Recent.Add(new MeasurementLine(run.Rule, run.Shown, run.Shown == GymRuns.Running
                    ? string.Create(CultureInfo.InvariantCulture, $"{run.Done} / {run.Total} calls")
                    : run.Updated.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture) + (run.Proposal is { } p ? " · proposal " + p : "")));
            }

            ModelSettings.Show(project.Rules, loaded.config.Gym.Models, loaded.config.DefaultModel);
            Judging = _session()?.JudgeAsync([.. Measured]) ?? Task.CompletedTask;
        });
    }

    /// <summary>Reads how ready the measured observe rules are, as on the page Rules.</summary>
    public Task Judging { get; private set; } = Task.CompletedTask;

    /// <summary>Measures the rules one after the other; the first one is shown.</summary>
    public async Task MeasureAsync(IReadOnlyList<string> ruleIds)
    {
        ArgumentNullException.ThrowIfNull(ruleIds);
        if (_project() is not { } project)
        {
            Message = "No project.";
            return;
        }

        var measured = new List<string>();
        foreach (var id in ruleIds)
        {
            var measurement = new MeasurementViewModel(_context, project, id, _navigator) { PublishAfter = ruleIds.Count == 1 };
            Measurements.Insert(0, measurement);
            Current = measurement;
            await measurement.RunAsync();
            Refresh();
            if (measurement.State == MeasurementState.Stopped)
            {
                Message = "Stopped; the remaining rules were not measured.";
                break;
            }

            if (measurement.State is not MeasurementState.Failed)
            {
                measured.Add(id);
            }
        }

        if (ruleIds.Count > 1 && measured.Count > 0)
        {
            // One pull request for all results of the batch (change add-direct-push, design D3).
            var publish = _context.Publish;
            var files = PublishService.ResultFiles(project.Rules, measured);
            var outcome = await _context.Jobs.Run("Publish gym results", (step, token) =>
            {
                step.Report("publishing …");
                return publish.Publish(project, files, $"yaar gym: {measured.Count} results",
                    "Gym results of " + string.Join(", ", measured) + ". Opened by YAAR; completes by itself.", cancel: token);
            });
            _context.Log.Info("gym", outcome.Text);
            Message = (Message is null ? "" : Message + " ") + outcome.Text;
            Refresh();
        }
    }

    private async Task MeasureUntestedAsync()
    {
        var project = _project()!;
        var untested = await InBackground("Finding untested rules …", () => TrainService.Untested(project.Rules));
        if (untested.Count == 0)
        {
            Message = "Every rule with cases has a measurement.";
            return;
        }

        if (!_context.Shell.Confirm(UntestedQuestion(untested)))
        {
            return;
        }

        _context.Log.Info("gym", "measure untested: " + string.Join(", ", untested.Select(u => u.RuleId)));
        await MeasureAsync([.. untested.Select(u => u.RuleId)]);
    }
}
