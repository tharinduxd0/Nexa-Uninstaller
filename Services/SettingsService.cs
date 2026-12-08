using System.Text.Json;

namespace NexaUninstaller.Services;

public sealed class SettingsService
{
    public const string DefaultTheme = "Light";
    public const string DefaultAccentColor = "#5267E8";

    private static readonly Dictionary<string, string> AccentColorOptions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Blue"] = "#5267E8",
        ["Teal"] = "#0F766E",
        ["Orange"] = "#C2410C",
        ["Violet"] = "#6D28D9",
        ["Rose"] = "#BE185D",
        ["Green"] = "#15803D"
    };

    private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };
    private readonly string _settingsPath;

    public SettingsService(string? localDataRoot = null)
    {
        _settingsPath = Path.Combine(
            localDataRoot ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NexaUninstaller",
            "settings.json");
    }

    public bool AutomaticCleanupEnabled { get; private set; }
    public string Theme { get; private set; } = DefaultTheme;
    public string AccentColor { get; private set; } = DefaultAccentColor;
    public static IReadOnlyDictionary<string, string> AccentColors => AccentColorOptions;

    public void Load()
    {
        ApplyInMemory(new SettingsSnapshot(false, DefaultTheme, DefaultAccentColor));
        if (!File.Exists(_settingsPath))
        {
            return;
        }

        ApplyInMemory(ReadSettingsFile(_settingsPath));
    }

    public void SaveAutomaticCleanupEnabled(bool enabled)
        => ApplySettings(new SettingsSnapshot(enabled, Theme, AccentColor));

    public void SaveAppearance(string theme, string accentColor)
        => ApplySettings(new SettingsSnapshot(AutomaticCleanupEnabled, theme, accentColor));

    public SettingsSnapshot ReadSettingsFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("A settings file path is required.", nameof(filePath));
        }

        SettingsDocument settings;
        try
        {
            settings = JsonSerializer.Deserialize<SettingsDocument>(File.ReadAllText(filePath))
                ?? throw new InvalidDataException($"The settings file is empty: {filePath}");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"The settings file is invalid: {filePath}", exception);
        }

        if (settings.SchemaVersion != 1)
        {
            throw new InvalidDataException($"Unsupported settings schema version: {settings.SchemaVersion}.");
        }

        return Normalize(new SettingsSnapshot(
            settings.AutomaticCleanupEnabled,
            settings.Theme,
            settings.AccentColor));
    }

    public void ApplySettings(SettingsSnapshot settings)
    {
        var normalized = Normalize(settings);
        WriteSettings(_settingsPath, normalized);
        ApplyInMemory(normalized);
    }

    public void ExportSettings(string filePath)
    {
        var normalized = Normalize(new SettingsSnapshot(AutomaticCleanupEnabled, Theme, AccentColor));
        WriteSettings(filePath, normalized);
    }

    private static SettingsSnapshot Normalize(SettingsSnapshot settings)
    {
        if (settings is null)
        {
            throw new InvalidDataException("The settings document is empty.");
        }

        var theme = string.Equals(settings.Theme, "Dark", StringComparison.OrdinalIgnoreCase)
            ? "Dark"
            : string.Equals(settings.Theme, "Light", StringComparison.OrdinalIgnoreCase)
                ? "Light"
                : throw new InvalidDataException($"Unsupported theme: {settings.Theme}.");
        var accentColor = AccentColorOptions.Values.FirstOrDefault(color =>
            string.Equals(color, settings.AccentColor, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidDataException($"Unsupported accent color: {settings.AccentColor}.");

        return new SettingsSnapshot(settings.AutomaticCleanupEnabled, theme, accentColor);
    }

    private static void WriteSettings(string filePath, SettingsSnapshot settings)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("A settings file path is required.", nameof(filePath));
        }

        var fullPath = Path.GetFullPath(filePath);
        var directory = Path.GetDirectoryName(fullPath)
            ?? throw new InvalidOperationException("The settings file has no parent directory.");
        Directory.CreateDirectory(directory);
        var temporaryPath = fullPath + ".tmp";
        var document = new SettingsDocument
        {
            SchemaVersion = 1,
            AutomaticCleanupEnabled = settings.AutomaticCleanupEnabled,
            Theme = settings.Theme,
            AccentColor = settings.AccentColor
        };
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(document, SerializerOptions));
        File.Move(temporaryPath, fullPath, overwrite: true);
    }

    private void ApplyInMemory(SettingsSnapshot settings)
    {
        AutomaticCleanupEnabled = settings.AutomaticCleanupEnabled;
        Theme = settings.Theme;
        AccentColor = settings.AccentColor;
    }

    private sealed class SettingsDocument
    {
        public int SchemaVersion { get; init; } = 1;
        public bool AutomaticCleanupEnabled { get; init; }
        public string Theme { get; init; } = DefaultTheme;
        public string AccentColor { get; init; } = DefaultAccentColor;
    }
}

public sealed record SettingsSnapshot(bool AutomaticCleanupEnabled, string Theme, string AccentColor);
