using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace CursorMeter.App;

/// <summary>The colours, text size and thresholds the bars draw with, resolved from the settings.</summary>
internal sealed class BarStyle
{
    public const double BaseTextSize = 32d / 3;

    public static BarStyle Default { get; } = From(AppSettings.Default);

    public required IBrush Text { get; init; }
    public required IBrush Muted { get; init; }
    public required IBrush CursorPool { get; init; }
    public required IBrush OtherPool { get; init; }
    public required IBrush Warn { get; init; }
    public required IBrush Hot { get; init; }
    /// <summary>The empty part of the progress bars and rings.</summary>
    public IBrush Track { get; init; } = Palette.Track;

    /// <summary>
    /// The text keeps its colour when a pool runs hot, as the text of the other islands of Start11 does. Only the bar
    /// changes: a red text on an island of any colour, red included, could not be read.
    /// </summary>
    public bool PlainText { get; init; }

    public double TextSize { get; init; } = BaseTextSize;
    public double WarnAt { get; init; } = AppSettings.DefaultWarnAt;
    public double HotAt { get; init; } = AppSettings.DefaultHotAt;
    public PoolView Pools { get; init; }
    public bool ShowRemaining { get; init; }
    public int RingThickness { get; init; } = AppSettings.Default.RingThickness;
    public int RingDiameter { get; init; } = AppSettings.Default.RingDiameter;

    /// <summary>Inner margin at the left of the box, in device-independent pixels.</summary>
    public double PaddingLeft { get; init; } = AppSettings.DefaultPadding;

    /// <summary>Inner margin at the right of the box, in device-independent pixels.</summary>
    public double PaddingRight { get; init; } = AppSettings.DefaultPadding;

    /// <summary>Thickness of the progress bars, in device-independent pixels.</summary>
    public double BarThickness { get; init; } = AppSettings.DefaultBarThickness;

    /// <summary>
    /// The style of the bars. The text size and colour and the thickness of the bars are the general ones, except
    /// for <paramref name="floating"/> bars when the user gave them their own. The inner margins are the same everywhere.
    /// </summary>
    public static BarStyle From(AppSettings settings, bool onLight = false, bool start11 = false, bool floating = false)
    {
        bool own = floating && settings.FloatingCustom;
        return new()
        {
        // On an island of Start11 the text is the one of its other islands, white or near black. The status
        // messages use it too, because the soft grey of the secondary text is hard to read on a coloured island.
        Text = Pick(own ? settings.FloatingTextColor ?? settings.TextColor : settings.TextColor,
            onLight ? Palette.LightText : start11 ? Palette.SystemText : Palette.Text),
        Muted = Pick(settings.MutedColor,
            start11 ? (onLight ? Palette.LightText : Palette.SystemText) : onLight ? Palette.LightMuted : Palette.Muted),
        CursorPool = Pick(settings.CursorColor, onLight ? Palette.LightCursorPool : Palette.CursorPool),
        OtherPool = Pick(settings.OtherColor, onLight ? Palette.LightOtherPool : Palette.OtherPool),
        Warn = Pick(settings.WarnColor, onLight ? Palette.LightWarn : Palette.Warn),
        Hot = Pick(settings.HotColor, onLight ? Palette.LightHot : Palette.Hot),
        Track = onLight ? Palette.LightTrack : Palette.Track,
        PlainText = start11,
        TextSize = BaseTextSize * (own ? settings.FloatingTextScale : settings.TextScale) / 100d,
        PaddingLeft = settings.PaddingLeft,
        PaddingRight = settings.PaddingRight,
        BarThickness = own ? settings.FloatingBarThickness : settings.BarThickness,
        WarnAt = settings.WarnAt,
        HotAt = settings.HotAt,
        Pools = settings.Pools,
        RingThickness = settings.RingThickness,
        RingDiameter = settings.RingDiameter,
        ShowRemaining = settings.ShowRemaining,
        };
    }

    /// <summary>The colour written as <c>#RRGGBB</c>, or <paramref name="fallback"/> when there is none.</summary>
    public static IBrush Pick(string? hex, IBrush fallback)
        => hex is not null && Color.TryParse(hex, out var color) ? new ImmutableSolidColorBrush(color) : fallback;

    public static Color? ColorOf(string? hex) => hex is not null && Color.TryParse(hex, out var color) ? color : null;
}
