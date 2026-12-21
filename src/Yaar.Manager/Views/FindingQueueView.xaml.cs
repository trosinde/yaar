using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Yaar.Manager.Core;

namespace Yaar.Manager.Views;

/// <summary>The finding queue; takes the keyboard focus so P (post), F (wrong), S (skip), C (change), J (next) and K (previous)
/// work at once; ↓ / ↑ move in the list.
/// WPF key bindings do not take letters without a modifier, so the keys are handled here, except while typing: letters in
/// the comment field are text, Esc gives the focus back to the page and keeps the text (change change-finding-decision-area, D2).</summary>
public partial class FindingQueueView : UserControl
{
    public FindingQueueView()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is FindingQueueViewModel old)
            {
                old.FocusCommentRequested -= OnFocusComment;
            }

            if (e.NewValue is FindingQueueViewModel vm)
            {
                vm.FocusCommentRequested += OnFocusComment;
            }
        };
    }

    private void OnFocusComment(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(DecisionComment.FocusText, System.Windows.Threading.DispatcherPriority.Input);

    /// <summary>Esc in the comment field: the page has the keys again.</summary>
    private void OnCommentLeft(object sender, RoutedEventArgs e) => Focus();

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

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (DataContext is not FindingQueueViewModel vm || Keyboard.Modifiers != ModifierKeys.None
            || e.OriginalSource is TextBox { IsReadOnly: false } or ComboBox or TextBoxBase { IsReadOnly: false } or ICSharpCode.AvalonEdit.Editing.TextArea)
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
