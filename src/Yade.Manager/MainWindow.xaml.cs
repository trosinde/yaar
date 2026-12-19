using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using Yade.Manager.Core;

namespace Yade.Manager;

/// <summary>The main window; closing it keeps the manager in the tray (requirement "Tray icon").</summary>
public partial class MainWindow : Window
{
    private bool _exiting;

    public MainWindow()
    {
        InitializeComponent();
    }

    private MainViewModel ViewModel => (MainViewModel)DataContext;

    internal void CloseForExit()
    {
        _exiting = true;
        Close();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_exiting)
        {
            e.Cancel = true;
            Hide();
        }

        base.OnClosing(e);
    }

    private void OnSearchVisible(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is true)
        {
            Dispatcher.BeginInvoke(() => SearchBox.Focus());
        }
    }

    private void OnSearchKey(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape:
                ViewModel.SearchOpen = false;
                e.Handled = true;
                break;
            case Key.Enter:
                ViewModel.Search.OpenCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.Down when SearchHits.Items.Count > 0:
                SearchHits.SelectedIndex = 0;
                (SearchHits.ItemContainerGenerator.ContainerFromIndex(0) as UIElement)?.Focus();
                e.Handled = true;
                break;
        }
    }

    private void OnSearchHit(object sender, MouseButtonEventArgs e) => ViewModel.Search.OpenCommand.Execute(SearchHits.SelectedItem);

    private void OnSearchHitKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            ViewModel.Search.OpenCommand.Execute(SearchHits.SelectedItem);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            ViewModel.SearchOpen = false;
            e.Handled = true;
        }
    }
}
