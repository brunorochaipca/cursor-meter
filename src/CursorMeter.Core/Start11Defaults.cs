namespace CursorMeter;

/// <summary>
/// What an island of Start11 3 looks like when its settings do not say. A pristine install writes none
/// of the appearance values to the registry, so a missing value means the default of Start11, not "off".
/// Only Start11 3 draws islands, so these defaults only matter for the island look.
/// </summary>
public static class Start11Defaults
{
    /// <summary>Transparency 80% of the taskbar, as the alpha Start11 stores in <c>TaskbarAlphaValue</c>.</summary>
    public const byte Alpha = 204;

    /// <summary>Outline thickness in device-independent pixels, "1.25 px (Padrão)".</summary>
    public const double Width = 1.25;

    /// <summary>The thickest outline Start11 offers is 5 px.</summary>
    public const int MaxWidthHundredths = 500;

    public const int MinWidthHundredths = 50;

    /// <summary>The glow of the glass outline goes from 25% to 200%, 100% by default.</summary>
    public const int MinGlassStrength = 25;

    public const int MaxGlassStrength = 200;

    public const int DefaultGlassStrength = 100;

    /// <summary>The colour of the taskbar when Start11 follows the Windows theme.</summary>
    /// <summary>
    /// Opacity of the island fill. With the wallpaper blur on, which is the default, Start11 3 draws the
    /// island fully solid and ignores the transparency slider. Only with the blur off (<c>TaskbarDisallowBlur</c>)
    /// does the slider (<c>TaskbarAlphaValue</c>) make the island translucent.
    /// </summary>
    public static byte FillAlpha(bool blurOff, byte? alpha) => blurOff ? alpha ?? Alpha : (byte)255;

    public static (byte R, byte G, byte B) AutomaticBackground(bool lightTheme) =>
        lightTheme ? ((byte)0xF8, (byte)0xF8, (byte)0xF8) : ((byte)0x20, (byte)0x20, (byte)0x20);

    /// <summary>
    /// The outline when no colour is chosen: a faint line that is lighter than the island on a dark theme
    /// and darker on a light one.
    /// </summary>
    public static (byte R, byte G, byte B, byte A) AutomaticOutline(bool lightTheme) =>
        lightTheme ? ((byte)0, (byte)0, (byte)0, (byte)0x30) : ((byte)0xFF, (byte)0xFF, (byte)0xFF, (byte)0x30);

    /// <summary>A missing outline switch is on in Start11 3; only an explicit 0 turns it off.</summary>
    public static bool OutlineOn(bool? border) => border != false;

    /// <summary>The thickness stored as hundredths of a pixel (<c>EdgeLineWidth</c>), kept within what Start11 offers.</summary>
    public static double WidthOf(int hundredths) =>
        Math.Clamp(hundredths, MinWidthHundredths, MaxWidthHundredths) / 100d;

    public static int GlassStrengthOf(int percent) => Math.Clamp(percent, MinGlassStrength, MaxGlassStrength);

    /// <summary>
    /// Opacity of a chosen outline colour at a glass intensity: full at the default 100% and above, fading
    /// towards the lowest intensity.
    /// </summary>
    public static byte GlassAlpha(int strengthPercent) =>
        (byte)Math.Round(Math.Min(1d, GlassStrengthOf(strengthPercent) / (double)DefaultGlassStrength) * 255);
}
