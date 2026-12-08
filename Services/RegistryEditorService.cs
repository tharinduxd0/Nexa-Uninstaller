using System.Diagnostics;
using Microsoft.Win32;
using NexaUninstaller.Models;

namespace NexaUninstaller.Services;

public static class RegistryEditorService
{
    private const string UninstallRoot = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
    private const string RegeditSettingsKey = @"Software\Microsoft\Windows\CurrentVersion\Applets\Regedit";

    public static string BuildTargetPath(InstalledApplication application)
    {
        var hive = application.RegisteredHive switch
        {
            RegistryHive.LocalMachine => "HKEY_LOCAL_MACHINE",
            RegistryHive.CurrentUser => "HKEY_CURRENT_USER",
            _ => throw new InvalidOperationException("The selected program does not have a supported registry hive.")
        };
        var view = application.RegisteredView
            ?? throw new InvalidOperationException("The selected program does not have a registered registry view.");
        if (view is not (RegistryView.Registry32 or RegistryView.Registry64))
        {
            throw new InvalidOperationException("The selected program has an unsupported registry view.");
        }

        var registeredPath = application.RegisteredUninstallSubKey.Trim('\\');
        var expectedPrefix = UninstallRoot + "\\";
        if (!registeredPath.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The selected program does not have a valid uninstall registry key.");
        }

        var entryName = registeredPath[expectedPrefix.Length..];
        if (string.IsNullOrWhiteSpace(entryName) || entryName.Contains('\\'))
        {
            throw new InvalidOperationException("The selected program has an invalid uninstall registry key.");
        }

        var targetPath = registeredPath;
        if (hive == "HKEY_LOCAL_MACHINE"
            && view == RegistryView.Registry32
            && Environment.Is64BitOperatingSystem)
        {
            // Registry Editor uses the physical WOW6432Node path for the 32-bit machine view.
            targetPath = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\" + entryName;
        }

        return $@"Computer\{hive}\{targetPath}";
    }

    public static void Open(InstalledApplication application)
    {
        var targetPath = BuildTargetPath(application);
        var hive = application.RegisteredHive!.Value;
        var view = application.RegisteredView!.Value;
        using (var baseKey = RegistryKey.OpenBaseKey(hive, view))
        using (var uninstallKey = baseKey.OpenSubKey(application.RegisteredUninstallSubKey, writable: false))
        {
            if (uninstallKey is null)
            {
                throw new IOException("The selected uninstall registry key no longer exists.");
            }
        }

        using (var regeditSettings = Registry.CurrentUser.CreateSubKey(RegeditSettingsKey, writable: true))
        {
            if (regeditSettings is null)
            {
                throw new IOException("Registry Editor settings could not be opened.");
            }

            regeditSettings.SetValue("LastKey", targetPath, RegistryValueKind.String);
        }

        var executable = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "regedit.exe");
        if (!File.Exists(executable))
        {
            throw new FileNotFoundException("Registry Editor could not be found.", executable);
        }

        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = executable,
            UseShellExecute = true
        });
        if (process is null)
        {
            throw new InvalidOperationException("Registry Editor did not start.");
        }
    }
}
