using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace CursorMeter.App;

internal static class Palette
{
    public static readonly IImmutableSolidColorBrush Background = Brush(28, 28, 28);
    public static readonly IImmutableSolidColorBrush Border = Brush(58, 58, 58);
    public static readonly IImmutableSolidColorBrush Text = Brush(236, 234, 226);
    public static readonly IImmutableSolidColorBrush Muted = Brush(196, 192, 180);
    public static readonly IImmutableSolidColorBrush Track = Brush(48, 48, 48);
    public static readonly IImmutableSolidColorBrush CursorPool = Brush(125, 206, 160);
    public static readonly IImmutableSolidColorBrush OtherPool = Brush(224, 177, 90);
    public static readonly IImmutableSolidColorBrush Warn = Brush(224, 177, 90);
    public static readonly IImmutableSolidColorBrush Hot = Brush(224, 106, 92);

    /// <summary>The white of the text on the dark islands of Start11 and of the Windows taskbar.</summary>
    public static readonly IImmutableSolidColorBrush SystemText = Brush(255, 255, 255);

    // The same roles on a light island, which Start11 gives the bars when Windows uses the light theme.
    public static readonly IImmutableSolidColorBrush LightText = Brush(27, 27, 27);
    public static readonly IImmutableSolidColorBrush LightMuted = Brush(96, 96, 96);
    public static readonly IImmutableSolidColorBrush LightTrack = new ImmutableSolidColorBrush(Color.FromArgb(48, 0, 0, 0));
    public static readonly IImmutableSolidColorBrush LightCursorPool = Brush(24, 128, 78);
    public static readonly IImmutableSolidColorBrush LightOtherPool = Brush(168, 104, 0);
    public static readonly IImmutableSolidColorBrush LightWarn = Brush(168, 104, 0);
    public static readonly IImmutableSolidColorBrush LightHot = Brush(196, 43, 28);

    private static ImmutableSolidColorBrush Brush(byte r, byte g, byte b) => new(Color.FromRgb(r, g, b));
}
