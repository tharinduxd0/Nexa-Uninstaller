using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using NexaUninstaller.Models;
using NexaUninstaller.Services;

namespace NexaUninstaller;

public partial class MainWindow : Window
{
    private readonly ApplicationDiscoveryService _discoveryService = new();
    private readonly UninstallService _uninstallService = new();
    private readonly LeftoverPreviewService _leftoverPreviewService = new();
    private readonly BackupService _backupService = new();
    private readonly CleanupService _cleanupService;
    private readonly HistoryService _historyService = new();
    private readonly SettingsService _settingsService = new();
    private readonly ObservableCollection<InstalledApplication> _visibleApplications = [];
    private IReadOnlyList<InstalledApplication> _applications = [];
    private IReadOnlyList<UninstallRecord> _history = [];
    private bool _isUninstallRunning;
    private bool _isInventoryRefreshing;
    private bool _isLoadingSettings;

    public MainWindow()
    {
        InitializeComponent();
        _cleanupService = new CleanupService(_backupService, _leftoverPreviewService);
        AppGrid.ItemsSource = _visibleApplications;
        SystemDetailsPreviewText.Text = BugReportService.GetSystemDetails();
        UpdateSystemDetailsPreviewVisibility();
        LoadSettings();
        LoadHistory();
        _ = RefreshApplicationsAsync();
    }

