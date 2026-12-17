using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace CursorMeter.App.Windows;

/// <summary>
/// The box behind the bars, in device-independent pixels: the fill, the outline, the corners and
/// how far the box sits in from the window edge. <see cref="Resolve"/> settles it from the
/// settings, the island look and whether the bars float.
/// </summary>
/// <param name="Transparent">The window itself must be transparent, because the box does not cover it or is not opaque.</param>
/// <param name="Glass">The outline is the glass one of Start11 3, light on the top and left and shadowed on the bottom and right.</param>
/// <param name="GlassStrength">Intensity of the glass glow, in percent.</param>
internal sealed record BarFrame(
    Color Fill,
    Color? Outline,
    double OutlineWidth,
    double Radius,
    double Margin,
    double Inset,
    bool Transparent,
    bool Glass = false,
    int GlassStrength = Start11Defaults.DefaultGlassStrength,
    bool FromStart11 = false,
    IslandShape? Shape = null,
    bool ChosenGlass = false,
    IBrush? OutlineBrush = null,
    bool PlainOnLight = false)
{
    public IBrush FillBrush => new ImmutableSolidColorBrush(Fill);

    /// <summary>The box is light and mostly opaque, so the bars need dark text and colours to stay readable.</summary>
    public bool OnLight => PlainOnLight || (Fill.A >= 128 && ((0.2126 * Fill.R) + (0.7152 * Fill.G) + (0.0722 * Fill.B)) / 255 > 0.6);

    public IPen? OutlinePen => OutlineBrush is not null ? new Pen(OutlineBrush, OutlineWidth)
        : Outline is not { } color ? null
        : new Pen(!Glass ? new ImmutableSolidColorBrush(color)
            : ChosenGlass ? ChosenGlassBrush(color, GlassStrength)
            : GlassBrush(color, GlassStrength), OutlineWidth);

    /// <summary>
    /// The glass outline in a colour chosen by a scheme or the user: that colour lightened towards white on
    /// the top edge, fading to the pure colour on the bottom edge, as measured on Start11 3.
    /// </summary>
    internal static IBrush ChosenGlassBrush(Color color, int strength)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        };
        foreach (double offset in new[] { 0, 0.125, 0.25, 0.5, 0.75, 1 })
        {
            var (r, g, b) = Start11Defaults.GlassOutline(color.R, color.G, color.B, strength, offset);
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(r, g, b), offset));
        }

        return brush;
    }

    /// <summary>
    /// A light edge on the top and left fading into a shadow on the bottom and right, tinted by
    /// <paramref name="color"/>. The strength scales how strong both ends are.
    /// </summary>
    internal static IBrush GlassBrush(Color color, int strength)
    {
        double gain = Math.Clamp(strength, Start11Defaults.MinGlassStrength, Start11Defaults.MaxGlassStrength) / 100d;
        Color Tint(Color toward, double amount, double alpha) => Color.FromArgb(
            (byte)Math.Clamp(Math.Round(alpha * gain * 255), 0, 255),
            Mix(color.R, toward.R, amount), Mix(color.G, toward.G, amount), Mix(color.B, toward.B, amount));

        // Start11 lights the top of the island and shades the bottom. At its default 100% the edge is
        // discreet; 200% turns it into a bright white rim over a dark shadow.
        return new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Tint(Colors.White, 0.7, 0.6), 0),
                new GradientStop(Tint(Colors.Gray, 0, 0.3), 0.5),
                new GradientStop(Tint(Colors.Black, 0.35, 0.5), 1),
            },
        };
    }

    private static byte Mix(byte from, byte to, double amount) => (byte)Math.Round(from + ((to - from) * amount));

    /// <summary>
    /// An island of the Start11 taskbar always keeps the colours Start11 gives its islands. Anywhere
    /// else, floating or in the plain box, the theme of the settings decides.
    /// </summary>
    /// <param name="island">The island look found on the taskbar, or null when there is no island to copy.</param>
    /// <param name="floating">The bars float above the taskbar because the island has no room.</param>
    /// <param name="scaling">Window pixels per device-independent pixel.</param>
    /// <param name="plainOnLight">The plain bar of Start11 is light, so the bars it carries need dark text. Only read when following Start11 without an island.</param>
    public static BarFrame Resolve(AppSettings settings, IslandLook? island, bool floating, double scaling, bool plainOnLight = false)
    {
        double pixel = 1 / scaling;
        if (island is not null && !floating)
        {
            return new BarFrame(
                island.Fill, island.Outline, island.OutlineWidth, island.Radius * pixel, island.Margin * pixel,
                island.OutlineBrush is null ? pixel / 2 : island.OutlineWidth / 2, true,
                island.Glass, island.GlassStrength, FromStart11: !island.Windhawk, Shape: island.Shape,
                ChosenGlass: island.ChosenGlass, OutlineBrush: island.OutlineBrush);
        }

        // Following Start11 means nothing on another taskbar, where the panel does not offer it either.
        var chosen = settings.Theme == BarTheme.Start11 && settings.Taskbar is TaskbarKind.Windows or TaskbarKind.Windhawk
            ? BarTheme.Auto
            : settings.Theme;
        var theme = chosen == BarTheme.Auto
            ? (island is null ? BarTheme.Dark : BarTheme.Start11)
            : chosen;
        // Floating bars sit in a window larger than the island, so the outline has room outside it.
        double margin = (island?.Margin ?? 0) * pixel;
        double inset = island is null ? 0.5 : pixel / 2;

        Color fill;
        Color? outline;
        double width = 1;
        bool glass = false;
        if (theme == BarTheme.Start11 && island is null)
        {
            // In the plain box the bars sit on the one bar Start11 draws (solid or rounded), which already
            // has its colour and outline. A square box with that outline inside a rounded bar looks wrong,
            // so the bars are drawn straight onto it, with no box of their own.
            fill = Colors.Transparent;
            outline = null;
        }
        else if (theme == BarTheme.Start11)
        {
            fill = island!.Fill;
            outline = island.Outline;
            width = island.OutlineWidth;
            glass = island.Glass;
        }
        else
        {
            var background = Palette.Background.Color;
            byte alpha = theme == BarTheme.Transparent ? (byte)0 : (byte)Math.Round(255d * settings.BackgroundOpacity / 100);
            fill = Color.FromArgb(alpha, background.R, background.G, background.B);
            outline = settings.Outline ? BarStyle.ColorOf(settings.OutlineColor) ?? Palette.Border.Color : null;
        }

        double radius = settings.Radius >= 0 ? settings.Radius : (island?.Radius ?? 0) * pixel;
        bool transparent = fill.A < 255 || radius > 0 || margin > 0;
        return new BarFrame(fill, outline, width, radius, margin, inset, transparent, glass, island?.GlassStrength ?? Start11Defaults.DefaultGlassStrength,
            // Also on the plain bar of Start11: the text is white or near black, as on its islands, and keeps
            // its colour when a pool runs hot, because a red text on a red bar could not be read.
            theme == BarTheme.Start11 && island is not { Windhawk: true },
            theme == BarTheme.Start11 && settings.Radius < 0 ? island?.Shape : null,
            theme == BarTheme.Start11 && island is { ChosenGlass: true },
            PlainOnLight: theme is BarTheme.Start11 or BarTheme.Transparent && island is null && !floating && plainOnLight);
    }
}
