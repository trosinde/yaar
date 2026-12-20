using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using Yaar.Manager.Core;

namespace Yaar.Manager.Views;

/// <summary>Text of the core with its coloured severity marks. WPF draws colour emoji in one grey, so the circles of comment
/// and overview become squares in the severity tokens (ui-guideline: colour plus text).</summary>
public static class Marks
{
    /// <summary>Text with the marks of a comment: red critical, orange major, yellow minor.</summary>
    public static readonly DependencyProperty TextProperty = DependencyProperty.RegisterAttached(
        "Text", typeof(string), typeof(Marks), new PropertyMetadata(null, (d, e) => Show(d, e.NewValue as string, overview: false)));

    /// <summary>Text with the marks of the review overview: red critical, yellow major, white minor.</summary>
    public static readonly DependencyProperty OverviewProperty = DependencyProperty.RegisterAttached(
        "Overview", typeof(string), typeof(Marks), new PropertyMetadata(null, (d, e) => Show(d, e.NewValue as string, overview: true)));

    public static string? GetText(DependencyObject target) => (string?)target?.GetValue(TextProperty);

    public static void SetText(DependencyObject target, string? value) => target?.SetValue(TextProperty, value);

    public static string? GetOverview(DependencyObject target) => (string?)target?.GetValue(OverviewProperty);

    public static void SetOverview(DependencyObject target, string? value) => target?.SetValue(OverviewProperty, value);

    /// <summary>The text as runs, each mark as a square in its token colour.</summary>
    public static IEnumerable<Run> Runs(string text, bool overview = false)
    {
        ArgumentNullException.ThrowIfNull(text);
        var plain = new StringBuilder();
        foreach (var rune in text.EnumerateRunes())
        {
            if (Token(rune, overview) is not { } token)
            {
                plain.Append(rune);
                continue;
            }

            if (plain.Length > 0)
            {
                yield return new Run(plain.ToString());
                plain.Clear();
            }

            yield return Square(token);
        }

        if (plain.Length > 0)
        {
            yield return new Run(plain.ToString());
        }
    }

    internal static Run Square(string token)
    {
        var square = new Run("■");
        square.SetResourceReference(TextElement.ForegroundProperty, token);
        return square;
    }

    private static string? Token(Rune rune, bool overview) => rune.Value switch
    {
        0x1F534 => "CriticalBrush", // red circle
        0x1F7E0 => "MajorBrush", // orange circle
        0x1F7E1 => overview ? "MajorBrush" : "MinorBrush", // yellow circle
        0x26AA => "MinorBrush", // white circle
        0x1F7E2 => "CleanBrush", // green circle
        _ => null,
    };

    private static void Show(DependencyObject target, string? text, bool overview)
    {
        if (target is TextBlock block)
        {
            block.Inlines.Clear();
            block.Inlines.AddRange(Runs(text ?? "", overview));
        }
    }
}

/// <summary>A severity as square and word, for tables.</summary>
public sealed class SeverityMark : TextBlock
{
    public static readonly DependencyProperty SeverityProperty = DependencyProperty.Register(
        nameof(Severity), typeof(object), typeof(SeverityMark), new PropertyMetadata(null, (d, _) => ((SeverityMark)d).Show()));

    public SeverityMark() => SetResourceReference(StyleProperty, "CellText");

    public object? Severity
    {
        get => GetValue(SeverityProperty);
        set => SetValue(SeverityProperty, value);
    }

    private void Show()
    {
        Inlines.Clear();
        var name = Severity?.ToString() ?? "";
        var token = name.ToUpperInvariant() switch { "CRITICAL" => "CriticalBrush", "MAJOR" => "MajorBrush", "MINOR" => "MinorBrush", _ => null };
        if (token is not null)
        {
            Inlines.Add(Marks.Square(token));
            Inlines.Add(new Run(" "));
        }

        Inlines.Add(new Run(name));
    }
}

/// <summary>The status of a rule as a pill: released green, observe info, deprecated red, draft grey.</summary>
public sealed class StatusPill : Border
{
    public static readonly DependencyProperty StatusProperty = DependencyProperty.Register(
        nameof(Status), typeof(object), typeof(StatusPill), new PropertyMetadata(null, (d, _) => ((StatusPill)d).Show()));

    private readonly TextBlock _text = new();

    public StatusPill()
    {
        SetResourceReference(StyleProperty, "Pill");
        _text.SetResourceReference(StyleProperty, "PillText");
        Child = _text;
    }

    public object? Status
    {
        get => GetValue(StatusProperty);
        set => SetValue(StatusProperty, value);
    }

    private void Show()
    {
        _text.Text = Status?.ToString() ?? "";
        Tag = _text.Text.ToUpperInvariant() switch { "RELEASED" => "Green", "OBSERVE" => "Info", "DEPRECATED" => "Red", _ => "Grey" };
    }
}

/// <summary>The state of a setup step or a checked model: a green ✓, a yellow ! or nothing; the words stand next to it.</summary>
public sealed class StepMark : TextBlock
{
    public static readonly DependencyProperty StateProperty = DependencyProperty.Register(
        nameof(State), typeof(StepState), typeof(StepMark), new PropertyMetadata(StepState.Unknown, (d, _) => ((StepMark)d).Show()));

    public StepMark()
    {
        FontWeight = FontWeights.SemiBold;
        VerticalAlignment = VerticalAlignment.Center;
        Show();
    }

    public StepState State
    {
        get => (StepState)GetValue(StateProperty);
        set => SetValue(StateProperty, value);
    }

    private void Show()
    {
        Text = State switch { StepState.Done => "✓", StepState.Missing => "!", _ => "" };
        Visibility = State == StepState.Unknown ? Visibility.Collapsed : Visibility.Visible;
        SetResourceReference(ForegroundProperty, State == StepState.Done ? "GreenFgBrush" : "YellowFgBrush");
        System.Windows.Automation.AutomationProperties.SetName(this, State switch { StepState.Done => "done", StepState.Missing => "missing", _ => "" });
    }
}
