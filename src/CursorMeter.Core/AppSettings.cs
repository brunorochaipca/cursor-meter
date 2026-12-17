using System.Globalization;
using System.Text;

namespace CursorMeter;

/// <summary>The look of the bars when they are not an island of the Start11 taskbar.</summary>
public enum BarTheme
{
    /// <summary>Dark in the plain box, the Start11 look while floating: what 1.2.7 did.</summary>
    Auto,

    /// <summary>The dark box.</summary>
    Dark,

    /// <summary>No fill at all: only the text and the bars over what is behind.</summary>
    Transparent,

    /// <summary>As part of the Start11 taskbar: no box in the plain bar, the island look while floating.</summary>
    Start11,
}

/// <summary>What draws the taskbar the bars sit in. The user says which, as the app cannot always tell.</summary>
public enum TaskbarKind
{
    /// <summary>The taskbar Windows draws, with no program changing its look.</summary>
    Windows,

    /// <summary>A taskbar that Start11 reshapes, with islands, rounded or solid.</summary>
    Start11,

    /// <summary>A taskbar styled by Windhawk mods, with the bars as the island on the left.</summary>
    Windhawk,
}

/// <summary>Which pools the bars show.</summary>
public enum PoolView
{
    Both,
    CursorOnly,
    OtherOnly,
}

/// <summary>
/// What the user chose in the settings panel. Kept as <c>key=value</c> lines in <c>settings.txt</c>;
/// a missing or invalid line falls back to the default, so a hand-edited file never breaks the app.
/// Colours are <c>#RRGGBB</c>, and <c>null</c> means the app's own colour.
/// </summary>
public sealed record AppSettings
{
    public const int DefaultWarnAt = 70;
    public const int DefaultHotAt = 90;

    public BarTheme Theme { get; init; } = BarTheme.Auto;

    /// <summary>Opacity of the fill behind the bars, in percent. Ignored by the transparent theme.</summary>
    public int BackgroundOpacity { get; init; } = 100;

    public string? TextColor { get; init; }
    public string? MutedColor { get; init; }
    public string? CursorColor { get; init; }
    public string? OtherColor { get; init; }
    public string? WarnColor { get; init; }
    public string? HotColor { get; init; }
    public string? OutlineColor { get; init; }

    /// <summary>Size of the text relative to the default, in percent.</summary>
    public int TextScale { get; init; } = 100;

    public const int MinTextScale = 80;
    public const int MaxTextScale = 140;
    public const int DefaultBarThickness = 6;

    /// <summary>Thickness of the progress bars, in device-independent pixels.</summary>
    public int BarThickness { get; init; } = DefaultBarThickness;

    /// <summary>
    /// The floating bars have a text size, colour and bar thickness of their own. Off, they use the general ones.
    /// </summary>
    public bool FloatingCustom { get; init; }

    public int FloatingTextScale { get; init; } = 100;
    public string? FloatingTextColor { get; init; }
    public int FloatingBarThickness { get; init; } = DefaultBarThickness;

    // Space between the edge of the box and the text and bars, in device-independent pixels.
    public const int DefaultPadding = 8;

    /// <summary>Inner margin at the left of the box, on every island and box of the bars.</summary>
    public int PaddingLeft { get; init; } = DefaultPadding;

    /// <summary>Inner margin at the right of the box. While <see cref="PaddingLinked"/> it is the left one.</summary>
    public int PaddingRight { get; init; } = DefaultPadding;

    /// <summary>Keeps the two inner margins equal, so the text sits symmetric in the box.</summary>
    public bool PaddingLinked { get; init; } = true;

    public bool Outline { get; init; } = true;

    public const int DefaultBarSpacing = 4;

    /// <summary>Space between the two bars, in pixels. Only the bars the GNOME Shell extension draws use it.</summary>
    public int BarSpacing { get; init; } = DefaultBarSpacing;

    /// <summary>Corner radius in device-independent pixels; -1 follows the theme.</summary>
    public int Radius { get; init; } = -1;

