using Microsoft.Win32;
using NexaUninstaller.Models;

namespace NexaUninstaller.Services;

public sealed class ApplicationDiscoveryService
{
    private const string UninstallSubKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    public IReadOnlyList<InstalledApplication> Discover()
    {
        var applications = new List<InstalledApplication>();

        ReadHive(RegistryHive.LocalMachine, RegistryView.Registry64, "This computer · 64-bit", applications);
        ReadHive(RegistryHive.LocalMachine, RegistryView.Registry32, "This computer · 32-bit", applications);
        ReadHive(RegistryHive.CurrentUser, RegistryView.Registry64, "Current user · 64-bit", applications);
        ReadHive(RegistryHive.CurrentUser, RegistryView.Registry32, "Current user · 32-bit", applications);

        return applications
            .Where(application => !application.IsSystemComponent)
            .GroupBy(application => $"{Normalize(application.Name)}|{Normalize(application.Publisher)}|{application.Version}", StringComparer.OrdinalIgnoreCase)
            .Select(group => group.OrderByDescending(application => application.UninstallCommand.Length > 0).First())
            .OrderBy(application => application.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
    }

    private static void ReadHive(
        RegistryHive hive,
        RegistryView view,
        string scope,
        ICollection<InstalledApplication> applications)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, view);
            using var uninstallKey = baseKey.OpenSubKey(UninstallSubKey);
            if (uninstallKey is null)
            {
                return;
            }

            foreach (var subKeyName in uninstallKey.GetSubKeyNames())
            {
                try
                {
                    using var entry = uninstallKey.OpenSubKey(subKeyName);
                    if (entry is null)
                    {
                        continue;
                    }

                    var name = ReadString(entry, "DisplayName");
                    if (string.IsNullOrWhiteSpace(name))
                    {
                        continue;
                    }

                    var size = entry.GetValue("EstimatedSize");
                    applications.Add(new InstalledApplication
                    {
                        Name = name.Trim(),
                        Publisher = ReadString(entry, "Publisher") is { Length: > 0 } publisher ? publisher.Trim() : "Unknown publisher",
                        Version = ReadString(entry, "DisplayVersion") is { Length: > 0 } version ? version.Trim() : "—",
                        RegisteredDisplayIcon = ReadString(entry, "DisplayIcon").Trim(),
                        InstallLocation = ReadString(entry, "InstallLocation").Trim(),
                        UninstallCommand = ReadString(entry, "UninstallString").Trim(),
                        QuietUninstallCommand = ReadString(entry, "QuietUninstallString").Trim(),
                        RegistryKeyPath = $@"{hive}\{UninstallSubKey}\{subKeyName}",
                        RegisteredHive = hive,
                        RegisteredView = view,
                        RegisteredUninstallSubKey = $@"{UninstallSubKey}\{subKeyName}",
                        RegistryScope = scope,
                        InstallDate = FormatInstallDate(ReadString(entry, "InstallDate")),
                        EstimatedSizeKilobytes = size is int value && value > 0 ? value : null,
                        IsSystemComponent = ReadDword(entry, "SystemComponent") == 1
                    });
                }
                catch (UnauthorizedAccessException)
                {
                    // Some registration entries are intentionally unreadable; skip only that entry.
                }
                catch (IOException)
                {
                    // Registry entries can disappear while the inventory is being read.
                }
            }
        }
        catch (UnauthorizedAccessException)
        {
            // A registry view may not be readable for the current user.
        }
        catch (IOException)
        {
            // A registry view may be unavailable on this Windows installation.
        }
    }

    private static string ReadString(RegistryKey key, string name)
        => key.GetValue(name) as string ?? "";

    private static int? ReadDword(RegistryKey key, string name)
        => key.GetValue(name) is int value ? value : null;

    private static string FormatInstallDate(string raw)
        => DateTime.TryParseExact(raw, "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out var date)
            ? date.ToString("MMM d, yyyy")
            : raw;

    private static string Normalize(string value)
        => new(value.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
}
