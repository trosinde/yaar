using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using Yade.Manager.Core;

namespace Yade.Manager.Views;

public partial class ModelSourceFormView : UserControl
{
    public ModelSourceFormView()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            // Weak events: the form lives as long as the window, its views only as long as their page.
            if (e.OldValue is ModelSourceFormViewModel old)
            {
                PropertyChangedEventManager.RemoveHandler(old, OnViewModelKeyChanged, nameof(ModelSourceFormViewModel.Key));
            }

            if (e.NewValue is ModelSourceFormViewModel form)
            {
                PropertyChangedEventManager.AddHandler(form, OnViewModelKeyChanged, nameof(ModelSourceFormViewModel.Key));
                ShowKey(form);
            }
        };
    }

    /// <summary>A PasswordBox cannot be bound: the key goes to the view model on every change and comes back when it was
    /// stored (empty) or when the same form is shown on the other page.</summary>
    private void OnKeyChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is ModelSourceFormViewModel form)
        {
            form.Key = KeyBox.Password;
        }
    }

    private void OnViewModelKeyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is ModelSourceFormViewModel form)
        {
            ShowKey(form);
        }
    }

    private void ShowKey(ModelSourceFormViewModel form)
    {
        if (KeyBox.Password != form.Key)
        {
            KeyBox.Password = form.Key;
        }
    }
}
