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
    public IBrush? OutlineBrush { get; init; }

    /// <summary>The outline is the glass one of Start11 3: light on the top and left, shadow on the bottom and right.</summary>
    public bool Glass { get; init; }

    /// <summary>Intensity of the glass glow, in percent.</summary>
    public int GlassStrength { get; init; } = Start11Defaults.DefaultGlassStrength;

    /// <summary>The glass outline is drawn in a chosen colour (of a scheme or of the user), lightened on the top edge.</summary>
    public bool ChosenGlass { get; init; }

    /// <summary>
    /// The outline copied from the other islands when they are not plain rounded rectangles: chamfered, leaf or
    /// ticket shapes and the trapezoid or parallelogram slants. Null for the rounded shape, drawn from <see cref="Radius"/>.
    /// </summary>
    public IslandShape? Shape { get; init; }

    /// <summary>The same look with room for the outline at <paramref name="dpi"/>.</summary>
    public IslandLook At(int dpi)
    {
        if (Outline is null)
            return this with { Margin = 0 };
        double half = OutlineWidth * dpi / 96 / 2;
        return this with { Margin = Math.Max(1, (int)Math.Ceiling(half - 0.5)) };
    }
}

/// <param name="Glass">The outline is the glass one, <c>RimLight</c> in the registry.</param>
/// <param name="GlassStrength"><c>RimLightStrength</c>, the intensity of the glass glow in percent.</param>
/// <param name="BlurOff"><c>TaskbarDisallowBlur</c>: without the wallpaper blur the island takes the transparency of Start11; with it the island is solid.</param>
/// <param name="LightTheme">The Windows taskbar theme is light, which the automatic colours of Start11 follow.</param>
internal sealed record Start11Style(
    bool? Islands, Color? Background, byte? Alpha, bool? Border, Color? Outline, double? Width,
    bool? Glass = null, int? GlassStrength = null, bool LightTheme = false, bool BlurOff = false,
    Color? Accent = null, Color? MaxBackground = null)
{
    /// <param name="radius">Radius of the rounded corners in screen pixels.</param>
    /// <param name="maximised">A window is maximised, so the island takes the colour Start11 chose for that state, when it chose one.</param>
    public IslandLook Look(double radius, bool maximised = false)
    {
        var rgb = maximised && MaxBackground is { } max ? max : Background ?? AutomaticBackground;
        Color? outline = null;
        int strength = GlassStrength ?? Start11Defaults.DefaultGlassStrength;
        bool glass = Glass == true;
        bool chosenGlass = false;
        if (Start11Defaults.OutlineOn(Border))
        {
            var (r, g, b, a) = Start11Defaults.AutomaticOutline(LightTheme);
            if (Outline is { } chosen)
            {
                // A colour chosen, by the user or by a colour scheme, is drawn all around the island. With the
                // glass on, Start11 lightens it towards white on the top edge and fades to the pure colour at
                // the bottom (BarFrame.ChosenGlassBrush); without it, it is drawn as it is.
                outline = chosen;
                chosenGlass = glass;
            }
            else
            {
                // The shaded glass outline is drawn from a light and a dark tint of its colour, so without a
                // chosen colour it starts from a neutral grey.
                outline = glass ? Color.FromRgb(0x80, 0x80, 0x80) : Color.FromArgb(a, r, g, b);
            }
        }

        return new IslandLook(Color.FromArgb(Start11Defaults.FillAlpha(BlurOff, Alpha), rgb.R, rgb.G, rgb.B),
            outline, Width ?? Start11Defaults.Width, radius)
        {
            Glass = glass,
            GlassStrength = strength,
            ChosenGlass = chosenGlass,
        };
    }

    /// <summary>
    /// The taskbar is light, chosen colour or the one of the Windows theme, so the text on it must be dark.
    /// Start11 does the same for the text of its islands.
    /// </summary>
    public bool TaskbarOnLight
    {
        get
        {
            var color = Background ?? AutomaticBackground;
            return ((0.2126 * color.R) + (0.7152 * color.G) + (0.0722 * color.B)) / 255 > 0.6;
        }
    }

    /// <summary>The colour Start11 gives the island when none is chosen: the one of the Windows theme.</summary>
    public Color AutomaticBackground
    {
        get
        {
            // The "Realce" scheme of Start11 is the Windows option to show the accent colour on Start and the
            // taskbar: the automatic colour is then the accent, not the neutral grey of the dark theme.
            if (Accent is { } accent)
                return accent;
            var (r, g, b) = Start11Defaults.AutomaticBackground(LightTheme);
            return Color.FromRgb(r, g, b);
        }
    }
}

/// <summary>Keep missing values distinct from values explicitly set in Start11.</summary>
internal static class Start11Theme
{
    private const string SettingsKey = @"Software\Stardock\Start8\Start8.ini\Start8";

    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    /// <summary>Nothing read from Start11. The Windows theme is read each time, because the user can change it.</summary>
    public static Start11Style Default => new(null, null, null, null, null, null, LightTheme: SystemUsesLightTheme());

    /// <summary>Whether the taskbar of Windows is light. A dark taskbar is assumed when the setting cannot be read.</summary>
    private static bool SystemUsesLightTheme()
    {
        if (!OperatingSystem.IsWindows())
            return false;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
            return key?.GetValue("SystemUsesLightTheme") is int value && value != 0;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    /// <summary>
    /// The accent colour Windows paints the taskbar with, when "Show accent colour on Start and taskbar" is on.
    /// It only applies to the dark theme.
    /// </summary>
    private static Color? SystemAccent()
    {
        if (!OperatingSystem.IsWindows())
            return null;
        try
        {
            using var personalize = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
            if (personalize?.GetValue("ColorPrevalence") is not int prevalence || prevalence == 0
                || personalize.GetValue("SystemUsesLightTheme") is int light && light != 0)
                return null;
            using var accent = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent");
            // The dark taskbar uses the darker shade of the palette (the sixth of eight RGBA entries), not
            // the accent itself.
            if (accent?.GetValue("AccentPalette") is byte[] { Length: >= 24 } palette)
                return Color.FromRgb(palette[20], palette[21], palette[22]);
            // Without the palette: StartColorMenu, held as ABGR.
            if (accent?.GetValue("StartColorMenu") is not int value)
                return null;
            return Color.FromRgb((byte)value, (byte)(value >> 8), (byte)(value >> 16));
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return null;
        }
    }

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

            // TaskbarIslands stays at 1 in Start11's settings after the user goes back to the taskbar of Windows
            // ("Barra de tarefas do Windows + ajustes"), where there are no islands. EnableS11Taskbar says
            // whether Start11's own taskbar is the one in use.
            bool? islands = Flag("EnableS11Taskbar") == false ? (Flag("TaskbarIslands") is null ? null : false) : Flag("TaskbarIslands");

            return new Start11Style(
                islands,
                Flag("CustomColourTaskbar") == true ? ColorOf("CustomColourTaskbarV") : null,
                byte.TryParse(key.GetValue("TaskbarAlphaValue")?.ToString(), out var alpha) ? alpha : null,
                Flag("TaskbarBorder"), ColorOf("TaskbarBorderColour"),
                Number("EdgeLineWidth") is { } width ? Start11Defaults.WidthOf(width) : null,
                Flag("RimLight"),
                Number("RimLightStrength") is { } strength ? Start11Defaults.GlassStrengthOf(strength) : null,
                SystemUsesLightTheme(),
                Flag("TaskbarDisallowBlur") == true,
                SystemAccent(),
                Flag("S11_MaxColourOn") == true ? ColorOf("S11_MaxColour") : null);
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return null;
        }
    }
}
