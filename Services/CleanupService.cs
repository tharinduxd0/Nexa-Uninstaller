using Microsoft.VisualBasic.FileIO;
using NexaUninstaller.Models;

namespace NexaUninstaller.Services;

public sealed class CleanupService(BackupService backupService, LeftoverPreviewService previewService)
{
    public void Remove(CleanupCandidate candidate, InstalledApplication application)
    {
        if (candidate.Type == "Folder")
        {
            if (!previewService.IsSafeFolderCandidate(candidate, application))
            {
                throw new InvalidOperationException("The folder is outside the allowed application-data locations or is no longer safe to remove.");
            }

            if (!Directory.Exists(candidate.FileSystemPath))
            {
                throw new DirectoryNotFoundException("The selected folder no longer exists.");
            }

            FileSystem.DeleteDirectory(candidate.FileSystemPath, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
            return;
        }

        if (candidate.Type == "Registry key")
        {
            if (!previewService.IsSafeRegistryCandidate(candidate, application))
            {
                throw new InvalidOperationException("The selected registry key is not a supported exact-match candidate for this application.");
            }

            backupService.BackupAndDeleteRegistryKey(candidate, application.Name);
            return;
        }

        throw new InvalidOperationException("The selected result type is not supported.");
    }
}
