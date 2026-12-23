using System.Windows.Controls;
using System.Windows.Threading;

namespace Yaar.Manager.Views;

public partial class PullRequestsPageView : UserControl
{
    public PullRequestsPageView()
    {
        InitializeComponent();
    }

    /// <summary>After Back the pull request opened before is in view (change add-back-navigation, D4).</summary>
    private void OnChosen(object sender, SelectionChangedEventArgs e)
    {
        if (sender is DataGrid { SelectedItem: { } row } grid)
        {
            Dispatcher.BeginInvoke(() => grid.ScrollIntoView(row), DispatcherPriority.Loaded);
        }
    }
}
