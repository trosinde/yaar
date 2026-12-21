using System.Globalization;
using Yaar.Core.Review;
using Yaar.Manager.Core.Mvvm;

namespace Yaar.Manager.Core;

/// <summary>"Report a missed problem …" of a pull request (requirement "Missed problem", change change-finding-decision-area,
/// D4): a rule of the review, a file, an optional line and what the rule missed become a bad case. Opened from the bar of
/// "Going through findings" and from a reviewed pull request in "Open pull requests", also one without findings.</summary>
public sealed class MissedProblemViewModel : ObservableObject
{
    private readonly ManagerContext _context;
    private readonly ReviewSession _session;
    private string _rule;
    private string _file = "";
    private string _line = "";
    private string _comment = "";
    private string? _message;

    public MissedProblemViewModel(ManagerContext context, ReviewSession session, ReviewResult review)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(review);
        _context = context;
        _session = session;
        PullRequest = review.PullRequest;
        Rules = [.. review.Rules.Order(StringComparer.Ordinal)];
        _rule = Rules.Count > 0 ? Rules[0] : "";
        AddCommand = new AsyncCommand(AddAsync, () => _rule.Length > 0 && _file.Length > 0 && _comment.Trim().Length > 0);
        AddCommand.Failed += (_, ex) => Message = ex.Message;
    }

    /// <summary>The pull request the missed problem belongs to.</summary>
    public int PullRequest { get; }

    /// <summary>"Report a missed problem in #42".</summary>
    public string Title => string.Create(CultureInfo.InvariantCulture, $"Report a missed problem in #{PullRequest}");

    /// <summary>The rules of the review: no id has to be typed.</summary>
    public IReadOnlyList<string> Rules { get; }

    public string Rule
    {
        get => _rule;
        set
        {
            Set(ref _rule, Rules.Contains(value) ? value : _rule);
            AddCommand.Refresh();
        }
    }

    /// <summary>The file as a path in the repository, typed or pasted.</summary>
    public string File
    {
        get => _file;
        set
        {
            Set(ref _file, value?.Trim() ?? "");
            AddCommand.Refresh();
        }
    }

    /// <summary>The line, optional.</summary>
    public string Line
    {
        get => _line;
        set => Set(ref _line, value?.Trim() ?? "");
    }

    /// <summary>"What did the rule miss?": needed, as the comment on a wrong finding; it goes into the test case.</summary>
    public string Comment
    {
        get => _comment;
        set
        {
            Set(ref _comment, value ?? "");
            OnPropertyChanged(nameof(HasPreview));
            AddCommand.Refresh();
        }
    }

    /// <summary>A preview stands below the field while the comment has formatting.</summary>
    public bool HasPreview => Yaar.Application.CommentMarkdown.HasFormatting(_comment);

    /// <summary>What happened, or why not.</summary>
    public string? Message
    {
        get => _message;
        private set => Set(ref _message, value);
    }

    /// <summary>The rule of the last added case, for "Measure … again now".</summary>
    public string? AddedRule { get; private set; }

    /// <summary>"Add bad case".</summary>
    public AsyncCommand AddCommand { get; }

    /// <summary>Raised after a case was added; the page offers to measure the rule again.</summary>
    public event EventHandler? Added;

    private async Task AddAsync()
    {
        int? line = null;
        if (_line.Length > 0)
        {
            if (!int.TryParse(_line, NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number < 1)
            {
                Message = "The line is a number from 1.";
                return;
            }

            line = number;
        }

        var (pr, rule, file, comment) = (PullRequest, _rule, _file, _comment.Trim());
        var name = await _context.Jobs.Run("Report a missed problem", (_, _) => _session.Workflow.Missed(pr, rule, file, line, comment));
        _context.Log.Info("triage", $"#{pr}: missed {rule} {file}:{line} ({Yaar.Application.CommentMarkdown.Plain(comment)})");
        Message = $"{rule}: test case '{name}' added. Measure the rule again to see if it finds it.";
        AddedRule = rule;
        File = "";
        Line = "";
        Comment = "";
        Added?.Invoke(this, EventArgs.Empty);
    }
}