    public int RefreshMinutes { get; init; } = 3;
    public int WarnAt { get; init; } = DefaultWarnAt;
    public int HotAt { get; init; } = DefaultHotAt;

    /// <summary>ExtraSpend. Daily extra-plan ceiling in whole dollars. Zero keeps the minute graph in the normal colour.</summary>
    public int ExtraCeiling { get; init; }

    /// <summary>ExtraSpend. Minutes the minute graph stays open after the last consumption, when a consumption opened it.</summary>
    public int ExtraKeepMinutes { get; init; } = 2;

    /// <summary>Opacity of the floating bars until the pointer is over them, in percent.</summary>
    public int FadedOpacity { get; init; } = 40;

    /// <summary>The bars glide, instead of jumping, between the taskbar and the floating place.</summary>
    public bool GlideBars { get; init; } = true;

    public PoolView Pools { get; init; } = PoolView.Both;

    /// <summary>Hides the bars while a full-screen application has the screen, as the taskbar does.</summary>
    public bool HideInFullscreen { get; init; } = true;

    /// <summary>Shows what is left of each pool instead of what was used.</summary>
    public bool ShowRemaining { get; init; }

    /// <summary>What draws the taskbar. <c>null</c> until the user has said, which the first start asks for.</summary>
    public TaskbarKind? Taskbar { get; init; }
    public bool UseIsland { get; init; } = true;
    public int RingThickness { get; init; } = 4;
    public int RingDiameter { get; init; } = 56;

    // Taskbar Island: the bars as the left island of a Windhawk taskbar. Sizes are in device-independent
    // pixels and become physical pixels only when the island is placed. -1 follows the Windhawk mods.
    public const int DefaultIslandWidth = 252;
    public const int DefaultIslandMarginLeft = 8;
    /// <summary>Width of the island. It shrinks to the room the left reserve of the taskbar leaves.</summary>
    public int IslandWidth { get; init; } = DefaultIslandWidth;

    /// <summary>Height of the island; -1 fills the taskbar except for the gaps of the taskbar style.</summary>
    public int IslandHeight { get; init; } = -1;

    /// <summary>Distance from the left edge of the screen.</summary>
    public int IslandMarginLeft { get; init; } = DefaultIslandMarginLeft;

    /// <summary>Distance from the bottom of the taskbar; -1 follows the gap of the taskbar style.</summary>
    public int IslandMarginBottom { get; init; } = -1;

    /// <summary>Radius of the corners; -1 follows the taskbar style.</summary>
    public int IslandRadius { get; init; } = -1;

    /// <summary>Colour of the island, <c>#RRGGBB</c>; <c>null</c> follows the taskbar style.</summary>
    public string? IslandBackground { get; init; }

    /// <summary>Opacity of the island in percent; -1 follows the taskbar style.</summary>
    public int IslandOpacity { get; init; } = -1;

    public static AppSettings Default { get; } = new();

