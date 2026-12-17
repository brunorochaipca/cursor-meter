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
        int left = Integer(island, "leftReservePx") ?? DefaultLeftReservePx;
        int gap = Integer(island, "safetyGapPx") ?? DefaultSafetyGapPx;
        left = Math.Max(0, left);
        gap = Math.Max(0, gap);

        string? color = null;
        int? opacity = null;
        double? radius = null;
        int? top = null;
        int? bottom = null;
        if (styler is not null)
        {
            var constants = Constants(styler);
            if (constants.TryGetValue("DockBackground", out var brush))
                (color, opacity) = Brush(brush);
            top = Gap(constants, "DockTopGap");
            bottom = Gap(constants, "DockBottomGap");
            radius = StylerRadius(styler, constants);
        }

        return new WindhawkTaskbar(left, gap, color, opacity, radius, top, bottom);
    }

    /// <summary>The colour and opacity of a brush written in XAML, such as an acrylic or a solid brush.</summary>
    public static (string? Color, int? Opacity) Brush(string xaml)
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
        var tint = Regex.Match(xaml, "(?:TintOpacity|Opacity)\\s*=\\s*\"([0-9.,]+)\"");
        if (tint.Success
            && double.TryParse(tint.Groups[1].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            opacity = (int)Math.Round(Math.Clamp(value, 0, 1) * 100);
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

/// <summary>Where the bars sit as the island on the left of a Windhawk taskbar.</summary>
public static class WindhawkIsland
{
    /// <summary>Narrowest the island may be squeezed, in physical pixels, before the bars look for another place.</summary>
    public const int MinWidthPx = 96;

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
        int limit = taskbar.Left + Math.Max(0, leftReservePx - safetyGapPx);
        int right = Math.Min(left + Math.Max(1, widthPx), Math.Min(limit, taskbar.Right));
        if (right - left < MinWidthPx)
            return default;

        int height = Math.Clamp(heightPx, 1, taskbar.Height);
        int margin = Math.Max(0, marginBottomPx);
        int top = edge == BarEdge.Top ? taskbar.Top + margin : taskbar.Bottom - margin - height;
        top = Math.Clamp(top, taskbar.Top, taskbar.Bottom - height);
        return new PxRect(left, top, right, top + height);
    }
}