    private void LoadSettings()
    {
        _isLoadingSettings = true;
        try
        {
            _settingsService.Load();
            SyncSettingsControls();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            SyncSettingsControls();
            MessageBox.Show(this, $"Nexa could not read its saved settings. Default settings are active.\n\n{exception.Message}",
                "Settings error", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            _isLoadingSettings = false;
        }
    }

    private void SyncSettingsControls()
    {
        AutoCleanupCheckBox.IsChecked = _settingsService.AutomaticCleanupEnabled;
        SelectComboItem(ThemeComboBox, _settingsService.Theme);
        SelectComboItem(AccentColorComboBox, _settingsService.AccentColor);
        ThemeService.Apply(_settingsService.Theme, _settingsService.AccentColor);
        UpdateAutomaticCleanupStatus();
    }

    private static void SelectComboItem(ComboBox comboBox, string tag)
    {
        comboBox.SelectedItem = comboBox.Items.OfType<ComboBoxItem>()
            .FirstOrDefault(item => string.Equals(item.Tag?.ToString(), tag, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"The configured option '{tag}' is not available.");
    }

    private void AppearanceSetting_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoadingSettings || !IsInitialized)
        {
            return;
        }

        var theme = (ThemeComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? _settingsService.Theme;
        var accentColor = (AccentColorComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? _settingsService.AccentColor;
        try
        {
            _settingsService.SaveAppearance(theme, accentColor);
            ThemeService.Apply(_settingsService.Theme, _settingsService.AccentColor);
            AppearanceStatusText.Text = $"{_settingsService.Theme} theme and {_settingsService.AccentColor} accent saved.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            MessageBox.Show(this, $"The appearance settings could not be saved.\n\n{exception.Message}",
                "Settings error", MessageBoxButton.OK, MessageBoxImage.Error);
            _isLoadingSettings = true;
            try
            {
                SelectComboItem(ThemeComboBox, _settingsService.Theme);
                SelectComboItem(AccentColorComboBox, _settingsService.AccentColor);
                ThemeService.Apply(_settingsService.Theme, _settingsService.AccentColor);
            }
            finally
            {
                _isLoadingSettings = false;
            }
        }
    }

    private void ExportSettings_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Export Nexa settings",
            Filter = "JSON settings file (*.json)|*.json",
            FileName = "nexa-settings.json",
            DefaultExt = ".json",
            AddExtension = true
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            _settingsService.ExportSettings(dialog.FileName);
            AppearanceStatusText.Text = $"Settings exported to {dialog.FileName}.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            MessageBox.Show(this, $"Settings could not be exported.\n\n{exception.Message}",
                "Settings export error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ImportSettings_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Import Nexa settings",
            Filter = "JSON settings file (*.json)|*.json",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            var imported = _settingsService.ReadSettingsFile(dialog.FileName);
            var cleanupWarning = imported.AutomaticCleanupEnabled
                ? "\n\nThis file also enables automatic cleanup. Future successful uninstalls may remove supported exact-name candidates without showing the review list."
                : "\n\nAutomatic cleanup remains off.";
            if (MessageBox.Show(this,
                    $"Importing will replace Nexa's current preferences with the selected settings file.{cleanupWarning}\n\nContinue?",
                    "Confirm settings import", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            {
                return;
            }

            _settingsService.ApplySettings(imported);
            _isLoadingSettings = true;
            try
            {
                SyncSettingsControls();
                AppearanceStatusText.Text = $"Imported settings from {Path.GetFileName(dialog.FileName)}.";
            }
            finally
            {
                _isLoadingSettings = false;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            MessageBox.Show(this, $"Settings could not be imported.\n\n{exception.Message}",
                "Settings import error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void AutoCleanupCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_isLoadingSettings || !IsInitialized)
        {
            return;
        }

        var enabled = AutoCleanupCheckBox.IsChecked == true;
        if (enabled
            && MessageBox.Show(this,
                "After a successful uninstall, Nexa will automatically process exact-name matches in supported application-data folders and direct Software registry keys without showing the candidate list. Folders go to the Recycle Bin and registry keys are backed up first. Exact-name matches may still include shared data. Enable this for future uninstall operations?",
                "Enable automatic cleanup", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            RestoreAutomaticCleanupCheckbox();
            return;
        }

        try
        {
            _settingsService.SaveAutomaticCleanupEnabled(enabled);
            UpdateAutomaticCleanupStatus();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            MessageBox.Show(this, $"The cleanup preference could not be saved.\n\n{exception.Message}",
                "Settings error", MessageBoxButton.OK, MessageBoxImage.Error);
            RestoreAutomaticCleanupCheckbox();
        }
    }

    private void RestoreAutomaticCleanupCheckbox()
    {
        _isLoadingSettings = true;
        AutoCleanupCheckBox.IsChecked = _settingsService.AutomaticCleanupEnabled;
        UpdateAutomaticCleanupStatus();
        _isLoadingSettings = false;
    }

    private void UpdateAutomaticCleanupStatus()
    {
        AutoCleanupStatusText.Text = _settingsService.AutomaticCleanupEnabled
            ? "On — exact-name candidates will be processed automatically after a successful uninstall."
            : "Off — candidates will be shown for review.";
    }

    private async Task RefreshApplicationsAsync()
    {
        if (_isInventoryRefreshing)
        {
            return;
        }

        _isInventoryRefreshing = true;
        RefreshButton.IsEnabled = false;
        SetOperationProgress("Refreshing installed application inventory…", indeterminate: true);
        try
        {
            _applications = await Task.Run(_discoveryService.Discover);
            ApplySearch();
            AppCountText.Text = _applications.Count.ToString();
            PublisherCountText.Text = _applications.Select(application => application.Publisher)
                .Distinct(StringComparer.OrdinalIgnoreCase).Count().ToString();
            HistoryCountText.Text = _history.Count.ToString();
            CompleteOperationProgress($"Inventory refreshed: {_applications.Count} registered program(s).");
            LastUpdatedText.Text = $"Updated {DateTime.Now:h:mm tt}";
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException)
        {
            LastUpdatedText.Text = "Inventory error";
            CompleteOperationProgress("Inventory refresh failed.");
            MessageBox.Show(this, $"The application inventory could not be read.\n\n{exception.Message}",
                "Inventory error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _isInventoryRefreshing = false;
            UpdateActionAvailability();
        }
    }

    private void SetOperationProgress(string message, int? current = null, int? total = null, bool indeterminate = false)
    {
        LastUpdatedText.Text = message;
        PageFooterText.Text = message;
        OperationProgressBar.Visibility = Visibility.Visible;
        OperationProgressBar.IsIndeterminate = indeterminate;
        OperationProgressBar.Value = !indeterminate && total is > 0
            ? Math.Clamp(current.GetValueOrDefault() * 100d / total.Value, 0, 100)
            : 0;
    }

    private void CompleteOperationProgress(string message)
    {
        LastUpdatedText.Text = message;
        PageFooterText.Text = message;
        OperationProgressBar.IsIndeterminate = false;
        OperationProgressBar.Value = 0;
        OperationProgressBar.Visibility = Visibility.Collapsed;
    }

    private void ApplySearch()
    {
        var query = SearchBox.Text.Trim();
        var filtered = string.IsNullOrEmpty(query)
            ? _applications
            : _applications.Where(application =>
                application.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                || application.Publisher.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                || application.Version.Contains(query, StringComparison.CurrentCultureIgnoreCase));

        _visibleApplications.Clear();
        foreach (var application in filtered)
        {
            _visibleApplications.Add(application);
        }

        if (_visibleApplications.Count > 0 && AppGrid.SelectedItem is null)
        {
            AppGrid.SelectedIndex = 0;
        }

        UpdateActionAvailability();
    }

    private async void Uninstall_Click(object sender, RoutedEventArgs e)
        => await RunSelectedUninstallAsync(UninstallMode.Standard, batch: false);

    private async void QuickUninstall_Click(object sender, RoutedEventArgs e)
        => await RunSelectedUninstallAsync(UninstallMode.Quick, batch: false);

    private async void BatchUninstall_Click(object sender, RoutedEventArgs e)
        => await RunSelectedUninstallAsync(UninstallMode.Standard, batch: true);

    private async Task RunSelectedUninstallAsync(UninstallMode mode, bool batch)
    {
        var selected = AppGrid.SelectedItems.OfType<InstalledApplication>().ToArray();
        if ((!batch && selected.Length != 1) || (batch && selected.Length < 2))
        {
            MessageBox.Show(this,
                batch ? "Select at least two programs for batch uninstall." : "Select exactly one program for this uninstall action.",
                batch ? "Batch uninstall" : "Uninstall", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (selected.Any(application => !HasUninstallCommand(application, mode)))
        {
            MessageBox.Show(this,
                mode == UninstallMode.Quick
                    ? "Quick uninstall requires a registered quiet uninstall command. Use standard uninstall if one is available."
                    : "Every selected program must have a registered uninstall command before batch uninstall can start.",
                "Uninstall command unavailable", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        await RunUninstallAsync(selected, mode, batch);
    }

    private async Task RunUninstallAsync(
        IReadOnlyList<InstalledApplication> applications,
        UninstallMode mode,
        bool batch)
    {
        var applicationNames = string.Join(Environment.NewLine, applications.Take(8).Select(application => $"• {application.Name}"));
        if (applications.Count > 8)
        {
            applicationNames += $"{Environment.NewLine}• and {applications.Count - 8} more";
        }

        var prompt = mode == UninstallMode.Quick
            ? $"Nexa will use the registered quiet uninstall command for:\n\n{applicationNames}\n\nThe vendor may remove the application without showing its normal prompts. Continue?"
            : batch
                ? $"Nexa will start the registered uninstallers one at a time for {applications.Count} programs:\n\n{applicationNames}\n\nEach vendor uninstaller may still show its own prompts. Continue?"
                : $"Nexa Uninstaller will start the registered uninstaller for:\n\n{applicationNames}\n\nThe application's own uninstaller controls what it removes. Continue?";
        var title = mode == UninstallMode.Quick ? "Confirm quick uninstall" : "Confirm uninstall";
        if (MessageBox.Show(this, prompt, title, MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }

        UninstallButtonEnabled(false);
        SetOperationProgress($"Preparing {applications.Count} uninstall operation(s)…", 0, applications.Count);
        var attempts = new List<UninstallAttempt>();
        string? historySaveError = null;
        try
        {
            for (var index = 0; index < applications.Count; index++)
            {
                var application = applications[index];
                SetOperationProgress(applications.Count == 1
                        ? $"Running uninstaller: {application.Name}…"
                        : $"Running uninstaller {index + 1} of {applications.Count}: {application.Name}…",
                    index,
                    applications.Count,
                    indeterminate: true);

                UninstallAttempt attempt;
                try
                {
                    var exitCode = await _uninstallService.RunAsync(application, mode);
                    attempt = new UninstallAttempt(application, exitCode, DescribeUninstallOutcome(exitCode), Started: true);
                }
                catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception or IOException or UnauthorizedAccessException)
                {
                    attempt = new UninstallAttempt(application, null, $"Could not start: {exception.Message}", Started: false);
                }

                attempts.Add(attempt);
                SetOperationProgress($"Processed {index + 1} of {applications.Count}: {application.Name}",
                    index + 1, applications.Count);
                if (historySaveError is null)
                {
                    try
                    {
                        _historyService.Add(new UninstallRecord
                        {
                            ApplicationName = application.Name,
                            CompletedAt = DateTime.UtcNow,
                            Result = mode == UninstallMode.Quick
                                ? $"Quick uninstall: {attempt.Outcome}"
                                : attempt.Outcome
                        });
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                    {
                        historySaveError = exception.Message;
                    }
                }
            }

            LoadHistory();
            await RefreshApplicationsAsync();
            var summary = BuildUninstallSummary(attempts, batch);
            if (historySaveError is not null)
            {
                summary += $"\n\nHistory could not be saved: {historySaveError}";
            }

            var hasIssues = attempts.Any(attempt => !IsSuccessfulExitCode(attempt.ExitCode));
            MessageBox.Show(this, summary, batch ? "Batch uninstall results" : "Uninstall result",
                MessageBoxButton.OK, hasIssues ? MessageBoxImage.Warning : MessageBoxImage.Information);

            if (!batch && attempts[0].ExitCode == 0
                && !_applications.Any(item =>
                    item.Name.Equals(applications[0].Name, StringComparison.OrdinalIgnoreCase)
                    && item.Publisher.Equals(applications[0].Publisher, StringComparison.OrdinalIgnoreCase)))
            {
                await ReviewLeftoversAsync(applications[0]);
            }
        }
        finally
        {
            UninstallButtonEnabled(true);
            CompleteOperationProgress($"Uninstall run finished for {applications.Count} program(s).");
        }
    }

    private static bool HasUninstallCommand(InstalledApplication application, UninstallMode mode)
        => mode == UninstallMode.Quick
            ? !string.IsNullOrWhiteSpace(application.QuietUninstallCommand)
            : !string.IsNullOrWhiteSpace(application.UninstallCommand)
                || !string.IsNullOrWhiteSpace(application.QuietUninstallCommand);

    private static string DescribeUninstallOutcome(int? exitCode) => exitCode switch
    {
        null => "Uninstaller started; completion could not be confirmed.",
        0 => "Uninstaller completed.",
        1602 or 1223 => "Uninstallation was cancelled.",
        3010 or 1641 => $"Uninstaller completed with exit code {exitCode}; Windows restart is required.",
        _ => $"Uninstaller exited with code {exitCode}."
    };

    private static bool IsSuccessfulExitCode(int? exitCode) => exitCode is 0 or 3010 or 1641;

    private static string BuildUninstallSummary(IReadOnlyList<UninstallAttempt> attempts, bool batch)
    {
        var completed = attempts.Count(attempt => IsSuccessfulExitCode(attempt.ExitCode));
        var cancelled = attempts.Count(attempt => attempt.ExitCode is 1602 or 1223);
        var unconfirmed = attempts.Count(attempt => attempt.Started && attempt.ExitCode is null);
        var failed = attempts.Count - completed - cancelled - unconfirmed;
        var summary = batch
            ? $"Attempted: {attempts.Count}    Completed: {completed}    Cancelled: {cancelled}    Unconfirmed: {unconfirmed}    Failed: {failed}"
            : $"{attempts[0].Application.Name}: {attempts[0].Outcome}";
        var details = attempts.Take(12)
            .Select(attempt => $"{attempt.Application.Name}: {attempt.Outcome}")
            .ToArray();
        summary += "\n\n" + string.Join(Environment.NewLine, details);
        if (attempts.Count > details.Length)
        {
            summary += $"{Environment.NewLine}… {attempts.Count - details.Length} additional result(s) omitted.";
        }

        if (batch && completed > 0)
        {
            summary += "\n\nFor leftover review, select each completed program and use Preview leftovers.";
        }

        return summary;
    }

    private sealed record UninstallAttempt(InstalledApplication Application, int? ExitCode, string Outcome, bool Started);

    private void UninstallButtonEnabled(bool enabled)
    {
        _isUninstallRunning = !enabled;
        UpdateActionAvailability();
    }

    private async void Scan_Click(object sender, RoutedEventArgs e)
    {
        if (AppGrid.SelectedItem is not InstalledApplication application)
        {
            MessageBox.Show(this, "Select a program first.", "Leftover preview", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        ScanButton.IsEnabled = false;
        SetOperationProgress("Scanning supported application-data locations…", indeterminate: true);
        try
        {
            var candidates = await Task.Run(() => _leftoverPreviewService.FindCandidates(application));
            CompleteOperationProgress($"Leftover scan finished: {candidates.Count} candidate(s).");
            ShowCandidatePreview(application, candidates);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"The leftover preview could not be completed.\n\n{exception.Message}",
                "Preview error", MessageBoxButton.OK, MessageBoxImage.Error);
            LastUpdatedText.Text = "Preview failed";
            CompleteOperationProgress("Leftover scan failed.");
        }
        finally
        {
            ScanButton.IsEnabled = true;
        }
    }

    private async Task ReviewLeftoversAsync(InstalledApplication application)
    {
        IReadOnlyList<CleanupCandidate> candidates;
        try
        {
            SetOperationProgress("Checking supported locations for possible leftovers…", indeterminate: true);
            candidates = await Task.Run(() => _leftoverPreviewService.FindCandidates(application));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"The leftover scan could not be completed.\n\n{exception.Message}",
                "Leftover scan error", MessageBoxButton.OK, MessageBoxImage.Error);
            CompleteOperationProgress("Leftover scan failed.");
            return;
        }

        CompleteOperationProgress($"Leftover scan finished: {candidates.Count} candidate(s).");
        if (candidates.Count == 0)
        {
            MessageBox.Show(this, "No exact-name candidates were found in the supported application-data locations.",
                "Leftover scan complete", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (_settingsService.AutomaticCleanupEnabled)
        {
            await RemoveCleanupCandidatesAsync(application, candidates, forced: false, automatic: true);
            return;
        }

        await ReviewCleanupCandidatesAsync(application, candidates, forced: false);
    }

    private async void ForcedCleanup_Click(object sender, RoutedEventArgs e)
    {
        if (AppGrid.SelectedItems.Count != 1 || AppGrid.SelectedItem is not InstalledApplication application)
        {
            MessageBox.Show(this, "Select exactly one program for forced cleanup.",
                "Force cleanup", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var warning = "This limited cleanup will not run or replace the program's uninstaller, stop processes or services, or search arbitrary paths. It can only offer exact-name application-data matches, a narrowly validated registered install folder, and the registered uninstall record.\n\nEvery candidate starts unchecked. Continue to review candidates?";
        if (MessageBox.Show(this, warning, "Force cleanup limitations",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }

        UninstallButtonEnabled(false);
        SetOperationProgress($"Finding limited cleanup candidates for {application.Name}…", indeterminate: true);
        try
        {
            var candidates = await Task.Run(() => _leftoverPreviewService.FindForcedRemovalCandidates(application));
            CompleteOperationProgress($"Forced cleanup review found {candidates.Count} candidate(s).");
            if (candidates.Count == 0)
            {
                MessageBox.Show(this, "No safe, supported candidates were found. Nothing was changed.",
                    "Force cleanup", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            await ReviewCleanupCandidatesAsync(application, candidates, forced: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            MessageBox.Show(this, $"The forced-cleanup candidate review could not be completed.\n\n{exception.Message}",
                "Force cleanup error", MessageBoxButton.OK, MessageBoxImage.Error);
            CompleteOperationProgress("Forced cleanup candidate scan failed.");
        }
        finally
        {
            UninstallButtonEnabled(true);
        }
    }

    private async Task ReviewCleanupCandidatesAsync(
        InstalledApplication application,
        IReadOnlyList<CleanupCandidate> candidates,
        bool forced)
    {
        var review = new CleanupReviewWindow(candidates, forced) { Owner = this };
        if (review.ShowDialog() != true)
        {
            return;
        }

        var selected = review.SelectedCandidates;
        if (selected.Count == 0)
        {
            MessageBox.Show(this, "No items were selected. Nothing was changed.",
                "Cleanup cancelled", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        await RemoveCleanupCandidatesAsync(application, selected, forced, automatic: false);
    }

    private async Task RemoveCleanupCandidatesAsync(
        InstalledApplication application,
        IReadOnlyList<CleanupCandidate> selected,
        bool forced,
        bool automatic)
    {
        var registryCount = selected.Count(candidate => candidate.Type == "Registry key");
        var folderCount = selected.Count - registryCount;
        var confirmation = forced
            ? $"Nexa will move {folderCount} selected folder(s) to the Recycle Bin and back up {registryCount} selected registry key(s) before removal.\n\nThis does not uninstall program files beyond the selected registered folder, stop the application, or remove services. Exact-match candidates may contain shared or unrelated data. Continue?"
            : $"Nexa will move {folderCount} selected folder(s) to the Recycle Bin and back up {registryCount} selected registry key(s) before removal.\n\nExact-name matches may still contain shared or unrelated data. Continue?";
        if (!automatic && MessageBox.Show(this, confirmation, forced ? "Confirm forced cleanup" : "Confirm leftover cleanup",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }

        var removed = new List<string>();
        var failures = new List<string>();
        SetOperationProgress(automatic
            ? $"Automatically cleaning {selected.Count} candidate(s)…"
            : $"Cleaning {selected.Count} reviewed candidate(s)…", 0, selected.Count);
        for (var index = 0; index < selected.Count; index++)
        {
            var candidate = selected[index];
            SetOperationProgress($"Processing cleanup item {index + 1} of {selected.Count}: {candidate.Type}",
                index, selected.Count);
            try
            {
                await Task.Run(() => _cleanupService.Remove(candidate, application));
                removed.Add(candidate.Location);
            }
            catch (Exception exception) when (exception is IOException or InvalidOperationException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
            {
                failures.Add($"{candidate.Location}: {exception.Message}");
            }

            SetOperationProgress($"Processed cleanup item {index + 1} of {selected.Count}: {candidate.Type}",
                index + 1, selected.Count);
        }

        var summary = $"Processed: {selected.Count}\nRemoved or recycled: {removed.Count}\nFailed: {failures.Count}";
        if (removed.Count > 0)
        {
            summary += "\n\nRemoved or recycled:\n" + string.Join("\n", removed.Take(8));
            if (removed.Count > 8)
            {
                summary += $"\n… {removed.Count - 8} more";
            }
        }

        if (failures.Count > 0)
        {
            summary += "\n\n" + string.Join("\n", failures);
        }

        var title = automatic ? "Automatic cleanup results" : "Cleanup results";
        CompleteOperationProgress($"Cleanup finished: {removed.Count} removed or recycled; {failures.Count} failed.");
        MessageBox.Show(this, summary, failures.Count == 0 ? title : $"{title} — partial",
            MessageBoxButton.OK, failures.Count == 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
        try
        {
            _historyService.Add(new UninstallRecord
            {
                ApplicationName = application.Name,
                CompletedAt = DateTime.UtcNow,
                Result = $"{(automatic ? "Automatic cleanup" : forced ? "Forced cleanup" : "Leftover cleanup")}: {removed.Count} removed or recycled; {failures.Count} failed."
            });
            LoadHistory();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"Cleanup finished, but its result could not be saved to history.\n\n{exception.Message}",
                "History could not be saved", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        await RefreshApplicationsAsync();
    }

    private void ShowCandidatePreview(InstalledApplication application, IReadOnlyList<CleanupCandidate> candidates)
    {
        var report = new System.Text.StringBuilder();
        report.AppendLine($"Exact-name matches for {application.Name}");
        report.AppendLine();
        report.AppendLine(candidates.Count == 0
            ? "No candidates found."
            : string.Join(Environment.NewLine, candidates.Select(candidate => $"• {candidate.Type}: {candidate.Location}")));
        report.AppendLine();
        report.AppendLine("This is a read-only preview. Exact-name matching does not prove ownership; cleanup is offered only after Nexa observes the registered uninstaller finish successfully and the application registration disappears.");
        MessageBox.Show(this, report.ToString(), "Leftover preview", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void OpenLocation_Click(object sender, RoutedEventArgs e)
    {
        if (AppGrid.SelectedItem is not InstalledApplication application || string.IsNullOrWhiteSpace(application.InstallLocation))
        {
            MessageBox.Show(this, "The selected program does not have a registered install location.",
                "Open folder", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (!Directory.Exists(application.InstallLocation))
        {
            MessageBox.Show(this, "The registered install folder no longer exists.",
                "Open folder", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = application.InstallLocation,
                UseShellExecute = true
            });
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"The folder could not be opened.\n\n{exception.Message}",
                "Open folder", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OpenUninstallKey_Click(object sender, RoutedEventArgs e)
    {
        if (AppGrid.SelectedItems.Count != 1 || AppGrid.SelectedItem is not InstalledApplication application)
        {
            MessageBox.Show(this, "Select exactly one program first.",
                "Open uninstall registry key", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            RegistryEditorService.Open(application);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Security.SecurityException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            MessageBox.Show(this, $"The uninstall registry key could not be opened.\n\n{exception.Message}",
                "Registry Editor error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Print_Click(object sender, RoutedEventArgs e)
    {
        var printingHistory = HistoryPanel.Visibility == Visibility.Visible;
        var title = printingHistory ? "Nexa Uninstaller — uninstall history" : "Nexa Uninstaller — installed programs";
        var headers = printingHistory
            ? new[] { "Application", "Date", "Result" }
            : new[] { "Application", "Publisher", "Version", "Installed", "Size" };
        var rows = printingHistory
            ? HistoryGrid.Items.OfType<UninstallRecord>()
                .Select(record => new[] { record.ApplicationName, record.DisplayDate, record.Result }).ToArray()
            : AppGrid.Items.OfType<InstalledApplication>()
                .Select(application => new[]
                {
                    application.Name,
                    application.Publisher,
                    application.Version,
                    application.DisplayInstallDate,
                    application.DisplaySize
                }).ToArray();

        if (rows.Length == 0)
        {
            MessageBox.Show(this, "There are no rows in the current view to print.",
                "Print view", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            var document = CreatePrintDocument(title, headers, rows);
            var dialog = new PrintDialog();
            if (dialog.ShowDialog() != true)
            {
                return;
            }

            dialog.PrintDocument(((IDocumentPaginatorSource)document).DocumentPaginator, title);
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException
            or System.ComponentModel.Win32Exception or System.Printing.PrintSystemException)
        {
            MessageBox.Show(this, $"The current view could not be printed.\n\n{exception.Message}",
                "Print error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static FlowDocument CreatePrintDocument(string title, IReadOnlyList<string> headers, IReadOnlyList<string[]> rows)
    {
        var document = new FlowDocument
        {
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 9,
            PagePadding = new Thickness(32)
        };
        document.Blocks.Add(new Paragraph(new Run(title))
        {
            FontSize = 18,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(0, 0, 0, 5)
        });
        document.Blocks.Add(new Paragraph(new Run($"Generated {DateTime.Now:g} · {rows.Count} row(s)"))
        {
            Foreground = Brushes.DimGray,
            Margin = new Thickness(0, 0, 0, 14)
        });

        var table = new Table { CellSpacing = 0 };
        foreach (var _ in headers)
        {
            table.Columns.Add(new TableColumn { Width = new GridLength(1, GridUnitType.Star) });
        }

        var headerGroup = new TableRowGroup();
        var headerRow = new TableRow { Background = Brushes.LightGray };
        foreach (var header in headers)
        {
            headerRow.Cells.Add(CreatePrintCell(header, header: true));
        }

        headerGroup.Rows.Add(headerRow);
        table.RowGroups.Add(headerGroup);

        var bodyGroup = new TableRowGroup();
        foreach (var values in rows)
        {
            var row = new TableRow();
            foreach (var value in values)
            {
                row.Cells.Add(CreatePrintCell(value, header: false));
            }

            bodyGroup.Rows.Add(row);
        }

        table.RowGroups.Add(bodyGroup);
        document.Blocks.Add(table);
        return document;
    }

    private static TableCell CreatePrintCell(string value, bool header)
    {
        var paragraph = new Paragraph(new Run(value)) { Margin = new Thickness(0) };
        if (header)
        {
            paragraph.FontWeight = FontWeights.Bold;
        }

        return new TableCell(paragraph)
        {
            Padding = new Thickness(5),
            BorderBrush = Brushes.LightGray,
            BorderThickness = new Thickness(0, 0, 1, 1)
        };
    }

    private void ExportInventory_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Export installed application inventory",
            Filter = "CSV file (*.csv)|*.csv",
            FileName = "nexa-application-inventory.csv",
            DefaultExt = ".csv",
            AddExtension = true
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            var rows = new List<string>
            {
                "Name,Publisher,Version,InstallDate,EstimatedSize,InstallLocation,UninstallCommand,RegistryScope"
            };
            rows.AddRange(_applications.Select(application => string.Join(",",
                Csv(application.Name),
                Csv(application.Publisher),
                Csv(application.Version),
                Csv(application.InstallDate),
                Csv(application.DisplaySize),
                Csv(application.InstallLocation),
                Csv(application.UninstallCommand),
                Csv(application.RegistryScope))));
            File.WriteAllLines(dialog.FileName, rows, System.Text.Encoding.UTF8);
            MessageBox.Show(this, $"Exported {_applications.Count} applications.",
                "Export complete", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"The inventory could not be exported.\n\n{exception.Message}",
                "Export error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static string Csv(string value) => $"\"{value.Replace("\"", "\"\"")}\"";

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (IsInitialized)
        {
            ApplySearch();
        }
    }

    private void AppGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (AppGrid.SelectedItem is InstalledApplication application)
        {
            LastUpdatedText.Text = $"Selected: {application.Name}";
            LastUpdatedText.ToolTip = application.DisplayInstallLocation;
        }

        UpdateActionAvailability();
    }

    private async void AppGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source
            && ItemsControl.ContainerFromElement(AppGrid, source) is DataGridRow row
            && row.Item is InstalledApplication application)
        {
            row.IsSelected = true;
            await RunUninstallAsync([application], UninstallMode.Standard, batch: false);
        }
    }

    private void AppGrid_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source)
        {
            return;
        }

        if (ItemsControl.ContainerFromElement(AppGrid, source) is DataGridRow row)
        {
            if (!row.IsSelected)
            {
                AppGrid.SelectedItems.Clear();
            }

            row.IsSelected = true;
            row.Focus();
        }
    }

    private async void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F)
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
        }
        else if (e.Key == Key.F5)
        {
            await RefreshApplicationsAsync();
            e.Handled = true;
        }
        else if (e.Key == Key.Delete && AppGrid.IsKeyboardFocusWithin)
        {
            if (AppGrid.SelectedItems.Count > 1)
            {
                BatchUninstall_Click(this, new RoutedEventArgs());
            }
            else
            {
                Uninstall_Click(this, new RoutedEventArgs());
            }

            e.Handled = true;
        }
    }

    private void UpdateActionAvailability()
    {
        var selected = AppGrid.SelectedItems.OfType<InstalledApplication>().ToArray();
        var application = selected.Length == 1 ? selected[0] : null;
        UninstallButton.IsEnabled = !_isUninstallRunning
            && application is not null
            && HasUninstallCommand(application, UninstallMode.Standard);
        QuickUninstallButton.IsEnabled = !_isUninstallRunning
            && application is not null
            && HasUninstallCommand(application, UninstallMode.Quick);
        BatchUninstallButton.IsEnabled = !_isUninstallRunning
            && selected.Length > 1
            && selected.All(item => HasUninstallCommand(item, UninstallMode.Standard));
        BatchUninstallButton.Content = selected.Length > 1
            ? $"Batch uninstall ({selected.Length})"
            : "Batch uninstall";
        if (selected.Length > 1 && selected.Any(item => !HasUninstallCommand(item, UninstallMode.Standard)))
        {
            BatchUninstallButton.ToolTip = "Every selected program must have a registered uninstall command.";
        }
        else
        {
            BatchUninstallButton.ToolTip = "Runs selected registered uninstallers one at a time.";
        }

        ForceCleanupButton.IsEnabled = !_isUninstallRunning && application is not null;
        RefreshButton.IsEnabled = !_isUninstallRunning && !_isInventoryRefreshing;
        OpenLocationButton.IsEnabled = application is not null
            && !string.IsNullOrWhiteSpace(application.InstallLocation)
            && Directory.Exists(application.InstallLocation);
        ScanButton.IsEnabled = application is not null && !_isUninstallRunning;
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await RefreshApplicationsAsync();

    private void LoadHistory()
    {
        try
        {
            _history = _historyService.Load();
            HistoryGrid.ItemsSource = _history;
            HistoryCountText.Text = _history.Count.ToString();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _history = [];
            HistoryGrid.ItemsSource = _history;
            HistoryCountText.Text = "0";
            MessageBox.Show(this, $"Uninstall history could not be loaded.\n\n{exception.Message}",
                "History error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ProgramsNav_Click(object sender, RoutedEventArgs e)
    {
        ShowPage(ProgramsPanel, "Installed programs", "Review software registered on this PC and manage uninstallers.",
            "Select programs for standard, quick, or sequential batch uninstall. Force cleanup is limited to reviewed, exact-match candidates.",
            ProgramsNav);
    }

    private void HistoryNav_Click(object sender, RoutedEventArgs e)
    {
        ShowPage(HistoryPanel, "Uninstall history", "A local record of uninstallers launched from Nexa Uninstaller.",
            "Uninstall and cleanup results are stored locally.", HistoryNav);
        LoadHistory();
    }

    private void CleanupSettingsNav_Click(object sender, RoutedEventArgs e)
    {
        ShowPage(CleanupSettingsPanel, "Cleanup settings", "Choose whether supported leftovers are reviewed or cleaned automatically.",
            "Automatic cleanup is optional and limited to supported exact-name candidates.", CleanupSettingsNav);
    }

    private void GeneralSettingsNav_Click(object sender, RoutedEventArgs e)
    {
        ShowPage(GeneralSettingsPanel, "Appearance & settings", "Personalize Nexa and move your preferences between installations.",
            "Settings files contain local preferences only; imported automatic cleanup remains subject to confirmation.", GeneralSettingsNav);
    }

    private void AdvancedToolsNav_Click(object sender, RoutedEventArgs e)
    {
        ShowPage(AdvancedToolsPanel, "Advanced tools", "See which advanced capabilities are available in this build.",
            "Capabilities marked not yet available are not implemented.", AdvancedToolsNav);
    }

    private void ReportProblemNav_Click(object sender, RoutedEventArgs e)
    {
        ShowPage(ReportProblemPanel, "Report a problem", "Review the diagnostic details before opening a GitHub issue.",
            "You review and submit issues on GitHub; the app does not submit automatically.", ReportProblemNav);
    }

    private void OpenBugReport_Click(object sender, RoutedEventArgs e)
    {
        var includeSystemDetails = IncludeSystemDetailsCheckBox.IsChecked == true;
        var disclosure = includeSystemDetails
            ? "The form will include Nexa version, Windows version/build, language, and basic architecture/runtime details. Installation method will be set to “Not sure.”"
            : "App and system details will not be prefilled.";
        var confirmation = $"{disclosure}\n\nThe repository is public. GitHub receives the selected details when the form opens, and the issue will be public if you submit it. You can review or remove the details in your browser. Continue?";
        if (MessageBox.Show(this, confirmation, "Review public bug report",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = BugReportService.CreateIssueUri(includeSystemDetails).AbsoluteUri,
                UseShellExecute = true
            });
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
        {
            MessageBox.Show(this, $"The GitHub issue form could not be opened.\n\n{exception.Message}",
                "Could not open GitHub", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void IncludeSystemDetailsCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (IsInitialized)
        {
            UpdateSystemDetailsPreviewVisibility();
        }
    }

    private void UpdateSystemDetailsPreviewVisibility()
    {
        SystemDetailsPreviewBorder.Visibility = IncludeSystemDetailsCheckBox.IsChecked == true
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void ShowPage(Grid activePanel, string title, string subtitle, string footer, Button activeButton)
    {
        ProgramsPanel.Visibility = activePanel == ProgramsPanel ? Visibility.Visible : Visibility.Collapsed;
        HistoryPanel.Visibility = activePanel == HistoryPanel ? Visibility.Visible : Visibility.Collapsed;
        CleanupSettingsPanel.Visibility = activePanel == CleanupSettingsPanel ? Visibility.Visible : Visibility.Collapsed;
        GeneralSettingsPanel.Visibility = activePanel == GeneralSettingsPanel ? Visibility.Visible : Visibility.Collapsed;
        AdvancedToolsPanel.Visibility = activePanel == AdvancedToolsPanel ? Visibility.Visible : Visibility.Collapsed;
        ReportProblemPanel.Visibility = activePanel == ReportProblemPanel ? Visibility.Visible : Visibility.Collapsed;
        PrintButton.Visibility = activePanel == ProgramsPanel || activePanel == HistoryPanel
            ? Visibility.Visible
            : Visibility.Collapsed;
        RefreshButton.Visibility = activePanel == ProgramsPanel ? Visibility.Visible : Visibility.Collapsed;
        PageTitle.Text = title;
        PageSubtitle.Text = subtitle;
        PageFooterText.Text = footer;
        SetActiveNavigation(activeButton);
    }

    private void Backups_Click(object sender, RoutedEventArgs e)
    {
        var window = new BackupManagerWindow(_backupService) { Owner = this };
        window.ShowDialog();
    }

    private void SetActiveNavigation(Button activeButton)
    {
        var inactiveBackground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.Transparent);
        var inactiveForeground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(182, 190, 210));
        foreach (var button in new[] { ProgramsNav, HistoryNav, BackupNav, CleanupSettingsNav, GeneralSettingsNav, AdvancedToolsNav, ReportProblemNav })
        {
            button.Background = inactiveBackground;
            button.Foreground = inactiveForeground;
        }

        activeButton.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(42, 49, 80));
        activeButton.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.White);
    }
}
