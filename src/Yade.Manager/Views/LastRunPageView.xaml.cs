using System.Windows;
using System.Windows.Controls;
using Yade.Manager.Core;

namespace Yade.Manager.Views;

public partial class LastRunPageView : UserControl
{
    public LastRunPageView()
    {
        InitializeComponent();
    }

    /// <summary>A cell of a table was chosen: its findings go to the side panel.</summary>
    private void OnCellChosen(object? sender, TableCellEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: OverviewGrid grid } && DataContext is LastRunPageViewModel page)
        {
            page.SelectCell(grid, e.Row, e.Column);
        }
    }
}
