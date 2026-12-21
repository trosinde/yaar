using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using Yaar.Application;
using Yaar.Core;
using Yaar.Core.Docs;
using Yaar.Core.Gym;
using Yaar.Manager.Core.Mvvm;

namespace Yaar.Manager.Core;

/// <summary>A step of the status ladder: draft → observe → released → deprecated.</summary>
public sealed record LadderStep(string Name, bool Reached, bool Current)
{
    /// <summary>"✓ draft" for a status the rule has passed.</summary>
    public string Label => Reached && !Current ? "✓ " + Name : Name;
}

/// <summary>A section of the rule text by heading.</summary>
public sealed record RuleSection(string Heading, string Text);

/// <summary>A test case as the detail lists it.</summary>
/// <summary>A test case as the detail lists it; <paramref name="Comment"/> is the comment of the person with its lines (shown
/// formatted below the table for the chosen case), <see cref="Reason"/> the same on one line for the table (change
/// change-finding-decision-area, D6).</summary>
public sealed record CaseRow(string Kind, string Name, string Source, string Comment)
{
    public string Reason => Yaar.Application.CommentMarkdown.Plain(Comment);
}

/// <summary>A stored measurement as the detail lists it.</summary>
public sealed record MeasurementRow(string When, string Proposal, string Models, string File);

/// <summary>The rule detail (requirement "Rule detail").</summary>
public sealed class RuleDetailViewModel : BusyViewModel
{
    public static readonly IReadOnlyList<string> Tabs = ["Overview", "Rule text", "Test cases", "Measurements", "Examples and wiki", "History"];

    private readonly ManagerContext _context;
    private readonly Project _project;
    private readonly ITrainNavigator _navigator;
    private readonly Func<ReviewSession?> _session;
    private RuleDetail? _detail;
    private CaseRow? _selectedCase;
    private EffectivenessRow? _readiness;
    private readonly string _ruleId;
    private string _tab = Tabs[0];
    private string? _message;
    private string _lastTable = "";
    private GymReport.ResultTable? _lastResult;
    private ReleaseViewModel? _release;
    private ImproveProposal? _proposal;

    public RuleDetailViewModel(ManagerContext context, Project project, string ruleId, ITrainNavigator navigator, Func<ReviewSession?> session)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(project);
        _context = context;
        _project = project;
        _navigator = navigator;
        _session = session;
        _ruleId = ruleId;
        BackCommand = new RelayCommand(() => _navigator.OpenRules());
        MeasureCommand = new RelayCommand(() => _navigator.Measure([RuleId]), () => _detail is { Cases.Count: > 0, Rule.Enabled: true });
        ReleaseCommand = new RelayCommand(() => OpenRelease(), () => NextStatus is not null);
        DemoteCommand = new AsyncCommand(DemoteAsync, () => _detail?.Rule.Status == RuleStatus.Released);
        ImproveCommand = new AsyncCommand(async () => Message = await OpenCodeLauncher.OpenAsync(_context, _project, AssistantService.ImprovePrompt(RuleId, _project.Name)).ConfigureAwait(true));
        ExamplesCommand = new AsyncCommand(WriteExamplesAsync);
        WikiCommand = new AsyncCommand(WriteWikiAsync);
        Improver = new RuleImproveService(context.Environment);
        ImproveHereCommand = new AsyncCommand(() => DiagnoseAsync(caseOnly: false), () => _detail is not null && ImproveRound <= RuleImproveService.MaxRounds);
        AcceptCommand = new AsyncCommand(AcceptAsync, () => _proposal is { HasChange: true });
        StepThreeCommand = new AsyncCommand(() => DiagnoseAsync(caseOnly: true), () => _proposal is not null && ImproveRound <= RuleImproveService.MaxRounds);
        RejectCommand = new RelayCommand(RejectProposal, () => _proposal is not null);
        foreach (var command in new[] { DemoteCommand, ExamplesCommand, WikiCommand, ImproveHereCommand, AcceptCommand, StepThreeCommand })
        {
            command.Failed += (_, ex) => Message = ex.Message;
        }