    /// <summary>The same settings with every value brought into its range.</summary>
    public AppSettings Normalize()
    {
        int warn = Math.Clamp(WarnAt, 1, 98);
        return this with
        {
            Taskbar = Taskbar is { } kind && Enum.IsDefined(kind) ? kind : null,
            RingThickness = Math.Clamp(RingThickness, 2, 6),
            RingDiameter = Math.Clamp(RingDiameter, 24, 56),
            IslandWidth = Math.Clamp(IslandWidth, 120, 600),
            IslandHeight = Auto(IslandHeight, 28, 96),
            IslandMarginLeft = Math.Clamp(IslandMarginLeft, 0, 64),
            IslandMarginBottom = Auto(IslandMarginBottom, 0, 32),
            IslandRadius = Auto(IslandRadius, 0, 32),
            IslandOpacity = Auto(IslandOpacity, 0, 100),
            PaddingLeft = Math.Clamp(PaddingLeft, 0, 32),
            PaddingRight = PaddingLinked ? Math.Clamp(PaddingLeft, 0, 32) : Math.Clamp(PaddingRight, 0, 32),
            BarThickness = Math.Clamp(BarThickness, 2, 14),
            FloatingTextScale = Math.Clamp(FloatingTextScale, MinTextScale, MaxTextScale),
            FloatingTextColor = NormalizeColor(FloatingTextColor),
            FloatingBarThickness = Math.Clamp(FloatingBarThickness, 2, 14),
            IslandBackground = NormalizeColor(IslandBackground),
            Theme = Enum.IsDefined(Theme) ? Theme : BarTheme.Auto,
            Pools = Enum.IsDefined(Pools) ? Pools : PoolView.Both,
            BackgroundOpacity = Math.Clamp(BackgroundOpacity, 0, 100),
            TextScale = Math.Clamp(TextScale, MinTextScale, MaxTextScale),
            Radius = Math.Clamp(Radius, -1, 16),
            BarSpacing = Math.Clamp(BarSpacing, 0, 16),
            RefreshMinutes = Math.Clamp(RefreshMinutes, 1, 60),
            WarnAt = warn,
            HotAt = Math.Clamp(HotAt, warn + 1, 100),
            ExtraCeiling = Math.Clamp(ExtraCeiling, 0, 500), // ExtraSpend
            ExtraKeepMinutes = Math.Clamp(ExtraKeepMinutes, 1, 60), // ExtraSpend
            FadedOpacity = Math.Clamp(FadedOpacity, 10, 90),
            TextColor = NormalizeColor(TextColor),
            MutedColor = NormalizeColor(MutedColor),
            CursorColor = NormalizeColor(CursorColor),
            OtherColor = NormalizeColor(OtherColor),
            WarnColor = NormalizeColor(WarnColor),
            HotColor = NormalizeColor(HotColor),
            OutlineColor = NormalizeColor(OutlineColor),
        };
    }

    /// <summary>A value that may be left to the taskbar style (any negative number) or sits in its range.</summary>
    private static int Auto(int value, int min, int max) => value < 0 ? -1 : Math.Clamp(value, min, max);

    /// <summary>The colour as <c>#RRGGBB</c> in capitals, or <c>null</c> when it is not a six-digit hex colour.</summary>
    public static string? NormalizeColor(string? text)
    {
        var value = text?.Trim();
        if (value is not { Length: 7 } || value[0] != '#')
            return null;
        for (int i = 1; i < value.Length; i++)
        {
            if (!Uri.IsHexDigit(value[i]))
                return null;
        }

        return value.ToUpperInvariant();
    }

