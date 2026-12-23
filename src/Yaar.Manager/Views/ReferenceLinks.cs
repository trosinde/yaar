using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Yaar.Manager.Core;

namespace Yaar.Manager.Views;

/// <summary>The id of a rule or the number of a pull request as a link (change add-reference-links, D3). The two controls below are the only
/// way a view shows one; they find the window's <see cref="References"/> themselves, so a view gives only the id.</summary>
public abstract class ReferenceLink : Button
{
    private References? _references;

    protected ReferenceLink()
    {
        SetResourceReference(StyleProperty, "CellLink");
        VerticalAlignment = VerticalAlignment.Center;
        Loaded += (_, _) => Attach();
        Unloaded += (_, _) => Detach();
    }

    protected References? Targets => _references;

    /// <summary>Shows the id as it is now: text, tooltip, and whether it leads anywhere.</summary>
    protected abstract void Show();

    protected static void Changed(DependencyObject link, DependencyPropertyChangedEventArgs e) => ((ReferenceLink)link).Show();

    protected void Lead(string text, string? toolTip, ICommand? command, object? parameter)
    {
        Content = text;
        ToolTip = toolTip;
        CommandParameter = parameter;
        Command = command;
        Focusable = command is not null;
        if (command is null)
        {
            // Not a disabled button: that would be pale and without its tooltip.
            SetResourceReference(ForegroundProperty, "TextBrush");
            Cursor = Cursors.Arrow;
        }
        else
        {
            ClearValue(ForegroundProperty);
            ClearValue(CursorProperty);
        }
    }

    /// <summary>The window's view model, from the element that carries it; the pictures of the manual show the views without a window.</summary>
    internal static References? Find(DependencyObject? from)
    {
        for (var node = from; node is not null; node = (node is Visual ? VisualTreeHelper.GetParent(node) : null) ?? LogicalTreeHelper.GetParent(node))
        {
            if (node is FrameworkElement { DataContext: MainViewModel main })
            {
                return main.References;
            }
        }

        return null;
    }

    private void Attach()
    {
        Detach();
        _references = Find(this);
        if (_references is not null)
        {
            _references.Changed += OnChanged;
        }

        Show();
    }

    private void Detach()
    {
        if (_references is not null)
        {
            _references.Changed -= OnChanged;
            _references = null;
        }
    }

    private void OnChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(Show);
}

/// <summary>A rule id that opens the rule in Train; plain when the rule is not there any more.</summary>
public sealed class RuleLink : ReferenceLink
{
    public static readonly DependencyProperty RuleIdProperty = DependencyProperty.Register(nameof(RuleId), typeof(string), typeof(RuleLink), new PropertyMetadata(null, Changed));

    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text), typeof(string), typeof(RuleLink), new PropertyMetadata(null, Changed));

    public string? RuleId
    {
        get => (string?)GetValue(RuleIdProperty);
        set => SetValue(RuleIdProperty, value);
    }

    /// <summary>What is shown instead of the id alone, such as "DEMO-001 · observe".</summary>
    public string? Text
    {
        get => (string?)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    protected override void Show()
    {
        if (string.IsNullOrEmpty(RuleId))
        {
            Lead("–", null, null, null);
            return;
        }

        var there = Targets?.IsRule(RuleId) == true;
        Lead(Text ?? RuleId, Targets?.RuleToolTip(RuleId), there ? Targets!.OpenRuleCommand : null, RuleId);
    }
}

/// <summary>A pull request number that opens its review; without a review it opens the browser, marked with ↗. Any other text of a table cell
/// ("Hits") stays text.</summary>
public sealed class PullRequestLink : ReferenceLink
{
    public static readonly DependencyProperty PullRequestProperty = DependencyProperty.Register(
        nameof(PullRequest), typeof(object), typeof(PullRequestLink), new PropertyMetadata(null, Changed));

    /// <summary>The number, or its text such as "#42".</summary>
    public object? PullRequest
    {
        get => GetValue(PullRequestProperty);
        set => SetValue(PullRequestProperty, value);
    }

