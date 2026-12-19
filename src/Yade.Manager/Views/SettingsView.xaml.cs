using System.Windows;
using System.Windows.Controls;
using Yade.Manager.Core;

namespace Yade.Manager.Views;

public partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            if (e.NewValue is SettingsViewModel vm)
            {
                vm.ModelSource.PropertyChanged += (_, args) =>
                {
                    if (args.PropertyName == nameof(ModelSourceSettingsViewModel.Key) && vm.ModelSource.Key.Length == 0 && SettingsKey.Password.Length > 0)
                    {
                        SettingsKey.Clear();
                    }
                };
            }
        };
    }

    /// <summary>A PasswordBox cannot be bound: the key goes to the view model on every change.</summary>
    private void OnKeyChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsViewModel vm)
        {
            vm.ModelSource.Key = SettingsKey.Password;
        }
    }
}
