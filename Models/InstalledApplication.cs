using System.Globalization;
using Microsoft.Win32;

namespace NexaUninstaller.Models;

public sealed class InstalledApplication
{
    public required string Name { get; init; }
    public string Publisher { get; init; } = "Unknown publisher";
    public string Version { get; init; } = "—";
    public string RegisteredDisplayIcon { get; init; } = "";
    public string InstallLocation { get; init; } = "";
    public string UninstallCommand { get; init; } = "";
    public string QuietUninstallCommand { get; init; } = "";
    public string RegistryKeyPath { get; init; } = "";
    public RegistryHive? RegisteredHive { get; init; }
    public RegistryView? RegisteredView { get; init; }
    public string RegisteredUninstallSubKey { get; init; } = "";
    public string RegistryScope { get; init; } = "";
    public string InstallDate { get; init; } = "";
    public long? EstimatedSizeKilobytes { get; init; }
    public bool IsSystemComponent { get; init; }

    public string DisplayInstallDate => string.IsNullOrWhiteSpace(InstallDate) ? "—" : InstallDate;
    public string DisplayInstallLocation => string.IsNullOrWhiteSpace(InstallLocation) ? "Not registered" : InstallLocation;
    public string DisplayUninstallCommand => string.IsNullOrWhiteSpace(UninstallCommand) ? "No command registered" : UninstallCommand;
    public string DisplaySize => EstimatedSizeKilobytes is > 0
        ? FormatSize(EstimatedSizeKilobytes.Value * 1024)
        : "—";

    public string Initials
    {
        get
        {
            var words = Name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return words.Length > 1
                ? string.Concat(char.ToUpperInvariant(words[0][0]), char.ToUpperInvariant(words[1][0]))
                : Name[..Math.Min(Name.Length, 2)].ToUpperInvariant();
        }
    }

    private static string FormatSize(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double size = bytes;
        var unit = 0;
        while (size >= 1024 && unit < units.Length - 1)
        {
            size /= 1024;
            unit++;
        }

        return $"{size.ToString(size >= 100 ? "0" : "0.0", CultureInfo.InvariantCulture)} {units[unit]}";
    }
}
