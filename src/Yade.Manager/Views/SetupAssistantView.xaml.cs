using System.Windows;
using System.Windows.Controls;
using Yade.Manager.Core;

namespace Yade.Manager.Views;

public partial class SetupAssistantView : UserControl
{
    public SetupAssistantView()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            if (e.NewValue is SetupAssistantViewModel vm)
            {
                vm.PropertyChanged += (_, args) =>
                {
                    if (args.PropertyName == nameof(SetupAssistantViewModel.Key) && vm.Key.Length == 0 && KeyBox.Password.Length > 0)
                    {
                        KeyBox.Clear();
                    }
                };
            }
        };
    }

    /// <summary>A PasswordBox cannot be bound: the key goes to the view model on every change and is cleared there
    /// after it was stored.</summary>
    private void OnKeyChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is SetupAssistantViewModel vm)
        {
            vm.Key = KeyBox.Password;
        }
    }
}
