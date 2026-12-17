using System.Diagnostics;
using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Media;
using Microsoft.Win32;

namespace CursorMeter.App.Windows;

/// <summary>
/// Reads the Windhawk mods that shape the taskbar, so the bars can be the island on its left. Windhawk
/// keeps the mods and their settings in <c>HKLM\SOFTWARE\Windhawk\Engine\Mods</c>, which any user can read.
/// Nothing here writes to Windhawk or to the taskbar.
/// </summary>
internal static class WindhawkTheme
{
    private const string ModsKey = @"SOFTWARE\Windhawk\Engine\Mods";
    private const string IslandMod = "adaptive-taskbar-island";
    private const string StylerMod = "windows-11-taskbar-styler";

    /// <summary>How long a read of the registry is kept. Placement asks for it on every taskbar event.</summary>
    private static readonly long CacheMs = 1500;

    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static long _readAt = long.MinValue;
    private static WindhawkTaskbar? _cached;

    /// <summary>
    /// What the mods say, or <c>null</c> when the Adaptive Taskbar Island mod is not installed or is
    /// disabled: then there is no island to fit in and the bars are placed the plain way.
    /// </summary>
    public static WindhawkTaskbar? Current()
    {
        if (!OperatingSystem.IsWindows())
            return null;

        long now = Clock.ElapsedMilliseconds;
        if (_readAt != long.MinValue && now - _readAt < CacheMs)
            return _cached;

        _readAt = now;
        _cached = Load();
        return _cached;
    }

    /// <summary>Forgets what was read, so the next placement reads the registry again.</summary>
    public static void Refresh() => _readAt = long.MinValue;

    [SupportedOSPlatform("windows")]
    private static WindhawkTaskbar? Load()
    {
        try
        {
            using var mods = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64).OpenSubKey(ModsKey);
            if (mods is null)
                return null;

            using var island = OpenMod(mods, IslandMod);
            if (island is null || IsDisabled(island))
                return null;

            using var styler = OpenMod(mods, StylerMod);
            return WindhawkTaskbar.Read(
                Settings(island) ?? new Dictionary<string, string>(),
                styler is not null && !IsDisabled(styler) ? Settings(styler) : null);
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return null;
        }
    }

    /// <summary>The key of a mod. A mod written locally is <c>local@id</c>, one from the catalogue is just <c>id</c>.</summary>
    [SupportedOSPlatform("windows")]
    private static RegistryKey? OpenMod(RegistryKey mods, string id)
    {
        foreach (var name in mods.GetSubKeyNames())
        {
            if (name.Equals(id, StringComparison.OrdinalIgnoreCase) || name.EndsWith("@" + id, StringComparison.OrdinalIgnoreCase))
                return mods.OpenSubKey(name);
        }

        return null;
    }

    [SupportedOSPlatform("windows")]
    private static bool IsDisabled(RegistryKey mod) => mod.GetValue("Disabled") is int disabled && disabled != 0;

    [SupportedOSPlatform("windows")]
    private static Dictionary<string, string>? Settings(RegistryKey mod)
    {
        using var settings = mod.OpenSubKey("Settings");
        if (settings is null)
            return null;
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var name in settings.GetValueNames())
        {
            if (settings.GetValue(name) is { } value)
                values[name] = Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? "";
        }

        return values;
    }

    /// <summary>
    /// How the island looks at <paramref name="dpi"/>: what the user set, and for every value left on
    /// automatic what the taskbar style draws behind its own buttons.
    /// </summary>
    public static IslandLook Look(AppSettings settings, WindhawkTaskbar? windhawk, int dpi)
    {
        var color = BarStyle.ColorOf(settings.IslandBackground)
            ?? BarStyle.ColorOf(windhawk?.DockColor)
            ?? Color.Parse(WindhawkTaskbar.FallbackDockColor);
        int opacity = settings.IslandOpacity >= 0
            ? settings.IslandOpacity
            : windhawk?.DockOpacity ?? WindhawkTaskbar.FallbackDockOpacity;
        double radius = settings.IslandRadius >= 0
            ? settings.IslandRadius
            : windhawk?.DockRadius ?? WindhawkTaskbar.FallbackDockRadius;

        var fill = Color.FromArgb((byte)Math.Round(255d * Math.Clamp(opacity, 0, 100) / 100), color.R, color.G, color.B);
        var outline = windhawk?.Outline;
        return new IslandLook(fill, null, outline?.Width ?? 1, radius * dpi / 96)
        {
            Windhawk = true,
            OutlineBrush = outline is null ? null : OutlineBrush(outline),
        };
    }

    private static IBrush OutlineBrush(WindhawkOutline outline)
    {
        if (outline.Stops.Count == 1)
            return new SolidColorBrush(Color.Parse(outline.Stops[0].Color));

        var brush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(outline.Start.X, outline.Start.Y, RelativeUnit.Relative),
            EndPoint = new RelativePoint(outline.End.X, outline.End.Y, RelativeUnit.Relative),
        };
        foreach (var (color, offset) in outline.Stops)
            brush.GradientStops.Add(new GradientStop(Color.Parse(color), offset));
        return brush;
    }

    /// <summary>The height of the island in device-independent pixels, for a taskbar that high.</summary>
    public static double Height(AppSettings settings, WindhawkTaskbar? windhawk, double taskbarDip)
    {
        if (settings.IslandHeight >= 0)
            return settings.IslandHeight;
        double gaps = (windhawk?.DockTopGap ?? WindhawkTaskbar.FallbackDockGap) + (windhawk?.DockBottomGap ?? WindhawkTaskbar.FallbackDockGap);
        return Math.Max(28, taskbarDip - gaps);
    }

    /// <summary>The distance of the island from the edge the taskbar rests on, in device-independent pixels.</summary>
    public static double MarginBottom(AppSettings settings, WindhawkTaskbar? windhawk) => settings.IslandMarginBottom >= 0
        ? settings.IslandMarginBottom
        : windhawk?.DockBottomGap ?? WindhawkTaskbar.FallbackDockGap;
}
