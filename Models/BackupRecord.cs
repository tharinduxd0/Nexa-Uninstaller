using Microsoft.Win32;

namespace NexaUninstaller.Models;

public sealed class BackupRecord
{
    public required string Id { get; init; }
    public required string ApplicationName { get; init; }
    public required string RegistryPath { get; init; }
    public required string BackupFile { get; init; }
    public required string Sha256 { get; init; }
    public required RegistryHive Hive { get; init; }
    public required RegistryView View { get; init; }
    public required DateTime CreatedAtUtc { get; init; }
    public string Status { get; set; } = "Backup created";

    public string DisplayDate => CreatedAtUtc.ToLocalTime().ToString("MMM d, yyyy h:mm tt");
}
