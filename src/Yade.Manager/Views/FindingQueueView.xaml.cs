using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Yade.Manager.Core;

namespace Yade.Manager.Views;

/// <summary>The finding queue; takes the keyboard focus so P (post), F (wrong, asks why), S (skip), J (next) and K (previous) work
/// at once; ↓ / ↑ move in the list.
/// WPF key bindings do not take letters without a modifier, so the keys are handled here, except while typing.</summary>
public partial class FindingQueueView : UserControl
{
    public FindingQueueView()
    {
        InitializeComponent();
    }

    private void OnLoaded(object sender, RoutedEventArgs e) => Focus();

    /// <summary>Another finding starts at its top, and its row is visible when it was chosen with a key or a button.</summary>
    private void OnChosen(object sender, SelectionChangedEventArgs e)
    {
        Detail.ScrollToTop();
        if (List.SelectedItem is { } row)
        {
            List.ScrollIntoView(row);
        }
    }

    /// <summary>The comment field takes the focus when it appears and gives it back for the keys when it goes.</summary>
    private void OnReasonVisible(object sender, DependencyPropertyChangedEventArgs e) =>
        Dispatcher.BeginInvoke(() => _ = e.NewValue is true ? WrongReason.Focus() : IsVisible && Focus(), System.Windows.Threading.DispatcherPriority.Input);

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (DataContext is not FindingQueueViewModel vm || Keyboard.Modifiers != ModifierKeys.None
            || e.OriginalSource is TextBox { IsReadOnly: false } or ComboBox or TextBoxBase { IsReadOnly: false })
        {
            return;
        }

        ICommand? command = e.Key switch
        {
            Key.P => vm.PostCommand,
            Key.F => vm.WrongCommand,
            Key.S => vm.SkipCommand,
            Key.C => vm.ChangeCommand,
            Key.K => vm.BackCommand,
            Key.J => vm.NextCommand,
            Key.O => vm.OpenInAzureCommand,
            Key.W => vm.OpenWikiCommand,
            _ => null,
        };
        if (command is not null && command.CanExecute(null))
        {
            command.Execute(null);
            e.Handled = true;
        }
    }
}
