using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Rendering;

namespace Yade.Manager.Views;

/// <summary>Read-only code with syntax colours, line numbers and one marked line (AvalonEdit, owner decision 19.12.2026).
/// <see cref="FirstLine"/> makes the numbers match the file for an excerpt; the editor never scrolls on its own, the
/// page does.</summary>
public sealed class CodeView : Border
{
    public static readonly DependencyProperty CodeProperty = DependencyProperty.Register(
        nameof(Code), typeof(string), typeof(CodeView), new PropertyMetadata("", (d, _) => ((CodeView)d).Update()));

    public static readonly DependencyProperty FileNameProperty = DependencyProperty.Register(
        nameof(FileName), typeof(string), typeof(CodeView), new PropertyMetadata("", (d, _) => ((CodeView)d).Update()));

    public static readonly DependencyProperty CodeLanguageProperty = DependencyProperty.Register(
        nameof(CodeLanguage), typeof(string), typeof(CodeView), new PropertyMetadata("", (d, _) => ((CodeView)d).Update()));

    public static readonly DependencyProperty FirstLineProperty = DependencyProperty.Register(
        nameof(FirstLine), typeof(int), typeof(CodeView), new PropertyMetadata(1, (d, _) => ((CodeView)d).Update()));

    public static readonly DependencyProperty MarkedLineProperty = DependencyProperty.Register(
        nameof(MarkedLine), typeof(int), typeof(CodeView), new PropertyMetadata(0, (d, _) => ((CodeView)d).Update()));

    private readonly TextEditor _editor;
    private readonly MarkedLineRenderer _marker = new();

    public CodeView()
    {
        CornerRadius = new CornerRadius(6);
        Padding = new Thickness(4);
        BorderThickness = new Thickness(1);
        SetResourceReference(BorderBrushProperty, "CardBorderBrush");
        SetResourceReference(BackgroundProperty, "CodeBgBrush");
        _editor = new TextEditor
        {
            IsReadOnly = true,
            ShowLineNumbers = true,
            FontSize = 12.5,
            Background = Brushes.Transparent,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            WordWrap = false,
        };
        _editor.SetResourceReference(Control.ForegroundProperty, "TextBrush");
        _editor.SetResourceReference(Control.FontFamilyProperty, "MonoFont");
        _editor.SetResourceReference(TextEditor.LineNumbersForegroundProperty, "FaintTextBrush");
        _editor.TextArea.TextView.BackgroundRenderers.Add(_marker);
        // The page scrolls, not the excerpt: the lines before the excerpt only make the numbers right.
        _editor.PreviewMouseWheel += (_, e) =>
        {
            e.Handled = true;
            RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = MouseWheelEvent, Source = this });
        };
        Child = _editor;
    }

    public string Code
    {
        get => (string)GetValue(CodeProperty);
        set => SetValue(CodeProperty, value);
    }

    /// <summary>File name or path; its extension chooses the colours.</summary>
    public string FileName
    {
        get => (string)GetValue(FileNameProperty);
        set => SetValue(FileNameProperty, value);
    }

    /// <summary>Language of a Markdown code block ("csharp", "json"); used when there is no file name.</summary>
    public string CodeLanguage
    {
        get => (string)GetValue(CodeLanguageProperty);
        set => SetValue(CodeLanguageProperty, value);
    }

    /// <summary>Number of the first line of <see cref="Code"/> in its file.</summary>
    public int FirstLine
    {
        get => (int)GetValue(FirstLineProperty);
        set => SetValue(FirstLineProperty, value);
    }

    /// <summary>Line (number in the file) to mark; 0 for none.</summary>
    public int MarkedLine
    {
        get => (int)GetValue(MarkedLineProperty);
        set => SetValue(MarkedLineProperty, value);
    }

    private void Update()
    {
        var code = (Code ?? "").Replace("\r\n", "\n", StringComparison.Ordinal);
        var offset = Math.Max(0, FirstLine - 1);
        _editor.Text = new string('\n', offset) + code;
        _editor.SyntaxHighlighting = Highlighting(FileName, CodeLanguage);
        _marker.Line = MarkedLine > 0 ? MarkedLine : 0;
        var lines = Math.Max(1, code.Split('\n').Length);
        _editor.Height = (lines * 17.0) + 24;
        // After layout the line height is known: fit the height and show the first line of the excerpt.
        _ = Dispatcher.InvokeAsync(() =>
        {
            var height = _editor.TextArea.TextView.DefaultLineHeight;
            if (height > 0)
            {
                _editor.Height = lines * height + 24;
                _editor.ScrollToVerticalOffset(offset * height);
            }

            _editor.TextArea.TextView.InvalidateLayer(KnownLayer.Background);
        }, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private static IHighlightingDefinition? Highlighting(string? file, string? language)
    {
        var manager = HighlightingManager.Instance;
        if (!string.IsNullOrEmpty(file) && System.IO.Path.GetExtension(file) is { Length: > 0 } extension
            && manager.GetDefinitionByExtension(extension) is { } byFile)
        {
            return byFile;
        }

        return language?.Trim().ToUpperInvariant() switch
        {
            "CSHARP" or "CS" or "C#" => manager.GetDefinition("C#"),
            "JSON" => manager.GetDefinitionByExtension(".json") ?? manager.GetDefinition("JavaScript"),
            "XML" or "XAML" or "CSPROJ" => manager.GetDefinition("XML"),
            "JS" or "JAVASCRIPT" or "TS" or "TYPESCRIPT" => manager.GetDefinition("JavaScript"),
            "MD" or "MARKDOWN" => manager.GetDefinition("MarkDown"),
            "PS" or "POWERSHELL" or "PS1" => manager.GetDefinition("PowerShell"),
            "SQL" => manager.GetDefinition("TSQL"),
            "PY" or "PYTHON" => manager.GetDefinition("Python"),
            "CPP" or "C++" or "C" => manager.GetDefinition("C++"),
            _ => null,
        };
    }

    /// <summary>Draws a background behind the marked line.</summary>
    private sealed class MarkedLineRenderer : IBackgroundRenderer
    {
        private static readonly SolidColorBrush Fill = Freeze(new SolidColorBrush(Color.FromArgb(0x40, 0xE5, 0x48, 0x4D)));

        public int Line { get; set; }

        public KnownLayer Layer => KnownLayer.Background;

        public void Draw(TextView textView, DrawingContext drawingContext)
        {
            if (Line <= 0 || textView.Document is null || Line > textView.Document.LineCount)
            {
                return;
            }

            foreach (var visual in textView.VisualLines.Where(v => v.FirstDocumentLine.LineNumber == Line))
            {
                var y = visual.VisualTop - textView.ScrollOffset.Y;
                drawingContext.DrawRectangle(Fill, null, new Rect(0, y, textView.ActualWidth, visual.Height));
            }
        }

        private static SolidColorBrush Freeze(SolidColorBrush brush)
        {
            brush.Freeze();
            return brush;
        }
    }
}
