using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Yaar.Manager.Core;
using Yaar.Manager.Platform;

namespace Yaar.Manager;

/// <summary>The main window; closing it keeps the manager in the tray (requirement "Tray icon").</summary>
public partial class MainWindow : Window
{
    private bool _exiting;

    private BusyViewModel? _watched;

    public MainWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => TitleBar.Apply(this);
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is MainViewModel old)
            {
                old.PropertyChanged -= OnMainChanged;
            }

            if (e.NewValue is MainViewModel main)
            {
                main.PropertyChanged += OnMainChanged;
            }
        };
    }

    /// <summary>Timing of the drawing (owner request 19.12.2026): from a new page, and from the end of its load, until
    /// the UI thread is idle again – layout and rendering of the tables included – with the number of table rows.</summary>
    private void OnMainChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainViewModel.Page))
        {
            return;
        }

        if (_watched is not null)
        {
            _watched.PropertyChanged -= OnPageChanged;
        }

        _watched = ViewModel.Page as BusyViewModel;
        if (_watched is not null)
        {
            _watched.PropertyChanged += OnPageChanged;
        }

        MeasureRender(ViewModel.Page?.GetType().Name + " (opened)");
    }

    private void OnPageChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(BusyViewModel.IsBusy) && sender is BusyViewModel { IsBusy: false } page)
        {
            MeasureRender(page.GetType().Name + " (loaded)");
        }
    }

    private void MeasureRender(string page)
    {
        var watch = Stopwatch.StartNew();
        _ = Dispatcher.InvokeAsync(
            () => ViewModel.ReportRendered(page, watch.Elapsed, Descendants(this).OfType<DataGrid>().Sum(g => g.Items.Count)),
            DispatcherPriority.ContextIdle);
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var inner in Descendants(child))
            {
                yield return inner;
            }
        }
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

    /// <summary>The back button of the mouse, as Alt+← (change add-back-navigation, D6).</summary>
    protected override void OnPreviewMouseUp(MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.XButton1 && ViewModel.BackCommand.CanExecute(null))
        {
            ViewModel.BackCommand.Execute(null);
            e.Handled = true;
        }

        base.OnPreviewMouseUp(e);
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