        OpenWikiCommand = new RelayCommand(() => _context.Shell.OpenUrl(WikiUrl!), () => WikiUrl is not null);
        Load();
    }

    /// <summary>Whether a model can be called; what needs one is hidden without it (decision 87).</summary>
    public ModelAccessViewModel Access => _context.Access;

    public string RuleId => _ruleId;

    /// <summary>The rule could not be read (not found, invalid); the page shows this instead.</summary>
    public string? LoadProblem { get; private set; }

    public string Title => _detail?.Rule.Title ?? "";

    /// <summary>"resources · L3 · critical · model-b · applies to **/*.cs".</summary>
    public string Facts => _detail is null ? "" : string.Join(" · ", new[]
    {
        _detail.Rule.Category, _detail.Rule.Level, GymClassify.Name(_detail.Rule.Severity), _detail.Rule.Model,
        _detail.Rule.AppliesTo.Count == 0 ? "all files" : "applies to " + string.Join(", ", _detail.Rule.AppliesTo),
        _detail.Rule.Enabled ? null : "disabled",
    }.Where(s => s is not null));

    public string Status => _detail is null ? "" : ProjectService.StatusName(_detail.Rule.Status);

    public IReadOnlyList<LadderStep> Ladder
    {
        get
        {
            var order = new[] { RuleStatus.Draft, RuleStatus.Observe, RuleStatus.Released, RuleStatus.Deprecated };
            var index = _detail is null ? -1 : Array.IndexOf(order, _detail.Rule.Status);
            return [.. order.Select((s, i) => new LadderStep(ProjectService.StatusName(s), i <= index, i == index))];
        }
    }

    /// <summary>The status a release would set: observe for a draft, released for observe; null otherwise.</summary>
    public RuleStatus? NextStatus => _detail is null ? null : _detail.Rule.Status switch
    {
        RuleStatus.Draft when _detail.Rule.Enabled => RuleStatus.Observe,
        RuleStatus.Observe => RuleStatus.Released,
        _ => null,
    };

    /// <summary>"Release as observe" or "Release as released".</summary>
    public string ReleaseLabel => NextStatus is { } next ? "Release as " + ProjectService.StatusName(next) : "Release";

    /// <summary>"ready for released · checked on 12 pull requests · precision 92 %", or what is missing; null for a rule that
    /// is not in observe and until it is read (change show-ready-for-released).</summary>
    public string? ReadinessText => _readiness?.ReadinessText;

    public bool IsReady => _readiness?.Ready == true;

    /// <summary>Reads the readiness after the page is shown; opening a release does not wait for it.</summary>
    public Task Judging { get; private set; } = Task.CompletedTask;

    private async Task JudgeAsync(RuleDetail? detail)
    {
        EffectivenessRow? readiness = null;
        if (detail is { Rule: { Status: RuleStatus.Observe, Enabled: true } } && _session() is { } session)
        {
            readiness = (await Task.Run(session.Readiness).ConfigureAwait(true)).GetValueOrDefault(RuleId);
        }

        if (ReferenceEquals(detail, _detail))
        {
            _readiness = readiness;
            OnPropertyChanged(nameof(ReadinessText));
            OnPropertyChanged(nameof(IsReady));
        }
    }

    /// <summary>The release of the review phase; shown in the header.</summary>
    public static string TryOnPullRequest => "Try on a pull request: Improve in OpenCode (skill yaar-improve)";

    public string Tab
    {
        get => _tab;
        set => Set(ref _tab, Tabs.Contains(value) ? value : Tabs[0]);
    }

    public IReadOnlyList<RuleSection> Sections => _detail is null ? [] : [.. _detail.Rule.Sections.Select(s => new RuleSection(s.Key, s.Value.Trim()))];

    public string Text => _detail?.Text ?? "";

    public ObservableCollection<CaseRow> Cases { get; } = [];

    /// <summary>The case chosen in "Test cases"; its comment is shown formatted below the table.</summary>
    public CaseRow? SelectedCase
    {
        get => _selectedCase;
        set => Set(ref _selectedCase, value);
    }

    public ObservableCollection<MeasurementRow> Measurements { get; } = [];

    /// <summary>The newest measurement as a text table (boxes per case and model).</summary>
    public string LastMeasurement
    {
        get => _lastTable;
        private set => Set(ref _lastTable, value);
    }

    /// <summary>The newest measurement as a table (change-review-pages-to-design 1.6): lines above and below, columns
    /// and rows as the core reads them; null without a measurement.</summary>
    public GymReport.ResultTable? LastTable
    {
        get => _lastResult;
        private set => Set(ref _lastResult, value);
    }

    public ObservableCollection<RuleCommit> History { get; } = [];

    /// <summary>The release panel when open.</summary>
    public ReleaseViewModel? Release
    {
        get => _release;
        private set => Set(ref _release, value);
    }

    public string? Message
    {
        get => _message;
        private set => Set(ref _message, value);
    }

    public RelayCommand BackCommand { get; }

    public RelayCommand MeasureCommand { get; }

    public RelayCommand ReleaseCommand { get; }

    public AsyncCommand DemoteCommand { get; }

    public AsyncCommand ImproveCommand { get; }

    public AsyncCommand ExamplesCommand { get; }

    /// <summary>"Improve" without OpenCode (change add-rule-improve, decision 118).</summary>
    public RuleImproveService Improver { get; }

    /// <summary>Asks the model for a proposal: overlap, too narrow or too broad, or the case.</summary>
    public AsyncCommand ImproveHereCommand { get; }

    /// <summary>Writes the proposal and measures the rule again in the gym.</summary>
    public AsyncCommand AcceptCommand { get; }

    /// <summary>"Reject · go to step 3": the text stays, the model proposes a case.</summary>
    public AsyncCommand StepThreeCommand { get; }

    /// <summary>Drops the proposal; nothing changes.</summary>
    public RelayCommand RejectCommand { get; }

    /// <summary>The round the next proposal would be, 1 to 3.</summary>
    public int ImproveRound => RuleImproveService.NextRound(_project.Rules, _ruleId);

    /// <summary>"Improve · ≈ 0.01 USD", or "Improve"; after three rounds what to do instead.</summary>
    public string ImproveLabel
    {
        get
        {
            if (_detail is null)
            {
                return "Improve";
            }

            if (ImproveRound > RuleImproveService.MaxRounds)
            {
                return "Improve · 3 rounds done";
            }

            var estimate = Improver.Estimate(_project.Rules, _ruleId);
            return estimate.Usd is { } usd ? string.Create(CultureInfo.InvariantCulture, $"Improve · ≈ {usd:0.00} USD") : "Improve";
        }
    }

    /// <summary>The open proposal; null when none is open.</summary>
    public ImproveProposal? Proposal
    {
        get => _proposal;
        private set
        {
            if (Set(ref _proposal, value))
            {
                foreach (var name in new[] { nameof(HasProposal), nameof(ProposalHeading), nameof(ProposalCase), nameof(ImproveLabel) })
                {
                    OnPropertyChanged(name);
                }

                AcceptCommand.Refresh();
                StepThreeCommand.Refresh();
                RejectCommand.Refresh();
                ImproveHereCommand.Refresh();
            }
        }
    }

    public bool HasProposal => _proposal is not null;

    /// <summary>"Round 1 of 3 · Step 2 · too broad".</summary>
    public string? ProposalHeading => _proposal is null ? null
        : string.Create(CultureInfo.InvariantCulture, $"Round {_proposal.Round} of {RuleImproveService.MaxRounds} · {_proposal.Step}");

    /// <summary>The proposed case as text, or null.</summary>
    public string? ProposalCase => _proposal?.Case is { } proposed
        ? $"Case \"{proposed.Name}\" ({(proposed.Expect == Expectation.Finding ? "bad" : "good")}, {proposed.File})\n{proposed.Code.TrimEnd('\n')}"
        : null;

    public AsyncCommand WikiCommand { get; }

    /// <summary>Opens the release panel for the next status.</summary>
    public void OpenRelease()
    {
        if (NextStatus is { } next && _detail is not null)
        {
            var release = new ReleaseViewModel(_context, _project, _detail, next);
            release.Released += (_, _) =>
            {
                Release = null;
                Message = release.Result;
                Load();
            };
            release.Cancelled += (_, _) => Release = null;
            Release = release;
        }
    }

    /// <summary>Reads rule, cases, measurements and history again, in the background.</summary>
    public void Load() => Loading = LoadAsync();

    private sealed record Loaded(RuleDetail? Detail, string? Problem, GymShowResult? List, GymReport.ResultTable? Table, IReadOnlyList<RuleCommit> History,
        string WikiPage = "", string? WikiUrl = null);

    /// <summary>The wiki page of the rule as it is published (owner test 19.12.2026: the tab showed only buttons).</summary>
    public string WikiPage { get; private set; } = "";

    /// <summary>The page in Azure DevOps, from <c>wiki.pageUrl</c>; null until the wiki is published.</summary>
    public string? WikiUrl { get; private set; }

    public bool HasWikiUrl => WikiUrl is not null;

    public RelayCommand OpenWikiCommand { get; }

    /// <summary>"The rule has no examples yet …" when the section <c>## Examples</c> is missing or empty.</summary>
    public string ExamplesNote => _detail is null ? ""
        : _detail.Rule.Sections.TryGetValue(RuleExamples.Section, out var examples) && examples.Trim().Length > 0 ? ""
        : "This rule has no examples yet. They come from the first synthetic bad and good case with code under Test cases; "
            + "\"Update wiki\" on the rules page writes them and publishes the page.";

    private Task LoadAsync()
    {
        var root = _project.Rules;
        var id = _ruleId;
        return LoadLatest("Reading " + id + " …", () =>
        {
            RuleDetail detail;
            try
            {
                detail = TrainService.Detail(root, id);
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException)
            {
                _context.Log.Warning("rules", id + " not readable", ex);
                return new Loaded(null, ex.Message, null, null, []);
            }

            var list = _context.Gym.Show(root, id, list: true, modelsFile: null);
            var table = list.Files.Count > 0 ? _context.Gym.Show(root, id, list: false, modelsFile: null).Table : null;
            var page = RuleDocsService.Page(root, detail.Rule);
            return new Loaded(detail, null, list, table, _context.Train.History(root, detail.Rule),
                page.Text, page.Url);
        }, Apply);
    }

    private void Apply(Loaded loaded)
    {
        _detail = loaded.Detail;
        LoadProblem = loaded.Problem;
        Cases.Clear();
        foreach (var testCase in loaded.Detail?.Cases ?? [])
        {
            Cases.Add(new CaseRow(testCase.Expect == Expectation.Finding ? "bad" : "good", testCase.Name,
                testCase.PullRequest is { } pr ? $"pull request {pr.Ref} ({pr.Base}..{pr.Head})" : "dry run" + (testCase.File is null ? "" : " · " + testCase.File), testCase.Reason ?? ""));
        }

        Measurements.Clear();
        if (loaded.List is { } list)
        {
            foreach (var (stored, file) in list.History.Zip(list.Files))
            {
                Measurements.Add(new MeasurementRow(
                    stored.Started.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                    stored.Proposal is null ? "no model passed" : "✓ " + stored.Proposal,
                    string.Join(", ", stored.Models.Select(m => m.Id)), file));
            }
        }

        LastMeasurement = loaded.Table is { } table ? Render(table) : "";
        LastTable = loaded.Table;
        WikiPage = loaded.WikiPage;
        WikiUrl = loaded.WikiUrl;
        OpenWikiCommand.Refresh();
        History.Clear();
        foreach (var commit in loaded.History)
        {
            History.Add(commit);
        }

        foreach (var name in new[] { nameof(LoadProblem), nameof(Title), nameof(Facts), nameof(Status), nameof(Ladder), nameof(NextStatus), nameof(ReleaseLabel), nameof(Sections), nameof(Text), nameof(WikiPage), nameof(WikiUrl), nameof(HasWikiUrl), nameof(ExamplesNote) })
        {
            OnPropertyChanged(name);
        }

        MeasureCommand.Refresh();
        ReleaseCommand.Refresh();
        DemoteCommand.Refresh();
        Proposal = loaded.Detail is null ? null : Improver.Proposal(_project.Rules, _ruleId);
        OnPropertyChanged(nameof(ImproveLabel));
        ImproveHereCommand.Refresh();
        Judging = JudgeAsync(loaded.Detail);
    }

    private async Task DiagnoseAsync(bool caseOnly)
    {
        var root = _project.Rules;
        var id = _ruleId;
        var improver = Improver;
        Message = null;
        var proposal = await _context.Jobs.Run((caseOnly ? "Propose a case for " : "Improve ") + id,
            (_, cancel) => improver.Diagnose(root, id, caseOnly, DateTimeOffset.Now, cancel), canStop: true);
        Proposal = proposal;
        if (!proposal.HasChange)
        {
            Message = "The model proposes no change. Try \"Reject · go to step 3\" for a case, or decide yourself.";
        }
    }

    private async Task AcceptAsync()
    {
        var root = _project.Rules;
        var id = _ruleId;
        var improver = Improver;
        var accepted = await Task.Run(() => improver.Accept(root, id, DateOnly.FromDateTime(DateTime.Now))).ConfigureAwait(true);
        Proposal = null;
        Message = "Written and recorded in improvements.md. Measuring again.";
        _context.Log.Info("improve", accepted.Record);
        _navigator.Measure([id]);
    }

    private void RejectProposal()
    {
        Improver.Reject(_project.Rules, _ruleId);
        Proposal = null;
        Message = "Proposal dropped; nothing changed.";
    }

    /// <summary>A result table as aligned text: lines above, header, rows, lines below.</summary>
    public static string Render(GymReport.ResultTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        var widths = table.Columns.Select((c, i) => Math.Max(c.Length, table.Rows.Select(r => i < r.Length ? r[i].Length : 0).DefaultIfEmpty(0).Max())).ToArray();
        var text = new StringBuilder();
        foreach (var line in table.Above)
        {
            text.AppendLine(line);
        }

        text.AppendLine(string.Join("  ", table.Columns.Select((c, i) => c.PadRight(widths[i]))).TrimEnd());
        foreach (var row in table.Rows)
        {
            text.AppendLine(string.Join("  ", row.Select((c, i) => i < widths.Length ? c.PadRight(widths[i]) : c)).TrimEnd());
        }

        foreach (var line in table.Below)
        {
            text.AppendLine(line);
        }

        return text.ToString().TrimEnd();
    }

    private async Task DemoteAsync()
    {
        if (!_context.Shell.Confirm($"Demote {RuleId} to observe? Findings are shown, never posted by themselves. No measurement is needed."))
        {
            return;
        }

        var root = _project.Rules;
        var id = RuleId;
        var outcome = await _context.Jobs.Run("Demote " + id, (_, _) => _context.Gym.Release(root, id, RuleStatus.Observe, null, null, null, commit: true));
        _context.Log.Info("release", $"{id} demoted to observe: {outcome.Message}");
        Message = outcome.Message;
        await LoadAsync();
    }

    private async Task WriteExamplesAsync()
    {
        var (root, id) = (_project.Rules, RuleId);
        var result = (await InBackground("Writing examples …", () => RuleDocsService.WriteExamples(root, id)))[0];
        Message = result.Outcome switch
        {
            ExamplesOutcome.Written => $"Examples written from '{result.Bad}' and '{result.Good}'.",
            ExamplesOutcome.Unchanged => "Examples are up to date.",
            ExamplesOutcome.MissingBad => "No synthetic bad case with code: add one first.",
            ExamplesOutcome.MissingGood => "No synthetic good case with code: add one first.",
            _ => "No synthetic cases with code: add a bad and a good one first.",
        };
        _context.Log.Info("docs", $"{RuleId}: examples {result.Outcome}");
        await LoadAsync();
    }

    private async Task WriteWikiAsync()
    {
        var root = _project.Rules;
        var wiki = await InBackground("Writing wiki pages …", () => RuleDocsService.WriteWiki(root));
        Message = string.Create(CultureInfo.InvariantCulture,
            $"Wiki: {wiki.Written.Count} pages written, {wiki.Unchanged} unchanged, {wiki.Removed.Count} removed in {wiki.Folder}.");
        _context.Log.Info("docs", $"{_project.Name}: {Message}");
    }
}
