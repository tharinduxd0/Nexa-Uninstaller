using System.IO;
using System.Globalization;
using Microsoft.Win32;
using NexaUninstaller.Models;
using NexaUninstaller.Services;
using NexaUninstaller.Converters;

var checks = new List<(string Name, Action Run)>
{
    ("Application discovery returns named, sorted entries", TestDiscovery),
    ("Registry Editor targets the selected uninstall hive and view", TestRegistryEditorTarget),
    ("Registered application icons parse and extract", TestApplicationIcon),
    ("Bug report opens a structured form with consent-gated details", TestBugReport),
    ("Quick uninstall selects only the registered quiet command", TestUninstallCommandSelection),
    ("Automatic cleanup preference persists and defaults off", TestAutomaticCleanupSetting),
    ("Settings import and export preserve validated preferences", TestSettingsImportExport),
    ("Forced cleanup restricts folders and uninstall records to the selected application", TestForcedCleanupGuards),
    ("Leftover scanner restricts folder candidates to exact app-data children", TestFolderCandidateGuard),
    ("Registry cleanup backs up, deletes, and restores a test key", TestRegistryBackupRoundTrip)
};

var failed = 0;
foreach (var check in checks)
{
    try
    {
        check.Run();
        Console.WriteLine($"PASS  {check.Name}");
    }
    catch (Exception exception)
    {
        failed++;
        Console.Error.WriteLine($"FAIL  {check.Name}: {exception.Message}");
    }
}

Console.WriteLine($"{checks.Count - failed}/{checks.Count} checks passed.");
return failed == 0 ? 0 : 1;

static void TestDiscovery()
{
    var applications = new ApplicationDiscoveryService().Discover();
    if (applications.Any(application => string.IsNullOrWhiteSpace(application.Name)))
    {
        throw new InvalidOperationException("The inventory included a blank application name.");
    }

    var names = applications.Select(application => application.Name).ToArray();
    if (!names.SequenceEqual(names.OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)))
    {
        throw new InvalidOperationException("The inventory is not sorted by application name.");
    }
}

static void TestRegistryEditorTarget()
{
    var entry = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\NexaEditorSmoke";
    var machine32 = RegistryEditorService.BuildTargetPath(new InstalledApplication
    {
        Name = "Machine 32-bit",
        RegisteredHive = RegistryHive.LocalMachine,
        RegisteredView = RegistryView.Registry32,
        RegisteredUninstallSubKey = entry
    });
    var expectedMachine32 = Environment.Is64BitOperatingSystem
        ? @"Computer\HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\NexaEditorSmoke"
        : @"Computer\HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\NexaEditorSmoke";
    if (!string.Equals(machine32, expectedMachine32, StringComparison.OrdinalIgnoreCase))
    {
        throw new InvalidOperationException("The machine registry view was not mapped to its Registry Editor path.");
    }

    var machine64 = RegistryEditorService.BuildTargetPath(new InstalledApplication
    {
        Name = "Machine 64-bit",
        RegisteredHive = RegistryHive.LocalMachine,
        RegisteredView = RegistryView.Registry64,
        RegisteredUninstallSubKey = entry
    });
    if (!machine64.Equals(@"Computer\HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\NexaEditorSmoke",
            StringComparison.OrdinalIgnoreCase))
    {
        throw new InvalidOperationException("The 64-bit machine registry path was redirected unexpectedly.");
    }

    var user32 = RegistryEditorService.BuildTargetPath(new InstalledApplication
    {
        Name = "User 32-bit",
        RegisteredHive = RegistryHive.CurrentUser,
        RegisteredView = RegistryView.Registry32,
        RegisteredUninstallSubKey = entry
    });
    if (!user32.Equals(@"Computer\HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\NexaEditorSmoke",
            StringComparison.OrdinalIgnoreCase))
    {
        throw new InvalidOperationException("The shared per-user registry key was incorrectly redirected.");
    }

    try
    {
        RegistryEditorService.BuildTargetPath(new InstalledApplication
        {
            Name = "Invalid registration",
            RegisteredHive = RegistryHive.LocalMachine,
            RegisteredView = RegistryView.Registry64,
            RegisteredUninstallSubKey = @"SOFTWARE\Unrelated\NexaEditorSmoke"
        });
    }
    catch (InvalidOperationException)
    {
        return;
    }

    throw new InvalidOperationException("An arbitrary registry key was accepted as an uninstall registration.");
}

