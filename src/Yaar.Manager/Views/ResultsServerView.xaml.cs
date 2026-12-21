using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using Yaar.Manager.Core;

namespace Yaar.Manager.Views;

/// <summary>Setup step and Settings › Shared results (change add-review-results-sync).</summary>
public partial class ResultsServerView : UserControl
{
    public ResultsServerView()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is ResultsServerViewModel old)
            {
                PropertyChangedEventManager.RemoveHandler(old, OnViewModelChanged, nameof(ResultsServerViewModel.Key));
            }

            if (e.NewValue is ResultsServerViewModel model)
            {
                PropertyChangedEventManager.AddHandler(model, OnViewModelChanged, nameof(ResultsServerViewModel.Key));
            }
        };
    }

    /// <summary>A PasswordBox cannot be bound: typed text goes to the view model, a cleared key comes back.</summary>
    private void OnKeyChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is ResultsServerViewModel model)
        {
            model.Key = KeyBox.Password;
        }
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is ResultsServerViewModel model && KeyBox.Password != model.Key)
        {
            KeyBox.Password = model.Key;
        }
    }
}
