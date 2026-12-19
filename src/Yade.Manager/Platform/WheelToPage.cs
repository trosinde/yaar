using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Yade.Manager.Platform;

/// <summary>The mouse wheel over a table scrolls the page once the table itself cannot scroll further. A table swallows
/// the wheel otherwise, and tables grow with the page (ui-guideline section 5).</summary>
internal static class WheelToPage
{
    public static void Register() =>
        EventManager.RegisterClassHandler(typeof(DataGrid), UIElement.PreviewMouseWheelEvent, new MouseWheelEventHandler(OnWheel));

    private static void OnWheel(object sender, MouseWheelEventArgs e)
    {
        var grid = (DataGrid)sender;
        if (e.Handled || !IsInside(grid, e.OriginalSource as DependencyObject))
        {
            return;
        }

        if (grid.Template?.FindName("DG_ScrollViewer", grid) is ScrollViewer own
            && (e.Delta > 0 ? own.VerticalOffset > 0 : own.VerticalOffset < own.ScrollableHeight))
        {
            return;
        }

        if (VisualTreeHelper.GetParent(grid) is UIElement parent)
        {
            e.Handled = true;
            parent.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = UIElement.MouseWheelEvent, Source = grid });
        }
    }

    /// <summary>False for the open list of a drop-down in a column header: it has a window of its own and scrolls itself.</summary>
    private static bool IsInside(DataGrid grid, DependencyObject? source)
    {
        while (source is FrameworkContentElement text)
        {
            source = text.Parent;
        }

        return source is Visual visual && grid.IsAncestorOf(visual);
    }
}
