using System.Windows;
using NexaUninstaller.Models;
using NexaUninstaller.Services;

namespace NexaUninstaller;

public partial class BackupManagerWindow : Window
{
    private readonly BackupService _backupService;
    private IReadOnlyList<BackupRecord> _backups = [];

    public BackupManagerWindow(BackupService backupService)
    {
        InitializeComponent();
        _backupService = backupService;
        RefreshBackups();
    }

    private void RefreshBackups()
    {
        try
        {
            _backups = _backupService.GetBackups();
            BackupGrid.ItemsSource = _backups;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"Backup records could not be loaded.\n\n{exception.Message}",
                "Backup Manager", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Restore_Click(object sender, RoutedEventArgs e)
    {
        if (BackupGrid.SelectedItem is not BackupRecord backup)
        {
            MessageBox.Show(this, "Select a backup first.", "Restore backup", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (MessageBox.Show(this, $"Restore this registry backup?\n\n{backup.RegistryPath}\n\nExisting values may be overwritten.",
                "Confirm restore", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            _backupService.Restore(backup);
            RefreshBackups();
            MessageBox.Show(this, "The registry backup was restored.", "Restore complete", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"The registry backup could not be restored.\n\n{exception.Message}",
                "Restore failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
