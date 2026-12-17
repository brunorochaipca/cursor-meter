using System.Globalization;
using System.Text.RegularExpressions;

namespace CursorMeter;

/// <summary>
/// What the Windhawk mods say about the taskbar, as far as the left island needs it. Every value
/// the mods do not give is <c>null</c> and the settings of the app (or a default) take its place.
/// </summary>
/// <param name="LeftReservePx">Physical pixels the taskbar keeps free at the left, for the island of the app.</param>
/// <param name="SafetyGapPx">Physical pixels that stay clear between that island and the central one.</param>
/// <param name="DockColor">The colour of the dock behind the buttons, <c>#RRGGBB</c>.</param>
/// <param name="DockOpacity">Its opacity in percent.</param>
/// <param name="DockRadius">The radius of its corners, in device-independent pixels.</param>
/// <param name="DockTopGap">Device-independent pixels between the top of the taskbar and the dock.</param>
/// <param name="DockBottomGap">Device-independent pixels between the bottom of the taskbar and the dock.</param>
public sealed record WindhawkTaskbar(
    int LeftReservePx,
    int SafetyGapPx,
    string? DockColor,
    int? DockOpacity,
    double? DockRadius,
    int? DockTopGap,
    int? DockBottomGap)
{
    /// <summary>The values of the Adaptive Taskbar Island mod when nothing was saved for them.</summary>
    public const int DefaultLeftReservePx = 320;

    public const int DefaultSafetyGapPx = 24;
    public bool DefaultReserveUsed { get; init; }
    public bool DefaultGapUsed { get; init; }
    public WindhawkOutline? Outline { get; init; }

    /// <summary>The look the dock has when the styler does not say: what its DockLike theme draws.</summary>
    public const string FallbackDockColor = "#202020";

    public const int FallbackDockOpacity = 85;
    public const double FallbackDockRadius = 10;
    public const int FallbackDockGap = 3;

    /// <summary>
    /// Reads the mods' settings. <paramref name="island"/> holds those of the Adaptive Taskbar Island mod
    /// and <paramref name="styler"/> those of the Windows 11 Taskbar Styler, <c>null</c> when it is not on.
    /// Both are the names and values Windhawk keeps in its registry key.
    /// </summary>
    public static WindhawkTaskbar Read(IReadOnlyDictionary<string, string> island, IReadOnlyDictionary<string, string>? styler)
    {
        int? left = Integer(island, "leftReservePx");
        int? gap = Integer(island, "safetyGapPx");

        string? color = null;
        int? opacity = null;
        double? radius = null;
        int? top = null;
        int? bottom = null;
        WindhawkOutline? outline = null;
        if (styler is not null)
        {
            var constants = Constants(styler);
            if (constants.TryGetValue("DockBackground", out var brush))
                (color, opacity) = Brush(brush, constants);
            top = Gap(constants, "DockTopGap");
            bottom = Gap(constants, "DockBottomGap");
            radius = StylerRadius(styler, constants);
            outline = WindhawkOutline.Read(constants);
        }

        return new WindhawkTaskbar(Math.Max(0, left ?? DefaultLeftReservePx), Math.Max(0, gap ?? DefaultSafetyGapPx),
            color, opacity, radius, top, bottom)
        {
            DefaultReserveUsed = left is null,
            DefaultGapUsed = gap is null,
            Outline = outline,
        };
    }

    /// <summary>The colour and opacity of a brush written in XAML, such as an acrylic or a solid brush.</summary>
    public static (string? Color, int? Opacity) Brush(string xaml, IReadOnlyDictionary<string, string>? constants = null)
    {
        var colorMatch = Regex.Match(xaml, "(?:TintColor|Color)\\s*=\\s*\"(#[0-9A-Fa-f]{6}(?:[0-9A-Fa-f]{2})?)\"");
        string? color = null;
        int? alpha = null;
        if (colorMatch.Success)
        {
            var hex = colorMatch.Groups[1].Value[1..];
            if (hex.Length == 8)
            {
                alpha = (int)Math.Round(Convert.ToInt32(hex[..2], 16) * 100d / 255);
                hex = hex[2..];
            }

            color = "#" + hex.ToUpperInvariant();
        }

        int? opacity = alpha;
        var tint = Regex.Match(xaml, """\b(?:TintOpacity|Opacity)\s*=\s*["']([^"']+)["']""");
        if (tint.Success)
        {
            var text = tint.Groups[1].Value.Trim();
            if (text.StartsWith('$') && constants is not null && constants.TryGetValue(text[1..], out var named))
                text = named;
            if (double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                && value is >= 0 and <= 1)
                opacity = (int)Math.Round(value * 100);
        }

        return (color, opacity);
    }

    /// <summary>The <c>name=value</c> pairs of the style constants of the styler.</summary>
    private static Dictionary<string, string> Constants(IReadOnlyDictionary<string, string> styler)
    {
        var constants = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in styler)
        {
            if (!Regex.IsMatch(key, @"^styleConstants\[\d+\]$"))
                continue;
            int split = value.IndexOf('=');
            if (split > 0)
                constants[value[..split].Trim()] = value[(split + 1)..].Trim();
        }

        return constants;
    }

    private static int? Gap(Dictionary<string, string> constants, string name)
        => constants.TryGetValue(name, out var text) && Number(text) is { } value ? (int)Math.Round(value) : null;

    /// <summary>The corner radius the styler gives the background of the taskbar.</summary>
    private static double? StylerRadius(IReadOnlyDictionary<string, string> styler, Dictionary<string, string> constants)
    {
        foreach (var (key, target) in styler)
        {
            var match = Regex.Match(key, @"^controlStyles\[(\d+)\]\.target$");
            if (!match.Success || !target.Contains("TaskbarBackground", StringComparison.Ordinal))
                continue;
            string prefix = $"controlStyles[{match.Groups[1].Value}].styles[";
            foreach (var (styleKey, style) in styler)
            {
                if (!styleKey.StartsWith(prefix, StringComparison.Ordinal)
                    || !style.StartsWith("CornerRadius=", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var text = style["CornerRadius=".Length..].Trim();
                if (text.StartsWith('$') && constants.TryGetValue(text[1..], out var named))
                    text = named;
                if (Number(text) is { } radius)
                    return radius;
            }
        }

        return null;
    }

    /// <summary>The first number of text such as <c>10</c> or <c>10,10,0,0</c>.</summary>
    private static double? Number(string text)
    {
        var first = text.Split(',', ' ')[0];
        return double.TryParse(first, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;
    }

    private static int? Integer(IReadOnlyDictionary<string, string> values, string key)
        => values.TryGetValue(key, out var text) && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;
}

/// <summary>The reserve is measured in screen pixels, the width setting in whole DIPs.</summary>
public readonly record struct WindhawkWidthLimit(int AvailablePx, int Dpi, int MarginPx, int GapPx)
{
    public double AvailableDip => AvailablePx * 96d / Dpi;
    public int RequiredReserve(int widthDip) => TaskbarLayout.Scale(widthDip, Dpi) + MarginPx + GapPx;

    public double PreviewWidth(int widthDip) =>
        Math.Min(TaskbarLayout.Scale(widthDip, Dpi), AvailablePx) * 96d / Dpi;
}

/// <summary>Where the bars sit as the island on the left of a Windhawk taskbar.</summary>
public static class WindhawkIsland
{
    /// <summary>Narrowest the island may be squeezed, in physical pixels, before the bars look for another place.</summary>
    public const int MinWidthPx = 96;

    private static int AvailableWidth(int taskbarWidth, int reserve, int gap, int margin) =>
        Math.Max(0, Math.Min(taskbarWidth, Math.Max(0, reserve - gap)) - Math.Max(0, margin));

    public static WindhawkWidthLimit WidthLimit(int taskbarWidth, WindhawkTaskbar info, int marginDip, int dpi)
    {
        dpi = Math.Max(96, dpi);
        int margin = TaskbarLayout.Scale(marginDip, dpi);
        return new(AvailableWidth(taskbarWidth, info.LeftReservePx, info.SafetyGapPx, margin), dpi, margin, info.SafetyGapPx);
    }

    /// <summary>
    /// The island in screen pixels. It starts <paramref name="marginLeftPx"/> from the left edge of the
    /// taskbar and never goes past the left reserve less the safety gap, which is the space the taskbar
    /// keeps free for it: the central island starts after that. Empty on a vertical taskbar, or when
    /// the reserve leaves less than <see cref="MinWidthPx"/>.
    /// </summary>
    /// <param name="marginBottomPx">Distance from the edge of the screen the taskbar rests on.</param>
    public static PxRect Slot(
        PxRect taskbar,
        BarEdge edge,
        int leftReservePx,
        int safetyGapPx,
        int widthPx,
        int heightPx,
        int marginLeftPx,
        int marginBottomPx)
    {
        if (taskbar.IsEmpty || TaskbarLayout.IsVertical(edge))
            return default;

        int left = taskbar.Left + Math.Max(0, marginLeftPx);
        int available = AvailableWidth(taskbar.Width, leftReservePx, safetyGapPx, marginLeftPx);
        int right = left + Math.Min(Math.Max(1, widthPx), available);
        if (right - left < MinWidthPx)
            return default;

        int height = Math.Clamp(heightPx, 1, taskbar.Height);
        int margin = Math.Max(0, marginBottomPx);
        int top = edge == BarEdge.Top ? taskbar.Top + margin : taskbar.Bottom - margin - height;
        top = Math.Clamp(top, taskbar.Top, taskbar.Bottom - height);
        return new PxRect(left, top, right, top + height);
    }
}
