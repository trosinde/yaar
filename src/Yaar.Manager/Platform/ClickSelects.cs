using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Yaar.Manager.Platform;

/// <summary>A click in a table chooses the row that was pressed and no other. A table also selects the row under the mouse
/// while the button is down; when choosing a row moves the page or the list, that is another row, and the selection jumps
/// back and forth (owner test 19.12.2026). Sorting and column widths are not affected: headers take the mouse themselves.</summary>
internal static class ClickSelects
{
    public static void Register() =>
        EventManager.RegisterClassHandler(typeof(DataGrid), UIElement.PreviewMouseMoveEvent, new MouseEventHandler(OnMove));

    private static void OnMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed && ReferenceEquals(Mouse.Captured, sender))
        {
            e.Handled = true;
        }
    }
}
