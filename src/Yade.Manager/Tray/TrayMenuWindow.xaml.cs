using System.Windows;
using System.Windows.Input;

namespace Yade.Manager.Tray;

public enum TrayCommand
{
    Open,
    GoThroughFindings,
    RunReview,
    ToggleAutostart,
    RunAutomation,
    TogglePause,
    Exit,
}

public partial class TrayMenuWindow : Window
{
    public TrayMenuWindow()
    {
        InitializeComponent();
    }

    public event EventHandler<TrayCommand>? CommandChosen;

    public event EventHandler<string>? ProjectChosen;

    /// <summary>Shows the menu with its bottom-right corner near the cursor, inside the work area.</summary>
    public void ShowAtCursor()
    {
        var pos = System.Windows.Forms.Cursor.Position;
        var area = SystemParameters.WorkArea;

        // The scale comes from this window: the main window may not exist yet when the manager started in the tray.
        Show();
        UpdateLayout();
        var scale = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice.M11 ?? 1.0;
        var x = pos.X * scale;
        var y = pos.Y * scale;
        Left = Math.Max(area.Left, Math.Min(x - ActualWidth + 10, area.Right - ActualWidth));
        Top = Math.Max(area.Top, Math.Min(y - ActualHeight + 10, area.Bottom - ActualHeight));
        Activate();
    }

    private void Choose(TrayCommand command)
    {
        Hide();
        CommandChosen?.Invoke(this, command);
    }

    private void OnDeactivated(object? sender, EventArgs e) => Hide();

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Hide();
        }
    }

    private void OnProject(object sender, RoutedEventArgs e)
    {
        Hide();
        if (sender is FrameworkElement { Tag: string id })
        {
            ProjectChosen?.Invoke(this, id);
        }
    }

    private void OnOpen(object sender, RoutedEventArgs e) => Choose(TrayCommand.Open);

    private void OnAutostart(object sender, RoutedEventArgs e) => Choose(TrayCommand.ToggleAutostart);

    private void OnExit(object sender, RoutedEventArgs e) => Choose(TrayCommand.Exit);

    private void OnRunAutomation(object sender, RoutedEventArgs e) => Choose(TrayCommand.RunAutomation);

    private void OnGoThrough(object sender, RoutedEventArgs e) => Choose(TrayCommand.GoThroughFindings);

    private void OnRunReview(object sender, RoutedEventArgs e) => Choose(TrayCommand.RunReview);

    private void OnPause(object sender, RoutedEventArgs e) => Choose(TrayCommand.TogglePause);
}
