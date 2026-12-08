namespace NexaUninstaller.Models;

public sealed class UninstallRecord
{
    public required string ApplicationName { get; init; }
    public required DateTime CompletedAt { get; init; }
    public required string Result { get; init; }

    public string DisplayDate => CompletedAt.ToLocalTime().ToString("MMM d, yyyy  h:mm tt");
}
