using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using Yade.Manager.Core;

namespace Yade.Manager.Views;

public partial class SettingsTransferView : UserControl
{
    public SettingsTransferView()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            // Weak events, as in ModelSourceFormView: the view model lives as long as the window.
            if (e.OldValue is SettingsTransferViewModel old)
            {
                PropertyChangedEventManager.RemoveHandler(old, OnViewModelChanged, "");
            }

            if (e.NewValue is SettingsTransferViewModel transfer)
            {
                PropertyChangedEventManager.AddHandler(transfer, OnViewModelChanged, "");
                Show(transfer);
            }
        };
    }

    private SettingsTransferViewModel? Transfer => DataContext as SettingsTransferViewModel;

    /// <summary>A PasswordBox cannot be bound: typed text goes to the view model, generated and cleared passwords come back.</summary>
    private void OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (Transfer is { } transfer)
        {
            transfer.Password = ExportBox.Password;
        }
    }

    private void OnRepeatChanged(object sender, RoutedEventArgs e)
    {
        if (Transfer is { } transfer)
        {
            transfer.Repeat = RepeatBox.Password;
        }
    }

    private void OnImportPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (Transfer is { } transfer)
        {
            transfer.ImportPassword = ImportBox.Password;
        }
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is SettingsTransferViewModel transfer
            && e.PropertyName is nameof(SettingsTransferViewModel.Password) or nameof(SettingsTransferViewModel.Repeat) or nameof(SettingsTransferViewModel.ImportPassword))
        {
            Show(transfer);
        }
    }

    private void Show(SettingsTransferViewModel transfer)
    {
        Set(ExportBox, transfer.Password);
        Set(RepeatBox, transfer.Repeat);
        Set(ImportBox, transfer.ImportPassword);
    }

    private static void Set(PasswordBox box, string value)
    {
        if (box.Password != value)
        {
            box.Password = value;
        }
    }
}
