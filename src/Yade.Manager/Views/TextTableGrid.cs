using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace Yade.Manager.Views;

/// <summary>A table the core made (column titles and rows of cell texts) as a data grid: one column per title, sortable,
/// the first <see cref="FrozenColumns"/> fixed while the rest scrolls sideways. Cells that start with a severity mark get
/// its colour. <see cref="CellChosen"/> names the row and column of a clicked cell (change change-review-pages-to-design,
/// decision 43: the content comes from the core, only the look is the window's).</summary>
public sealed class TextTableGrid : DataGrid
{
    public static readonly DependencyProperty HeadersProperty = DependencyProperty.Register(
        nameof(Headers), typeof(IList), typeof(TextTableGrid), new PropertyMetadata(null, (d, _) => ((TextTableGrid)d).Build()));

    public static readonly DependencyProperty CellsProperty = DependencyProperty.Register(
        nameof(Cells), typeof(IEnumerable), typeof(TextTableGrid), new PropertyMetadata(null, (d, _) => ((TextTableGrid)d).Build()));

    public static readonly DependencyProperty FrozenColumnsProperty = DependencyProperty.Register(
        nameof(FrozenColumns), typeof(int), typeof(TextTableGrid), new PropertyMetadata(0, (d, _) => ((TextTableGrid)d).Build()));

    /// <summary>A cell was clicked or reached with the keyboard (routed, so a page can handle it inside a template).</summary>
    public static readonly RoutedEvent CellChosenEvent = EventManager.RegisterRoutedEvent(
        nameof(CellChosen), RoutingStrategy.Bubble, typeof(EventHandler<TableCellEventArgs>), typeof(TextTableGrid));

    public TextTableGrid()
    {
        AutoGenerateColumns = false;
        IsReadOnly = true;
        CanUserAddRows = false;
        CanUserDeleteRows = false;
        SelectionUnit = DataGridSelectionUnit.Cell;
        SelectionMode = DataGridSelectionMode.Single;
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        CurrentCellChanged += (_, _) =>
        {
            if (CurrentCell.Column is { } column && CurrentCell.Item is string[] row && Cells is IEnumerable cells)
            {
                var index = cells.Cast<object>().ToList().IndexOf(row);
                RaiseEvent(new TableCellEventArgs(CellChosenEvent, index, Columns.IndexOf(column)));
            }
        };
    }

    /// <summary>A cell was clicked or reached with the keyboard.</summary>
    public event EventHandler<TableCellEventArgs> CellChosen
    {
        add => AddHandler(CellChosenEvent, value);
        remove => RemoveHandler(CellChosenEvent, value);
    }

    /// <summary>Column titles (strings).</summary>
    public IList? Headers
    {
        get => (IList?)GetValue(HeadersProperty);
        set => SetValue(HeadersProperty, value);
    }

    /// <summary>Rows as string arrays, in the order of <see cref="Headers"/>.</summary>
    public IEnumerable? Cells
    {
        get => (IEnumerable?)GetValue(CellsProperty);
        set => SetValue(CellsProperty, value);
    }

    /// <summary>Columns that stay in place while the table scrolls sideways (PR, title, author of the matrix).</summary>
    public int FrozenColumns
    {
        get => (int)GetValue(FrozenColumnsProperty);
        set => SetValue(FrozenColumnsProperty, value);
    }

    private void Build()
    {
        Columns.Clear();
        var headers = Headers?.Cast<object>().Select(h => h?.ToString() ?? "").ToList() ?? [];
        for (var i = 0; i < headers.Count; i++)
        {
            var title = headers[i];
            var column = new DataGridTextColumn
            {
                Header = title,
                Binding = new Binding($"[{i}]"),
                SortMemberPath = $"[{i}]",
                MaxWidth = title is "Title" or "Rules" or "" ? 420 : 260,
            };
            var style = new Style(typeof(TextBlock));
            style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
            style.Setters.Add(new Setter(FrameworkElement.ToolTipProperty, new Binding($"[{i}]")));
            AddSeverityTrigger(style, i, "🔴", "RedFgBrush");
            AddSeverityTrigger(style, i, "🟡", "YellowFgBrush");
            AddSeverityTrigger(style, i, "⚪", "SubtleTextBrush");
            column.ElementStyle = style;
            Columns.Add(column);
        }

        FrozenColumnCount = Math.Min(FrozenColumns, Columns.Count);
        ItemsSource = Cells;
    }

    /// <summary>Colours a cell whose text starts with the mark of a severity (<c>🔴 2</c>).</summary>
    private static void AddSeverityTrigger(Style style, int column, string mark, string brush)
    {
        var trigger = new DataTrigger
        {
            Binding = new Binding($"[{column}]") { Converter = StartsWith.Instance, ConverterParameter = mark },
            Value = true,
        };
        trigger.Setters.Add(new Setter(TextBlock.ForegroundProperty, new DynamicResourceExtension(brush)));
        trigger.Setters.Add(new Setter(TextBlock.FontWeightProperty, FontWeights.SemiBold));
        style.Triggers.Add(trigger);
    }

    private sealed class StartsWith : IValueConverter
    {
        public static readonly StartsWith Instance = new();

        public object Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
            value is string text && parameter is string mark && text.StartsWith(mark, StringComparison.Ordinal);

        public object ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
            throw new NotSupportedException();
    }
}

/// <summary>Row and column of a chosen cell; -1 when unknown.</summary>
public sealed class TableCellEventArgs(RoutedEvent routedEvent, int row, int column) : RoutedEventArgs(routedEvent)
{
    public int Row { get; } = row;

    public int Column { get; } = column;
}
