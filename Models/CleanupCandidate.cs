using Microsoft.Win32;

namespace NexaUninstaller.Models;

public sealed class CleanupCandidate
{
    public required string Type { get; init; }
    public required string Location { get; init; }
    public required string Evidence { get; init; }
    public string? FileSystemPath { get; init; }
    public RegistryHive? RegistryHive { get; init; }
    public RegistryView? RegistryView { get; init; }
    public string? RegistrySubKey { get; init; }
    public bool IsRegisteredInstallLocation { get; set; }
    public bool IsUninstallRegistration { get; set; }
    public bool IsSelected { get; set; }
}