    public static AppSettings Parse(string? text)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in (text ?? string.Empty).Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            int split = line.IndexOf('=');
            if (split > 0)
                values[line[..split].Trim()] = line[(split + 1)..].Trim();
        }

        var defaults = Default;

        // Earlier versions kept one padding for the island of Windhawk, which now sets both sides.
        int? legacy = values.TryGetValue("IslandPadding", out var old)
            && int.TryParse(old, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : null;

        // The text size, text colour and bar thickness of the Windhawk island are now the general ones. A value
        // the user had set there (not the old default) carries over unless the general one was changed since.
        int scale = Number(values, nameof(TextScale), defaults.TextScale);
        if (scale == defaults.TextScale && values.TryGetValue("IslandTextSize", out var oldSize)
            && int.TryParse(oldSize, NumberStyles.Integer, CultureInfo.InvariantCulture, out var px) && px != 11)
            scale = (int)Math.Round(px * 100d / (32d / 3));
        int thickness = Number(values, nameof(BarThickness), defaults.BarThickness);
        if (!values.ContainsKey(nameof(BarThickness)) && values.TryGetValue("IslandBarThickness", out var oldThickness)
            && int.TryParse(oldThickness, NumberStyles.Integer, CultureInfo.InvariantCulture, out var bar))
            thickness = bar;
        string? textColor = Text(values, nameof(TextColor)) ?? Text(values, "IslandTextColor");

        return new AppSettings
        {
            Theme = Enumeration(values, nameof(Theme), defaults.Theme),
            UseIsland = Flag(values, nameof(UseIsland), defaults.UseIsland),
            RingThickness = Number(values, nameof(RingThickness), defaults.RingThickness),
            RingDiameter = Number(values, nameof(RingDiameter), defaults.RingDiameter),
            Pools = Enumeration(values, nameof(Pools), defaults.Pools),
            Taskbar = values.TryGetValue(nameof(Taskbar), out var taskbar)
                && Enum.TryParse<TaskbarKind>(taskbar, ignoreCase: true, out var kind) && Enum.IsDefined(kind)
                ? kind
                : null,
            IslandWidth = Number(values, nameof(IslandWidth), defaults.IslandWidth),
            IslandHeight = Number(values, nameof(IslandHeight), defaults.IslandHeight),
            IslandMarginLeft = Number(values, nameof(IslandMarginLeft), defaults.IslandMarginLeft),
            IslandMarginBottom = Number(values, nameof(IslandMarginBottom), defaults.IslandMarginBottom),
            IslandRadius = Number(values, nameof(IslandRadius), defaults.IslandRadius),
            IslandOpacity = Number(values, nameof(IslandOpacity), defaults.IslandOpacity),
            IslandBackground = Text(values, nameof(IslandBackground)),
            BackgroundOpacity = Number(values, nameof(BackgroundOpacity), defaults.BackgroundOpacity),
            TextScale = scale,
            BarThickness = thickness,
            FloatingCustom = Flag(values, nameof(FloatingCustom), defaults.FloatingCustom),
            FloatingTextScale = Number(values, nameof(FloatingTextScale), defaults.FloatingTextScale),
            FloatingTextColor = Text(values, nameof(FloatingTextColor)),
            FloatingBarThickness = Number(values, nameof(FloatingBarThickness), defaults.FloatingBarThickness),
            PaddingLeft = Number(values, nameof(PaddingLeft), legacy ?? defaults.PaddingLeft),
            PaddingRight = Number(values, nameof(PaddingRight), legacy ?? defaults.PaddingRight),
            PaddingLinked = Flag(values, nameof(PaddingLinked), defaults.PaddingLinked),
            Radius = Number(values, nameof(Radius), defaults.Radius),
            BarSpacing = Number(values, nameof(BarSpacing), defaults.BarSpacing),
            RefreshMinutes = Number(values, nameof(RefreshMinutes), defaults.RefreshMinutes),
            WarnAt = Number(values, nameof(WarnAt), defaults.WarnAt),
            HotAt = Number(values, nameof(HotAt), defaults.HotAt),
            ExtraCeiling = Number(values, nameof(ExtraCeiling), defaults.ExtraCeiling), // ExtraSpend
            ExtraKeepMinutes = Number(values, nameof(ExtraKeepMinutes), defaults.ExtraKeepMinutes), // ExtraSpend
            FadedOpacity = Number(values, nameof(FadedOpacity), defaults.FadedOpacity),
            Outline = Flag(values, nameof(Outline), defaults.Outline),
            GlideBars = Flag(values, nameof(GlideBars), defaults.GlideBars),
            ShowRemaining = Flag(values, nameof(ShowRemaining), defaults.ShowRemaining),
            HideInFullscreen = Flag(values, nameof(HideInFullscreen), defaults.HideInFullscreen),
            TextColor = textColor,
            MutedColor = Text(values, nameof(MutedColor)),
            CursorColor = Text(values, nameof(CursorColor)),
            OtherColor = Text(values, nameof(OtherColor)),
            WarnColor = Text(values, nameof(WarnColor)),
            HotColor = Text(values, nameof(HotColor)),
            OutlineColor = Text(values, nameof(OutlineColor)),
        }.Normalize();
    }

    public string Format()
    {
        var s = Normalize();
        var text = new StringBuilder();
        void Line(string key, object? value)
        {
            if (value is not null)
                text.Append(key).Append('=').Append(Convert.ToString(value, CultureInfo.InvariantCulture)).Append('\n');
        }

        Line(nameof(Taskbar), s.Taskbar);
        Line(nameof(UseIsland), s.UseIsland);
        Line(nameof(RingThickness), s.RingThickness);
        Line(nameof(RingDiameter), s.RingDiameter);
        Line(nameof(IslandWidth), s.IslandWidth);
        Line(nameof(IslandHeight), s.IslandHeight);
        Line(nameof(IslandMarginLeft), s.IslandMarginLeft);
        Line(nameof(IslandMarginBottom), s.IslandMarginBottom);
        Line(nameof(IslandRadius), s.IslandRadius);
        Line(nameof(IslandBackground), s.IslandBackground);
        Line(nameof(IslandOpacity), s.IslandOpacity);
        Line(nameof(Theme), s.Theme);
        Line(nameof(BackgroundOpacity), s.BackgroundOpacity);
        Line(nameof(Outline), s.Outline ? 1 : 0);
        Line(nameof(Radius), s.Radius);
        Line(nameof(TextScale), s.TextScale);
        Line(nameof(BarThickness), s.BarThickness);
        Line(nameof(FloatingCustom), s.FloatingCustom ? 1 : 0);
        Line(nameof(FloatingTextScale), s.FloatingTextScale);
        Line(nameof(FloatingTextColor), s.FloatingTextColor);
        Line(nameof(FloatingBarThickness), s.FloatingBarThickness);
        Line(nameof(PaddingLeft), s.PaddingLeft);
        Line(nameof(PaddingRight), s.PaddingRight);
        Line(nameof(PaddingLinked), s.PaddingLinked ? 1 : 0);
        Line(nameof(BarSpacing), s.BarSpacing);
        Line(nameof(Pools), s.Pools);
        Line(nameof(ShowRemaining), s.ShowRemaining ? 1 : 0);
        Line(nameof(HideInFullscreen), s.HideInFullscreen ? 1 : 0);
        Line(nameof(RefreshMinutes), s.RefreshMinutes);
        Line(nameof(WarnAt), s.WarnAt);
        Line(nameof(HotAt), s.HotAt);
        Line(nameof(ExtraCeiling), s.ExtraCeiling); // ExtraSpend
        Line(nameof(ExtraKeepMinutes), s.ExtraKeepMinutes); // ExtraSpend
        Line(nameof(FadedOpacity), s.FadedOpacity);
        Line(nameof(GlideBars), s.GlideBars ? 1 : 0);
        Line(nameof(TextColor), s.TextColor);
        Line(nameof(MutedColor), s.MutedColor);
        Line(nameof(CursorColor), s.CursorColor);
        Line(nameof(OtherColor), s.OtherColor);
        Line(nameof(WarnColor), s.WarnColor);
        Line(nameof(HotColor), s.HotColor);
        Line(nameof(OutlineColor), s.OutlineColor);
        return text.ToString();
    }

    private static int Number(Dictionary<string, string> values, string key, int fallback)
        => values.TryGetValue(key, out var text) && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)
            ? number
            : fallback;

    private static bool Flag(Dictionary<string, string> values, string key, bool fallback)
    {
        if (!values.TryGetValue(key, out var text))
            return fallback;
        if (text is "1" || text.Equals("true", StringComparison.OrdinalIgnoreCase))
            return true;
        if (text is "0" || text.Equals("false", StringComparison.OrdinalIgnoreCase))
            return false;
        return fallback;
    }

    private static T Enumeration<T>(Dictionary<string, string> values, string key, T fallback)
        where T : struct, Enum
        => values.TryGetValue(key, out var text) && Enum.TryParse<T>(text, ignoreCase: true, out var value) && Enum.IsDefined(value)
            ? value
            : fallback;

    private static string? Text(Dictionary<string, string> values, string key)
        => values.TryGetValue(key, out var text) ? text : null;
}