static void TestApplicationIcon()
{
    var path = Path.Combine(Environment.SystemDirectory, "shell32.dll");
    var parsed = ApplicationIconConverter.ParseLocation($"\"{path}\",-1");
    if (!string.Equals(parsed.Path, path, StringComparison.OrdinalIgnoreCase) || parsed.Index != -1)
    {
        throw new InvalidOperationException("The registered icon path or resource index was parsed incorrectly.");
    }

    var converter = new ApplicationIconConverter();
    var icon = converter.Convert($"\"{path}\",0", typeof(System.Windows.Media.Imaging.BitmapSource), null!,
        CultureInfo.InvariantCulture);
    if (icon is not System.Windows.Media.Imaging.BitmapSource)
    {
        throw new InvalidOperationException("The registered executable icon could not be extracted.");
    }
}

static void TestBugReport()
{
    var details = BugReportService.GetSystemDetails();
    foreach (var expected in new[] { "Nexa version:", "Windows:", "OS architecture:", "Process architecture:", ".NET runtime:" })
    {
        if (!details.Contains(expected, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"System details are missing '{expected}'.");
        }
    }

    if ((!string.IsNullOrEmpty(Environment.UserName)
            && details.Contains(Environment.UserName, StringComparison.OrdinalIgnoreCase))
        || (!string.IsNullOrEmpty(Environment.MachineName)
            && details.Contains(Environment.MachineName, StringComparison.OrdinalIgnoreCase)))
    {
        throw new InvalidOperationException("System details included a user or device name.");
    }

    var withDetails = BugReportService.CreateIssueUri(includeSystemDetails: true);
    if (withDetails.Host != "github.com" || withDetails.AbsolutePath != "/tharinduxd0/Nexa-Uninstaller/issues/new")
    {
        throw new InvalidOperationException("The bug-report URI does not target the configured GitHub issue form.");
    }

    var includedParameters = ReadIssueParameters(withDetails);
    if (includedParameters["template"] != "bug_report.yml"
        || includedParameters["title"] != "Bug report: Nexa Uninstaller"
        || includedParameters["nexa-version"] != typeof(NexaUninstaller.App).Assembly.GetName().Version!.ToString(3)
        || includedParameters["installed-with"] != "Not sure"
        || includedParameters["language"] != "en"
        || !includedParameters["system-version"].Contains(Environment.OSVersion.Version.Build.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
        || !includedParameters["basic-diagnostics"].Contains("OS architecture:", StringComparison.Ordinal)
        || !includedParameters["basic-diagnostics"].Contains(".NET runtime:", StringComparison.Ordinal))
    {
        throw new InvalidOperationException("The opted-in details were not mapped to the structured GitHub issue fields.");
    }

    var withoutDetails = BugReportService.CreateIssueUri(includeSystemDetails: false);
    var excludedParameters = ReadIssueParameters(withoutDetails);
    if (excludedParameters.ContainsKey("system")
        || excludedParameters.ContainsKey("system-version")
        || excludedParameters.ContainsKey("nexa-version")
        || excludedParameters.ContainsKey("basic-diagnostics"))
    {
        throw new InvalidOperationException("The issue URI included app or system details when the option was disabled.");
    }
}

static Dictionary<string, string> ReadIssueParameters(Uri issueUri)
{
    return issueUri.Query.TrimStart('?')
        .Split('&', StringSplitOptions.RemoveEmptyEntries)
        .Select(parameter => parameter.Split('=', 2))
        .ToDictionary(
            parameter => Uri.UnescapeDataString(parameter[0]),
            parameter => Uri.UnescapeDataString(parameter[1]),
            StringComparer.Ordinal);
}

static void TestUninstallCommandSelection()
{
    var application = new InstalledApplication
    {
        Name = "Nexa smoke test",
        UninstallCommand = "standard-uninstall.exe /remove",
        QuietUninstallCommand = "quiet-uninstall.exe /silent"
    };

    if (UninstallService.SelectCommand(application, UninstallMode.Standard) != application.UninstallCommand
        || UninstallService.SelectCommand(application, UninstallMode.Quick) != application.QuietUninstallCommand)
    {
        throw new InvalidOperationException("The uninstall mode selected an unexpected registered command.");
    }

    try
    {
        UninstallService.SelectCommand(new InstalledApplication
        {
            Name = "No quiet command",
            UninstallCommand = "standard-uninstall.exe /remove"
        }, UninstallMode.Quick);
    }
    catch (InvalidOperationException exception) when (exception.Message.Contains("quiet", StringComparison.OrdinalIgnoreCase))
    {
        return;
    }

    throw new InvalidOperationException("Quick uninstall accepted an application without a quiet command.");
}

static void TestAutomaticCleanupSetting()
{
    var temporaryRoot = Path.Combine(Path.GetTempPath(), $"NexaSettingsSmoke-{Guid.NewGuid():N}");
    try
    {
        var settings = new SettingsService(temporaryRoot);
        settings.Load();
        if (settings.AutomaticCleanupEnabled)
        {
            throw new InvalidOperationException("Automatic cleanup should default to off.");
        }

        settings.SaveAutomaticCleanupEnabled(true);
        var reloaded = new SettingsService(temporaryRoot);
        reloaded.Load();
        if (!reloaded.AutomaticCleanupEnabled)
        {
            throw new InvalidOperationException("The enabled automatic-cleanup preference was not persisted.");
        }

        reloaded.SaveAutomaticCleanupEnabled(false);
        var disabled = new SettingsService(temporaryRoot);
        disabled.Load();
        if (disabled.AutomaticCleanupEnabled)
        {
            throw new InvalidOperationException("The disabled automatic-cleanup preference was not persisted.");
        }

        var settingsDirectory = Path.Combine(temporaryRoot, "NexaUninstaller");
        Directory.CreateDirectory(settingsDirectory);
        File.WriteAllText(Path.Combine(settingsDirectory, "settings.json"), "{");
        var invalid = new SettingsService(temporaryRoot);
        try
        {
            invalid.Load();
            throw new InvalidOperationException("Invalid settings JSON should be reported.");
        }
        catch (InvalidDataException)
        {
            if (invalid.AutomaticCleanupEnabled)
            {
                throw new InvalidOperationException("Invalid settings must not enable automatic cleanup.");
            }
        }
    }
    finally
    {
        if (Directory.Exists(temporaryRoot))
        {
            Directory.Delete(temporaryRoot, recursive: true);
        }
    }
}

static void TestSettingsImportExport()
{
    var temporaryRoot = Path.Combine(Path.GetTempPath(), $"NexaSettingsTransferSmoke-{Guid.NewGuid():N}");
    try
    {
        var source = new SettingsService(Path.Combine(temporaryRoot, "source"));
        source.Load();
        source.SaveAppearance("Dark", "#0F766E");
        source.SaveAutomaticCleanupEnabled(true);

        var exportPath = Path.Combine(temporaryRoot, "nexa-settings.json");
        source.ExportSettings(exportPath);
        var destination = new SettingsService(Path.Combine(temporaryRoot, "destination"));
        var imported = destination.ReadSettingsFile(exportPath);
        if (!imported.AutomaticCleanupEnabled || imported.Theme != "Dark" || imported.AccentColor != "#0F766E")
        {
            throw new InvalidOperationException("Export did not preserve all supported settings.");
        }

        destination.ApplySettings(imported);
        var reloaded = new SettingsService(Path.Combine(temporaryRoot, "destination"));
        reloaded.Load();
        if (!reloaded.AutomaticCleanupEnabled || reloaded.Theme != "Dark" || reloaded.AccentColor != "#0F766E")
        {
            throw new InvalidOperationException("Imported settings were not persisted.");
        }

        var legacyRoot = Path.Combine(temporaryRoot, "legacy");
        var legacyDirectory = Path.Combine(legacyRoot, "NexaUninstaller");
        Directory.CreateDirectory(legacyDirectory);
        File.WriteAllText(Path.Combine(legacyDirectory, "settings.json"), """{"AutomaticCleanupEnabled":true}""");
        var legacy = new SettingsService(legacyRoot);
        legacy.Load();
        if (!legacy.AutomaticCleanupEnabled || legacy.Theme != SettingsService.DefaultTheme
            || legacy.AccentColor != SettingsService.DefaultAccentColor)
        {
            throw new InvalidOperationException("Legacy settings did not load with safe appearance defaults.");
        }

        var invalidPath = Path.Combine(temporaryRoot, "invalid-settings.json");
        File.WriteAllText(invalidPath,
            """{"SchemaVersion":1,"AutomaticCleanupEnabled":false,"Theme":"System","AccentColor":"#FFFFFF"}""");
        try
        {
            destination.ReadSettingsFile(invalidPath);
        }
        catch (InvalidDataException)
        {
            return;
        }

        throw new InvalidOperationException("Unsupported imported settings were accepted.");
    }
    finally
    {
        if (Directory.Exists(temporaryRoot))
        {
            Directory.Delete(temporaryRoot, recursive: true);
        }
    }
}

static void TestForcedCleanupGuards()
{
    var name = $"NexaSmoke-{Guid.NewGuid():N}";
    var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), name);
    var uninstallSubKey = $@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{name}";
    var backupRoot = Path.Combine(Path.GetTempPath(), $"NexaForcedCleanup-{Guid.NewGuid():N}");
    Directory.CreateDirectory(directory);

    try
    {
        using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64))
        using (var uninstallKey = baseKey.CreateSubKey(uninstallSubKey))
        {
            if (uninstallKey is null)
            {
                throw new InvalidOperationException("Could not create the isolated forced-cleanup test registration.");
            }

            uninstallKey.SetValue("DisplayName", name, RegistryValueKind.String);
        }

        var application = new InstalledApplication
        {
            Name = name,
            InstallLocation = directory,
            RegisteredHive = RegistryHive.CurrentUser,
            RegisteredView = RegistryView.Registry64,
            RegisteredUninstallSubKey = uninstallSubKey,
            RegistryKeyPath = $"HKEY_CURRENT_USER\\{uninstallSubKey}"
        };
        var previewService = new LeftoverPreviewService();
        var candidates = previewService.FindForcedRemovalCandidates(application);
        var installCandidate = candidates.Single(candidate => candidate.IsRegisteredInstallLocation);
        var registrationCandidate = candidates.Single(candidate => candidate.IsUninstallRegistration);

        if (!previewService.IsSafeFolderCandidate(installCandidate, application)
            || !previewService.IsSafeRegistryCandidate(registrationCandidate, application))
        {
            throw new InvalidOperationException("A valid application-owned candidate was rejected.");
        }

        var unrelatedRegistration = new CleanupCandidate
        {
            Type = "Registry key",
            Location = "HKCU\\unrelated",
            Evidence = "Invalid test candidate",
            RegistryHive = RegistryHive.CurrentUser,
            RegistryView = RegistryView.Registry64,
            RegistrySubKey = @"SOFTWARE\Unrelated",
            IsUninstallRegistration = true
        };
        var unrelatedFolder = new CleanupCandidate
        {
            Type = "Folder",
            Location = Path.GetTempPath(),
            Evidence = "Invalid test candidate",
            FileSystemPath = Path.GetTempPath(),
            IsRegisteredInstallLocation = true
        };
        if (previewService.IsSafeRegistryCandidate(unrelatedRegistration, application)
            || previewService.IsSafeFolderCandidate(unrelatedFolder, application))
        {
            throw new InvalidOperationException("An unrelated forced-cleanup candidate passed validation.");
        }

        var backupService = new BackupService(backupRoot);
        new CleanupService(backupService, previewService).Remove(registrationCandidate, application);
        using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64))
        using (var deletedKey = baseKey.OpenSubKey(uninstallSubKey))
        {
            if (deletedKey is not null)
            {
                throw new InvalidOperationException("The selected test uninstall registration still exists.");
            }
        }

        backupService.Restore(backupService.GetBackups().Single());
        using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64))
        using (var restoredKey = baseKey.OpenSubKey(uninstallSubKey))
        {
            if (!Equals(restoredKey?.GetValue("DisplayName"), name))
            {
                throw new InvalidOperationException("The forced-cleanup registration backup was not restored.");
            }
        }
    }
    finally
    {
        using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64))
        {
            baseKey.DeleteSubKeyTree(uninstallSubKey, throwOnMissingSubKey: false);
        }

        Directory.Delete(directory);
        if (Directory.Exists(backupRoot))
        {
            Directory.Delete(backupRoot, recursive: true);
        }
    }
}

