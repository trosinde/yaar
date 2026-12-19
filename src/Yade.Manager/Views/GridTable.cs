using System.Collections;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using Yade.Manager.Core;

namespace Yade.Manager.Views;

/// <summary>A table whose columns come from the core (column titles and rows of cell texts), such as a category of
/// "Last run" or the newest measurement (change-review-pages-to-design 1.6). The first <see cref="Frozen"/> columns stay
/// in place while the others scroll; a click on a cell runs <see cref="CellCommand"/> with a <see cref="GridCell"/>.
/// No logic: columns and rows are shown as they come.</summary>
public sealed class GridTable : DataGrid
{
    public static readonly DependencyProperty ColumnTitlesProperty = DependencyProperty.Register(
        nameof(ColumnTitles), typeof(IReadOnlyList<string>), typeof(GridTable), new PropertyMetadata(null, (d, _) => ((GridTable)d).Build()));

    public static readonly DependencyProperty RowsProperty = DependencyProperty.Register(
        nameof(Rows), typeof(IEnumerable), typeof(GridTable), new PropertyMetadata(null, (d, e) => ((GridTable)d).ItemsSource = (IEnumerable?)e.NewValue));

    public static readonly DependencyProperty FrozenProperty = DependencyProperty.Register(
        nameof(Frozen), typeof(int), typeof(GridTable), new PropertyMetadata(0, (d, e) => ((GridTable)d).FrozenColumnCount = (int)e.NewValue));

    public static readonly DependencyProperty CellCommandProperty = DependencyProperty.Register(
        nameof(CellCommand), typeof(ICommand), typeof(GridTable));

    public GridTable()
    {
        SetResourceReference(StyleProperty, typeof(DataGrid));
        AutoGenerateColumns = false;
        IsReadOnly = true;
        CanUserSortColumns = false;
        CanUserReorderColumns = false;
        SelectionUnit = DataGridSelectionUnit.Cell;
        SelectionMode = DataGridSelectionMode.Single;
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
        CurrentCellChanged += (_, _) => Clicked();
    }

    public IReadOnlyList<string>? ColumnTitles
    {
        get => (IReadOnlyList<string>?)GetValue(ColumnTitlesProperty);
        set => SetValue(ColumnTitlesProperty, value);
    }

    public IEnumerable? Rows
    {
        get => (IEnumerable?)GetValue(RowsProperty);
        set => SetValue(RowsProperty, value);
    }

    public int Frozen
    {
        get => (int)GetValue(FrozenProperty);
        set => SetValue(FrozenProperty, value);
    }

    public ICommand? CellCommand
    {
        get => (ICommand?)GetValue(CellCommandProperty);
        set => SetValue(CellCommandProperty, value);
    }

    private void Build()
    {
        Columns.Clear();
        var titles = ColumnTitles ?? [];
        for (var i = 0; i < titles.Count; i++)
        {
            // Severity marks in colour, which a text column cannot show.
            var cell = new FrameworkElementFactory(typeof(TextBlock));
            cell.SetBinding(Marks.OverviewProperty, new Binding("[" + i.ToString(CultureInfo.InvariantCulture) + "]") { Mode = BindingMode.OneWay });
            cell.SetValue(TextBlock.TextWrappingProperty, TextWrapping.NoWrap);
            Columns.Add(new DataGridTemplateColumn { Header = titles[i], CellTemplate = new DataTemplate { VisualTree = cell } });
        }

        FrozenColumnCount = Math.Min(Frozen, titles.Count);
    }

    private void Clicked()
    {
        if (CellCommand is not { } command || CurrentCell.Column is not { } column || CurrentCell.Item is null)
        {
            return;
        }

        var cell = new GridCell(Items.IndexOf(CurrentCell.Item), Columns.IndexOf(column));
        if (command.CanExecute(cell))
        {
            command.Execute(cell);
        }
    }
}
