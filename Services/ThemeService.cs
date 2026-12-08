using System.Windows;
using System.Windows.Media;

namespace NexaUninstaller.Services;

public static class ThemeService
{
    public static void Apply(string theme, string accentHex)
    {
        var resources = Application.Current?.Resources
            ?? throw new InvalidOperationException("Application resources are not available.");
        var isDark = theme.Equals("Dark", StringComparison.OrdinalIgnoreCase);
        if (!isDark && !theme.Equals("Light", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Unsupported theme: {theme}.");
        }

        var accent = (Color)ColorConverter.ConvertFromString(accentHex);
        var palette = isDark
            ? new Palette(Parse("#141925"), Parse("#1D2533"), Parse("#E7ECF5"), Parse("#A8B3C6"),
                Parse("#354055"), Parse("#252E3D"), Parse("#342B1C"), Parse("#6A5432"),
                Parse("#E8D8B8"), Parse("#F1C987"))
            : new Palette(Parse("#F4F7FB"), Parse("#FFFFFF"), Parse("#172033"), Parse("#718096"),
                Parse("#E6EAF1"), Parse("#F8F9FC"), Parse("#FFF9EC"), Parse("#F0D8A5"),
                Parse("#765C32"), Parse("#8A5B24"));

        SetColor(resources, "CanvasColor", palette.Canvas);
        SetColor(resources, "SurfaceColor", palette.Surface);
        SetColor(resources, "InkColor", palette.Ink);
        SetColor(resources, "MutedColor", palette.Muted);
        SetColor(resources, "BorderColor", palette.Border);
        SetColor(resources, "AccentColor", accent);
        SetBrush(resources, "CanvasBrush", palette.Canvas);
        SetBrush(resources, "SurfaceBrush", palette.Surface);
        SetBrush(resources, "InkBrush", palette.Ink);
        SetBrush(resources, "MutedBrush", palette.Muted);
        SetBrush(resources, "BorderBrushSoft", palette.Border);
        SetBrush(resources, "AccentBrush", accent);
        SetBrush(resources, "SubtleSurfaceBrush", palette.SubtleSurface);
        SetBrush(resources, "AccentTintBrush", Color.FromArgb(isDark ? (byte)0x42 : (byte)0x24, accent.R, accent.G, accent.B));
        SetBrush(resources, "WarningPanelBrush", palette.WarningPanel);
        SetBrush(resources, "WarningBorderBrush", palette.WarningBorder);
        SetBrush(resources, "WarningTextBrush", palette.WarningText);
        SetBrush(resources, "WarningHeadingBrush", palette.WarningHeading);
    }

    private static void SetColor(ResourceDictionary resources, string key, Color color)
        => resources[key] = color;

    private static void SetBrush(ResourceDictionary resources, string key, Color color)
        => resources[key] = new SolidColorBrush(color);

    private static Color Parse(string color) => (Color)ColorConverter.ConvertFromString(color);

    private sealed record Palette(
        Color Canvas,
        Color Surface,
        Color Ink,
        Color Muted,
        Color Border,
        Color SubtleSurface,
        Color WarningPanel,
        Color WarningBorder,
        Color WarningText,
        Color WarningHeading);
}
