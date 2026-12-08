using System.Text.Json;

namespace NexaUninstaller.Services;

public sealed class SettingsService
{
    private readonly string _settingsPath;

    public SettingsService(string? localDataRoot = null)
    {
        _settingsPath = Path.Combine(
            localDataRoot ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NexaUninstaller",
            "settings.json");
    }

    public bool AutomaticCleanupEnabled { get; private set; }

    public void Load()
    {
        AutomaticCleanupEnabled = false;
        if (!File.Exists(_settingsPath))
        {
            return;
        }

        try
        {
            var settings = JsonSerializer.Deserialize<SettingsDocument>(File.ReadAllText(_settingsPath))
                ?? throw new InvalidDataException($"The settings file is empty: {_settingsPath}");
            AutomaticCleanupEnabled = settings.AutomaticCleanupEnabled;
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"The settings file is invalid: {_settingsPath}", exception);
        }
    }

    public void SaveAutomaticCleanupEnabled(bool enabled)
    {
        var directory = Path.GetDirectoryName(_settingsPath)
            ?? throw new InvalidOperationException("The settings file has no parent directory.");
        Directory.CreateDirectory(directory);
        var temporaryPath = _settingsPath + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(
            new SettingsDocument(enabled),
            new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temporaryPath, _settingsPath, overwrite: true);
        AutomaticCleanupEnabled = enabled;
    }

    private sealed record SettingsDocument(bool AutomaticCleanupEnabled);
}
