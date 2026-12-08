using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Win32;
using NexaUninstaller.Models;

namespace NexaUninstaller.Services;

public sealed class BackupService
{
    private readonly string _backupDirectory;
    private string ManifestPath => Path.Combine(_backupDirectory, "backups.json");

    public BackupService(string? localDataRoot = null)
    {
        _backupDirectory = Path.Combine(
            localDataRoot ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NexaUninstaller",
            "Backups");
    }

    public IReadOnlyList<BackupRecord> GetBackups()
    {
        if (!File.Exists(ManifestPath))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<BackupRecord>>(File.ReadAllText(ManifestPath)) ?? [];
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"The backup manifest is invalid: {ManifestPath}", exception);
        }
    }

    public BackupRecord BackupAndDeleteRegistryKey(CleanupCandidate candidate, string applicationName)
    {
        if (candidate.RegistryHive is not { } hive
            || candidate.RegistryView is not { } view
            || string.IsNullOrWhiteSpace(candidate.RegistrySubKey))
        {
            throw new InvalidOperationException("The selected registry result is missing its registry identity.");
        }

        Directory.CreateDirectory(_backupDirectory);
        var id = Guid.NewGuid().ToString("N");
        var backupFile = Path.Combine(_backupDirectory, $"{id}.reg");
        ExportRegistryKey(hive, view, candidate.RegistrySubKey, backupFile);

        var record = new BackupRecord
        {
            Id = id,
            ApplicationName = applicationName,
            RegistryPath = $"{HiveAlias(hive)}\\{candidate.RegistrySubKey}",
            BackupFile = backupFile,
            Sha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(backupFile))),
            Hive = hive,
            View = view,
            CreatedAtUtc = DateTime.UtcNow
        };

        var backups = GetBackups().Prepend(record).ToList();
        SaveManifest(backups);

        using (var baseKey = RegistryKey.OpenBaseKey(hive, view))
        {
            baseKey.DeleteSubKeyTree(candidate.RegistrySubKey);
        }

        record.Status = "Deleted; backup verified";
        SaveManifest(backups);
        return record;
    }

    public void Restore(BackupRecord record)
    {
        var expectedRoot = Path.GetFullPath(_backupDirectory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var backupFile = Path.GetFullPath(record.BackupFile);
        if (!backupFile.StartsWith(expectedRoot, StringComparison.OrdinalIgnoreCase) || !File.Exists(backupFile))
        {
            throw new InvalidDataException("The backup file is missing or is outside the Nexa backup folder.");
        }

        byte[] expectedHash;
        try
        {
            expectedHash = Convert.FromHexString(record.Sha256);
        }
        catch (FormatException exception)
        {
            throw new InvalidDataException("The backup record contains an invalid integrity value.", exception);
        }

        var actualHash = SHA256.HashData(File.ReadAllBytes(backupFile));
        if (!CryptographicOperations.FixedTimeEquals(actualHash, expectedHash))
        {
            throw new InvalidDataException("The backup file failed its integrity check and was not restored.");
        }

        RunRegCommand(["import", backupFile, RegistryViewArgument(record.View)]);
        record.Status = "Restored";
        SaveManifest(GetBackups().Select(existing => existing.Id == record.Id ? record : existing).ToList());
    }

    private static void ExportRegistryKey(RegistryHive hive, RegistryView view, string subKey, string destination)
    {
        RunRegCommand(["export", $"{HiveAlias(hive)}\\{subKey}", destination, "/y", RegistryViewArgument(view)]);
        var content = File.ReadAllText(destination);
        if (content.Length < 32 || !content.Contains("Registry Editor", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("The registry export did not produce a valid backup.");
        }
    }

    private static void RunRegCommand(IEnumerable<string> arguments)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "reg.exe"),
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Windows could not start the registry backup utility.");
        var standardError = process.StandardError.ReadToEnd();
        var standardOutput = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            var details = string.IsNullOrWhiteSpace(standardError) ? standardOutput : standardError;
            throw new IOException($"The registry utility failed with exit code {process.ExitCode}. {details.Trim()}");
        }
    }

    private void SaveManifest(IReadOnlyCollection<BackupRecord> backups)
    {
        Directory.CreateDirectory(_backupDirectory);
        var temporaryFile = ManifestPath + ".tmp";
        File.WriteAllText(temporaryFile, JsonSerializer.Serialize(backups, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temporaryFile, ManifestPath, overwrite: true);
    }

    private static string RegistryViewArgument(RegistryView view) => view switch
    {
        RegistryView.Registry32 => "/reg:32",
        RegistryView.Registry64 => "/reg:64",
        _ => throw new InvalidOperationException("The registry view cannot be determined.")
    };

    private static string HiveAlias(RegistryHive hive) => hive switch
    {
        RegistryHive.CurrentUser => "HKCU",
        RegistryHive.LocalMachine => "HKLM",
        _ => throw new InvalidOperationException("The registry hive is not supported for cleanup.")
    };
}
