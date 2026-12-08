using Microsoft.Win32;
using NexaUninstaller.Models;

namespace NexaUninstaller.Services;

public sealed class LeftoverPreviewService
{
    private static readonly string[] SearchRoots =
    [
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
    ];
    private static readonly string[] RegisteredInstallRoots = SearchRoots
        .Concat([
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
        ])
        .Where(Directory.Exists)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToArray();

    public IReadOnlyList<CleanupCandidate> FindCandidates(InstalledApplication application)
    {
        var matches = new Dictionary<string, CleanupCandidate>(StringComparer.OrdinalIgnoreCase);
        var expectedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Normalize(application.Name),
            Normalize(Path.GetFileName(application.InstallLocation.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)))
        };
        expectedNames.Remove("");

        foreach (var root in SearchRoots.Where(Directory.Exists))
        {
            try
            {
                foreach (var directory in Directory.EnumerateDirectories(root, "*", SearchOption.TopDirectoryOnly))
                {
                    if (!expectedNames.Contains(Normalize(Path.GetFileName(directory))) || !IsSafeCandidate(directory, root))
                    {
                        continue;
                    }

                    matches.TryAdd(directory, new CleanupCandidate
                    {
                        Type = "Folder",
                        Location = directory,
                        Evidence = "Exact application-name folder in an application-data location.",
                        FileSystemPath = directory
                    });
                }
            }
            catch (UnauthorizedAccessException)
            {
                // Inaccessible locations are not included in the candidate list.
            }
            catch (IOException)
            {
                // A directory can disappear while the preview is running.
            }
        }

        ReadSoftwareKeys(RegistryHive.CurrentUser, RegistryView.Registry64, "HKCU", application.Name, matches);
        ReadSoftwareKeys(RegistryHive.CurrentUser, RegistryView.Registry32, "HKCU", application.Name, matches);
        ReadSoftwareKeys(RegistryHive.LocalMachine, RegistryView.Registry64, "HKLM", application.Name, matches);
        ReadSoftwareKeys(RegistryHive.LocalMachine, RegistryView.Registry32, "HKLM", application.Name, matches);

        return matches.Values.OrderBy(candidate => candidate.Type, StringComparer.Ordinal)
            .ThenBy(candidate => candidate.Location, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public IReadOnlyList<CleanupCandidate> FindForcedRemovalCandidates(InstalledApplication application)
    {
        var candidates = FindCandidates(application).ToList();
        if (IsSafeRegisteredInstallLocation(application.InstallLocation, application))
        {
            var registeredFolder = candidates.FirstOrDefault(candidate =>
                candidate.Type == "Folder"
                && candidate.FileSystemPath is not null
                && string.Equals(
                    Path.TrimEndingDirectorySeparator(candidate.FileSystemPath),
                    Path.TrimEndingDirectorySeparator(application.InstallLocation),
                    StringComparison.OrdinalIgnoreCase));
            if (registeredFolder is null)
            {
                candidates.Add(new CleanupCandidate
                {
                    Type = "Folder",
                    Location = application.InstallLocation,
                    Evidence = "Registered installation folder; it may contain shared application data.",
                    FileSystemPath = application.InstallLocation,
                    IsRegisteredInstallLocation = true
                });
            }
            else
            {
                registeredFolder.IsRegisteredInstallLocation = true;
            }
        }

        if (HasRegisteredUninstallKey(application))
        {
            candidates.Add(new CleanupCandidate
            {
                Type = "Registry key",
                Location = application.RegistryKeyPath,
                Evidence = "Registered uninstall record; removing it hides the inventory entry but does not uninstall program files.",
                RegistryHive = application.RegisteredHive,
                RegistryView = application.RegisteredView,
                RegistrySubKey = application.RegisteredUninstallSubKey,
                IsUninstallRegistration = true
            });
        }

        return candidates.OrderBy(candidate => candidate.Type, StringComparer.Ordinal)
            .ThenBy(candidate => candidate.Location, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public bool IsSafeFolderCandidate(CleanupCandidate candidate, InstalledApplication application)
    {
        if (candidate.FileSystemPath is null || !string.Equals(candidate.Type, "Folder", StringComparison.Ordinal))
        {
            return false;
        }

        if (candidate.IsRegisteredInstallLocation)
        {
            return IsSafeRegisteredInstallLocation(candidate.FileSystemPath, application);
        }

        var path = Path.GetFullPath(candidate.FileSystemPath);
        if (!SearchRoots.Any(root =>
                Directory.Exists(root)
                && string.Equals(Path.GetDirectoryName(path), Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase)
                && IsSafeCandidate(path, root)))
        {
            return false;
        }

        var leaf = Normalize(Path.GetFileName(path));
        var installLeaf = Normalize(Path.GetFileName(application.InstallLocation.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)));
        return leaf == Normalize(application.Name) || (installLeaf.Length > 0 && leaf == installLeaf);
    }

    public bool IsSafeRegisteredInstallLocation(string location, InstalledApplication application)
    {
        if (string.IsNullOrWhiteSpace(location) || string.IsNullOrWhiteSpace(application.InstallLocation))
        {
            return false;
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(location).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (!string.Equals(fullPath, Path.GetFullPath(application.InstallLocation).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                    StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }

        if (!Directory.Exists(location)
            || !Normalize(Path.GetFileName(fullPath)).Equals(Normalize(application.Name), StringComparison.Ordinal))
        {
            return false;
        }

        return RegisteredInstallRoots.Any(root =>
            string.Equals(
                Path.GetDirectoryName(fullPath)?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                StringComparison.OrdinalIgnoreCase)
            && IsSafeCandidate(fullPath, root));
    }

    public bool IsSafeUninstallRegistration(CleanupCandidate candidate, InstalledApplication application)
    {
        const string uninstallPrefix = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\";
        var subKey = candidate.RegistrySubKey;
        if (!candidate.IsUninstallRegistration
            || candidate.RegistryHive is not { } hive
            || (hive != RegistryHive.CurrentUser && hive != RegistryHive.LocalMachine)
            || candidate.RegistryView is not { } view
            || (view != RegistryView.Registry32 && view != RegistryView.Registry64)
            || candidate.RegistryHive != application.RegisteredHive
            || candidate.RegistryView != application.RegisteredView
            || !string.Equals(subKey, application.RegisteredUninstallSubKey, StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(subKey)
            || !subKey.StartsWith(uninstallPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var leaf = subKey[uninstallPrefix.Length..];
        return leaf.Length > 0 && !leaf.Contains('\\');
    }

    public bool IsSafeRegistryCandidate(CleanupCandidate candidate, InstalledApplication application)
    {
        if (candidate.RegistryHive is not { } hive
            || candidate.RegistryView is not { } view
            || (hive != RegistryHive.CurrentUser && hive != RegistryHive.LocalMachine)
            || (view != RegistryView.Registry32 && view != RegistryView.Registry64))
        {
            return false;
        }

        if (candidate.IsUninstallRegistration)
        {
            return IsSafeUninstallRegistration(candidate, application);
        }

        const string softwarePrefix = @"SOFTWARE\";
        if (candidate.RegistrySubKey is not { } subKey
            || !subKey.StartsWith(softwarePrefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var leaf = subKey[softwarePrefix.Length..];
        return leaf.Length > 0
            && !leaf.Contains('\\')
            && Normalize(leaf).Equals(Normalize(application.Name), StringComparison.Ordinal);
    }

    private static void ReadSoftwareKeys(
        RegistryHive hive,
        RegistryView view,
        string hiveName,
        string applicationName,
        IDictionary<string, CleanupCandidate> matches)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, view);
            using var softwareKey = baseKey.OpenSubKey(@"SOFTWARE");
            if (softwareKey is null)
            {
                return;
            }

            var expectedName = Normalize(applicationName);
            foreach (var name in softwareKey.GetSubKeyNames())
            {
                if (!expectedName.Equals(Normalize(name), StringComparison.Ordinal))
                {
                    continue;
                }

                var location = $@"{hiveName}\SOFTWARE\{name} ({(view == RegistryView.Registry32 ? "32-bit view" : "64-bit view")})";
                matches.TryAdd($"{hiveName}|{view}|{name}", new CleanupCandidate
                {
                    Type = "Registry key",
                    Location = location,
                    Evidence = "Exact application-name key directly under Software; ownership is not guaranteed.",
                    RegistryHive = hive,
                    RegistryView = view,
                    RegistrySubKey = $@"SOFTWARE\{name}"
                });
            }
        }
        catch (UnauthorizedAccessException)
        {
            // Inaccessible registry views are not included in the candidate list.
        }
        catch (IOException)
        {
            // Registry entries can change while the preview is running.
        }
    }

    private static bool HasRegisteredUninstallKey(InstalledApplication application)
    {
        if (application.RegisteredHive is not { } hive
            || application.RegisteredView is not { } view
            || string.IsNullOrWhiteSpace(application.RegisteredUninstallSubKey))
        {
            return false;
        }

        using var baseKey = RegistryKey.OpenBaseKey(hive, view);
        using var uninstallKey = baseKey.OpenSubKey(application.RegisteredUninstallSubKey);
        return uninstallKey is not null;
    }

    private static bool IsSafeCandidate(string candidate, string root)
    {
        var fullCandidate = Path.GetFullPath(candidate).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (!fullCandidate.StartsWith(fullRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            return (File.GetAttributes(fullCandidate) & FileAttributes.ReparsePoint) == 0;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static string Normalize(string value)
        => new(value.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
}
