using Avalonia.Media;
using Microsoft.Win32;

namespace CursorMeter.App.Windows;

/// <summary>How the bars look as an island of their own.</summary>
/// <param name="OutlineWidth">Thickness of the outline in device-independent pixels.</param>
/// <param name="Radius">Radius of the rounded corners in screen pixels.</param>
internal sealed record IslandLook(Color Fill, Color? Outline, double OutlineWidth, double Radius)
{
    /// <summary>Pixels of window around the island for the outer half of the outline.</summary>
    public int Margin { get; init; }

    /// <summary>The island of a Windhawk taskbar. Its text, size and padding come from the Taskbar Island settings.</summary>
    public bool Windhawk { get; init; }

    /// <summary>The same look with room for the outline at <paramref name="dpi"/>.</summary>
    public IslandLook At(int dpi)
    {
        if (Outline is null)
            return this with { Margin = 0 };
        double half = OutlineWidth * dpi / 96 / 2;
        return this with { Margin = Math.Max(1, (int)Math.Ceiling(half - 0.5)) };
    }
}

internal sealed record Start11Style(bool? Islands, Color? Background, byte? Alpha, bool? Border, Color? Outline, double? Width)
{
    public IslandLook Look(double radius)
    {
        var rgb = Background ?? Palette.Background.Color;
        return new IslandLook(Color.FromArgb(Alpha ?? 255, rgb.R, rgb.G, rgb.B),
            Border == true ? Outline : null, Width ?? 1, radius);
    }
}

/// <summary>Keep missing values distinct from values explicitly set in Start11.</summary>
internal static class Start11Theme
{
    private const string SettingsKey = @"Software\Stardock\Start8\Start8.ini\Start8";

    public static readonly Start11Style Default = new(null, null, null, null, null, null);

    public static Start11Style? Read()
    {
        if (!OperatingSystem.IsWindows())
            return null;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(SettingsKey);
            if (key is null)
                return null;
            int? Number(string name) => int.TryParse(key.GetValue(name)?.ToString(), out var value) ? value : null;
            bool? Flag(string name) => Number(name) switch { 1 => true, 0 => false, _ => null };
            // Start11 stores colours as COLORREF (0x00BBGGRR), with a separate taskbar alpha.
            Color? ColorOf(string name) => Number(name) is { } value
                ? Color.FromRgb((byte)value, (byte)(value >> 8), (byte)(value >> 16)) : null;

            return new Start11Style(
                Flag("TaskbarIslands"),
                Flag("CustomColourTaskbar") == true ? ColorOf("CustomColourTaskbarV") : null,
                byte.TryParse(key.GetValue("TaskbarAlphaValue")?.ToString(), out var alpha) ? alpha : null,
                Flag("TaskbarBorder"), ColorOf("TaskbarBorderColour"),
                Number("EdgeLineWidth") is { } width ? Math.Clamp(width, 50, 400) / 100d : null);
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return null;
        }
    }
}