static void TestFolderCandidateGuard()
{
    var root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    var name = $"NexaSmoke-{Guid.NewGuid():N}";
    var directory = Path.Combine(root, name);
    Directory.CreateDirectory(directory);

    try
    {
        var application = new InstalledApplication { Name = name };
        var candidate = new CleanupCandidate
        {
            Type = "Folder",
            Location = directory,
            Evidence = "Smoke-test fixture",
            FileSystemPath = directory
        };
        var outsideCandidate = new CleanupCandidate
        {
            Type = "Folder",
            Location = Path.GetTempPath(),
            Evidence = "Smoke-test fixture",
            FileSystemPath = Path.GetTempPath()
        };
        var service = new LeftoverPreviewService();
        if (!service.IsSafeFolderCandidate(candidate, application)
            || service.IsSafeFolderCandidate(outsideCandidate, application))
        {
            throw new InvalidOperationException("The folder safety guard returned an unexpected result.");
        }
    }
    finally
    {
        Directory.Delete(directory);
    }
}

static void TestRegistryBackupRoundTrip()
{
    var subKey = $@"SOFTWARE\NexaUninstallerSmoke-{Guid.NewGuid():N}";
    var temporaryStorage = Path.Combine(Path.GetTempPath(), $"NexaUninstallerSmoke-{Guid.NewGuid():N}");
    Directory.CreateDirectory(temporaryStorage);

    try
    {
        using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64))
        using (var key = baseKey.CreateSubKey(subKey))
        {
            if (key is null)
            {
                throw new InvalidOperationException("Could not create an isolated test registry key.");
            }

            key.SetValue("SmokeValue", "Before cleanup", RegistryValueKind.String);
        }

        var candidate = new CleanupCandidate
        {
            Type = "Registry key",
            Location = $"HKCU\\{subKey}",
            Evidence = "Isolated smoke-test key",
            RegistryHive = RegistryHive.CurrentUser,
            RegistryView = RegistryView.Registry64,
            RegistrySubKey = subKey
        };

        var backupService = new BackupService(temporaryStorage);
        var backup = backupService.BackupAndDeleteRegistryKey(candidate, "Nexa smoke test");
        using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64))
        using (var deletedKey = baseKey.OpenSubKey(subKey))
        {
            if (deletedKey is not null)
            {
                throw new InvalidOperationException("The test key still exists after cleanup.");
            }
        }

        backupService.Restore(backup);
        using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64))
        using (var restoredKey = baseKey.OpenSubKey(subKey))
        {
            if (!Equals(restoredKey?.GetValue("SmokeValue"), "Before cleanup"))
            {
                throw new InvalidOperationException("The original test value was not restored.");
            }
        }
    }
    finally
    {
        using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64))
        {
            baseKey.DeleteSubKeyTree(subKey, throwOnMissingSubKey: false);
        }

        Directory.Delete(temporaryStorage, recursive: true);
    }
}