    protected override void Show()
    {
        var text = Convert.ToString(PullRequest, CultureInfo.InvariantCulture) ?? "";
        if (!int.TryParse(text.TrimStart('#'), NumberStyles.None, CultureInfo.InvariantCulture, out var id))
        {
            Lead(text, null, null, null);
            return;
        }

        var number = "#" + id.ToString(CultureInfo.InvariantCulture);
        Lead(Targets?.IsReviewed(id) == false ? number + " ↗" : number, Targets?.PullRequestToolTip(id), Targets?.OpenPullRequestCommand, id);
    }
}

/// <summary>Lines YAAR wrote itself, with severity marks in colour and the ids in them as links, such as the notes of "Last run".</summary>
public sealed class ReferenceTextBlock : TextBlock
{
    public static readonly DependencyProperty LineProperty = DependencyProperty.Register(
        nameof(Line), typeof(string), typeof(ReferenceTextBlock), new PropertyMetadata(null, (d, _) => ((ReferenceTextBlock)d).Show()));

    public static readonly DependencyProperty PullRequestsProperty = DependencyProperty.Register(
        nameof(PullRequests), typeof(IReadOnlySet<int>), typeof(ReferenceTextBlock), new PropertyMetadata(null, (d, _) => ((ReferenceTextBlock)d).Show()));

    private References? _references;

    public ReferenceTextBlock()
    {
        TextWrapping = TextWrapping.Wrap;
        Loaded += (_, _) =>
        {
            Detach();
            _references = ReferenceLink.Find(this);
            if (_references is not null)
            {
                _references.Changed += OnChanged;
            }

            Show();
        };
        Unloaded += (_, _) => Detach();
    }

    public string? Line
    {
        get => (string?)GetValue(LineProperty);
        set => SetValue(LineProperty, value);
    }

    /// <summary>The numbers that are pull requests here; others stay text.</summary>
    public IReadOnlySet<int>? PullRequests
    {
        get => (IReadOnlySet<int>?)GetValue(PullRequestsProperty);
        set => SetValue(PullRequestsProperty, value);
    }

    private void Detach()
    {
        if (_references is not null)
        {
            _references.Changed -= OnChanged;
            _references = null;
        }
    }

    private void OnChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(Show);

    private void Show()
    {
        Inlines.Clear();
        if (_references is not { } targets)
        {
            Inlines.AddRange(Marks.Runs(Line ?? "", overview: true));
            return;
        }

        foreach (var piece in ReferenceText.Split(Line ?? "", PullRequests ?? new HashSet<int>(), targets.IsKnownRule))
        {
            if (piece.RuleId is { } rule)
            {
                Inlines.Add(new Hyperlink(new Run(piece.Text)) { Command = targets.OpenRuleCommand, CommandParameter = rule, ToolTip = targets.RuleToolTip(rule) });
            }
            else if (piece.PullRequest is { } pullRequest)
            {
                Inlines.Add(new Hyperlink(new Run(targets.IsReviewed(pullRequest) ? piece.Text : piece.Text + " ↗"))
                {
                    Command = targets.OpenPullRequestCommand, CommandParameter = pullRequest, ToolTip = targets.PullRequestToolTip(pullRequest),
                });
            }
            else
            {
                Inlines.AddRange(Marks.Runs(piece.Text, overview: true));
            }
        }
    }
}

/// <summary>Marks a place where an id is text on purpose: the title of the page about this very rule, or an entry whose click chooses it. The key
/// stands with its reason in section 6 of the UI guideline; the checks read it there (D8).</summary>
public static class Reference
{
    public static readonly DependencyProperty PlainProperty = DependencyProperty.RegisterAttached("Plain", typeof(string), typeof(Reference));

    public static string? GetPlain(DependencyObject target) => (string?)target?.GetValue(PlainProperty);

    public static void SetPlain(DependencyObject target, string? value) => target?.SetValue(PlainProperty, value);
}
