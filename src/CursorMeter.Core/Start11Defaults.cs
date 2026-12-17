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
    public static (byte R, byte G, byte B) AutomaticBackground(bool lightTheme) =>
        lightTheme ? ((byte)0xF3, (byte)0xF3, (byte)0xF3) : ((byte)0x1C, (byte)0x1C, (byte)0x1C);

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
}
