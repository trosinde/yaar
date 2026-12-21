using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Editing;
using ICSharpCode.AvalonEdit.Rendering;
using Yaar.Application;
using Yaar.Manager.Core;

namespace Yaar.Manager.Views;

/// <summary>The Markdown editor for the comment on a decision and on a missed problem (change change-finding-decision-area,
/// D7). Letters are text; Link (Ctrl+K), Bold (Ctrl+B), List and Code work on the selection (<see cref="MarkdownEditing"/>);
/// Enter in a list starts the next entry; an address pasted over selected text becomes a link; Ctrl+Enter runs
/// <see cref="SubmitCommand"/>; Esc and Tab leave the editor, Esc keeps the text.</summary>
public partial class MarkdownEditor : UserControl
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(MarkdownEditor),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, e) => ((MarkdownEditor)d).Show((string?)e.NewValue ?? "")));

    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
        nameof(Label), typeof(string), typeof(MarkdownEditor), new PropertyMetadata("", (d, e) => ((MarkdownEditor)d).Named((string?)e.NewValue)));

    public static readonly DependencyProperty SubmitCommandProperty = DependencyProperty.Register(
        nameof(SubmitCommand), typeof(ICommand), typeof(MarkdownEditor));

    /// <summary>Raised by Esc: the page takes the focus back, the text stays.</summary>
    public static readonly RoutedEvent LeftEvent = EventManager.RegisterRoutedEvent(nameof(Left), RoutingStrategy.Bubble, typeof(RoutedEventHandler), typeof(MarkdownEditor));

    private bool _updating;

    public MarkdownEditor()
    {
        InitializeComponent();
        Editor.Options.EnableHyperlinks = false;
        Editor.Options.EnableEmailHyperlinks = false;
        Editor.Options.ConvertTabsToSpaces = true;
        Editor.Options.HighlightCurrentLine = false;
        Editor.TextArea.TextView.LineTransformers.Add(new MarkdownColorizer(this));
        Editor.TextArea.SetResourceReference(TextArea.SelectionBrushProperty, "NavSelectedBrush");
        Editor.TextArea.SetResourceReference(TextArea.SelectionForegroundProperty, "TextBrush");
        Loaded += (_, _) => Editor.TextArea.Caret.CaretBrush = TryFindResource("TextBrush") as Brush;
        Editor.TextArea.SetResourceReference(TextArea.ForegroundProperty, "TextBrush");
        Editor.TextChanged += (_, _) => Changed();
        Editor.PreviewKeyDown += OnKey;
        Editor.TextArea.GotKeyboardFocus += (_, _) => Frame.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
        Editor.TextArea.LostKeyboardFocus += (_, _) => Frame.SetResourceReference(Border.BorderBrushProperty, "InputBorderBrush");
        DataObject.AddPastingHandler(Editor.TextArea, OnPaste);
    }

    /// <summary>The Markdown text.</summary>
    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    /// <summary>The name of the field for screen readers.</summary>
    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    /// <summary>Run by Ctrl+Enter.</summary>
    public ICommand? SubmitCommand
    {
        get => (ICommand?)GetValue(SubmitCommandProperty);
        set => SetValue(SubmitCommandProperty, value);
    }

    public event RoutedEventHandler Left
    {
        add => AddHandler(LeftEvent, value);
        remove => RemoveHandler(LeftEvent, value);
    }

    /// <summary>Puts the cursor into the editor.</summary>
    public void FocusText()
    {
        Editor.TextArea.Focus();
        Keyboard.Focus(Editor.TextArea);
    }

    private void Named(string? label)
    {
        AutomationProperties.SetName(Editor.TextArea, label ?? "");
        AutomationProperties.SetName(Editor, label ?? "");
    }

    private void Show(string text)
    {
        if (!_updating && Editor.Text != text)
        {
            _updating = true;
            Editor.Document.Text = text;
            _updating = false;
        }

        Preview.Markdown = text;
        PreviewBox.Visibility = CommentMarkdown.HasFormatting(text) ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Changed()
    {
        if (_updating)
        {
            return;
        }

        _updating = true;
        SetCurrentValue(TextProperty, Editor.Text);
        _updating = false;
        Show(Editor.Text);
    }

    private void Apply(TextEdit edit)
    {
        Editor.Document.Replace(0, Editor.Document.TextLength, edit.Text, OffsetChangeMappingType.CharacterReplace);
        Editor.Select(edit.SelectionStart, edit.SelectionLength);
        Editor.CaretOffset = edit.SelectionStart + edit.SelectionLength;
        FocusText();
    }

    private void Edit(Func<string, int, int, TextEdit> edit) => Apply(edit(Editor.Text, Editor.SelectionStart, Editor.SelectionLength));

    private void OnLink(object sender, RoutedEventArgs e) => Edit(MarkdownEditing.Link);

    private void OnBold(object sender, RoutedEventArgs e) => Edit(MarkdownEditing.Bold);

    private void OnList(object sender, RoutedEventArgs e) => Edit(MarkdownEditing.List);

    private void OnCode(object sender, RoutedEventArgs e) => Edit(MarkdownEditing.Code);

    private void OnKey(object sender, KeyEventArgs e)
    {
        var modifiers = Keyboard.Modifiers;
        switch (e.Key)
        {
            // Ctrl+K opens the search everywhere else; here it makes a link.
            case Key.K when modifiers == ModifierKeys.Control:
                Edit(MarkdownEditing.Link);
                e.Handled = true;
                break;
            case Key.B when modifiers == ModifierKeys.Control:
                Edit(MarkdownEditing.Bold);
                e.Handled = true;
                break;
            case Key.Enter when modifiers == ModifierKeys.Control:
                if (SubmitCommand is { } command && command.CanExecute(null))
                {
                    command.Execute(null);
                }

                e.Handled = true;
                break;
            case Key.Enter when modifiers == ModifierKeys.None && Editor.SelectionLength == 0:
                if (MarkdownEditing.ContinueList(Editor.Text, Editor.CaretOffset) is { } next)
                {
                    Apply(next);
                    e.Handled = true;
                }

                break;
            case Key.Tab when modifiers is ModifierKeys.None or ModifierKeys.Shift:
                Editor.TextArea.MoveFocus(new TraversalRequest(modifiers == ModifierKeys.Shift ? FocusNavigationDirection.Previous : FocusNavigationDirection.Next));
                e.Handled = true;
                break;
            case Key.Escape:
                RaiseEvent(new RoutedEventArgs(LeftEvent, this));
                e.Handled = true;
                break;
        }
    }

    private void OnPaste(object sender, DataObjectPastingEventArgs e)
    {
        if (e.DataObject.GetData(DataFormats.UnicodeText) is string pasted
            && MarkdownEditing.PasteAddress(Editor.Text, Editor.SelectionStart, Editor.SelectionLength, pasted) is { } link)
        {
            e.CancelCommand();
            Apply(link);
        }
    }

    /// <summary>Colours Markdown while typing with the token brushes: links and list marks in the accent, bold text bold,
    /// code in the mono font, headings semi-bold.</summary>
    private sealed partial class MarkdownColorizer(FrameworkElement owner) : DocumentColorizingTransformer
    {
        [GeneratedRegex(@"\[[^\]\n]*\]\([^)\n]*\)|<https?://[^>\s]+>|https?://\S+", RegexOptions.CultureInvariant)]
        private static partial Regex Links();

        [GeneratedRegex(@"\*\*[^*\n]+\*\*", RegexOptions.CultureInvariant)]
        private static partial Regex Bold();

        [GeneratedRegex(@"`[^`\n]+`", RegexOptions.CultureInvariant)]
        private static partial Regex Code();

        [GeneratedRegex(@"^\s*([-*]|\d+\.) ", RegexOptions.CultureInvariant)]
        private static partial Regex ListMark();

        protected override void ColorizeLine(DocumentLine line)
        {
            var text = CurrentContext.Document.GetText(line);
            var accent = owner.TryFindResource("AccentBrush") as Brush;
            var mono = owner.TryFindResource("MonoFont") as FontFamily;
            if (text.StartsWith('#'))
            {
                Change(line, 0, text.Length, e => e.TextRunProperties.SetTypeface(Weighted(e, FontWeights.SemiBold)));
            }

            if (ListMark().Match(text) is { Success: true } mark && accent is not null)
            {
                Change(line, mark.Index, mark.Length, e => e.TextRunProperties.SetForegroundBrush(accent));
            }

            foreach (Match bold in Bold().Matches(text))
            {
                Change(line, bold.Index, bold.Length, e => e.TextRunProperties.SetTypeface(Weighted(e, FontWeights.Bold)));
            }

            foreach (Match code in Code().Matches(text))
            {
                if (mono is not null)
                {
                    Change(line, code.Index, code.Length, e => e.TextRunProperties.SetTypeface(new Typeface(mono, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal)));
                }
            }

            foreach (Match link in Links().Matches(text))
            {
                if (accent is not null)
                {
                    Change(line, link.Index, link.Length, e => e.TextRunProperties.SetForegroundBrush(accent));
                }
            }
        }

        private void Change(DocumentLine line, int index, int length, Action<VisualLineElement> action) =>
            ChangeLinePart(line.Offset + index, line.Offset + index + length, action);

        private static Typeface Weighted(VisualLineElement element, FontWeight weight)
        {
            var typeface = element.TextRunProperties.Typeface;
            return new Typeface(typeface.FontFamily, typeface.Style, weight, typeface.Stretch);
        }
    }
}
