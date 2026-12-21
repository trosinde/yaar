using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Yaar.Manager.Views;

/// <summary>The side panel "Report a missed problem …", on "Going through findings" and on "Open pull requests".</summary>
public partial class MissedProblemPanel : UserControl
{
    public static readonly DependencyProperty CloseProperty = DependencyProperty.Register(nameof(Close), typeof(ICommand), typeof(MissedProblemPanel));

    public MissedProblemPanel()
    {
        InitializeComponent();
    }

    /// <summary>"✕": closes the panel.</summary>
    public ICommand? Close
    {
        get => (ICommand?)GetValue(CloseProperty);
        set => SetValue(CloseProperty, value);
    }
}
