using System.Collections;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using Yaar.Manager.Core;

namespace Yaar.Manager.Views;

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

    /// <summary>The rule of each column, null for the others: its header is a link to the rule (change add-reference-links, D4).</summary>
    public static readonly DependencyProperty RuleIdsProperty = DependencyProperty.Register(
        nameof(RuleIds), typeof(IReadOnlyList<string?>), typeof(GridTable), new PropertyMetadata(null, (d, _) => ((GridTable)d).Build()));

    /// <summary>The pull request of each row: the column "PR" then holds links.</summary>
    public static readonly DependencyProperty PullRequestsProperty = DependencyProperty.Register(
        nameof(PullRequests), typeof(IReadOnlyList<int?>), typeof(GridTable), new PropertyMetadata(null, (d, _) => ((GridTable)d).Build()));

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

    public IReadOnlyList<string?>? RuleIds
    {
        get => (IReadOnlyList<string?>?)GetValue(RuleIdsProperty);
        set => SetValue(RuleIdsProperty, value);
    }

    public IReadOnlyList<int?>? PullRequests
    {
        get => (IReadOnlyList<int?>?)GetValue(PullRequestsProperty);
        set => SetValue(PullRequestsProperty, value);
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
            var value = new Binding("[" + i.ToString(CultureInfo.InvariantCulture) + "]") { Mode = BindingMode.OneWay };
            FrameworkElementFactory cell;
            if (PullRequests is not null && titles[i] == "PR")
            {
                cell = new FrameworkElementFactory(typeof(PullRequestLink));
                cell.SetBinding(PullRequestLink.PullRequestProperty, value);
            }
            else
            {
                // Severity marks in colour, which a text column cannot show.
                cell = new FrameworkElementFactory(typeof(TextBlock));
                cell.SetBinding(Marks.OverviewProperty, value);
                cell.SetValue(TextBlock.TextWrappingProperty, TextWrapping.NoWrap);
            }

            var rule = RuleIds is { } ids && i < ids.Count ? ids[i] : null;
            Columns.Add(new DataGridTemplateColumn
            {
                Header = rule is null ? titles[i] : new RuleLink { RuleId = rule, Text = titles[i] },
                CellTemplate = new DataTemplate { VisualTree = cell },
            });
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
