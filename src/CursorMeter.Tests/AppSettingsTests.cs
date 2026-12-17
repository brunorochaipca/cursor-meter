using Xunit;

namespace CursorMeter.Tests;

public sealed class AppSettingsTests
{
    [Fact]
    public void Nothing_saved_gives_the_defaults()
    {
        Assert.Equal(AppSettings.Default, AppSettings.Parse(null));
        Assert.Equal(AppSettings.Default, AppSettings.Parse(""));
        Assert.Equal(BarTheme.Auto, AppSettings.Default.Theme);
        Assert.Equal(3, AppSettings.Default.RefreshMinutes);
        Assert.Equal((70, 90), (AppSettings.Default.WarnAt, AppSettings.Default.HotAt));
    }

    [Fact]
    public void Settings_survive_a_round_trip()
    {
        var settings = new AppSettings
        {
            Theme = BarTheme.Transparent,
            BackgroundOpacity = 35,
            TextColor = "#FFEEDD",
            HotColor = "#FF0000",
            TextScale = 90,
            BarSpacing = 9,
            Outline = false,
            Radius = 8,
            RefreshMinutes = 10,
            WarnAt = 60,
            HotAt = 85,
            FadedOpacity = 25,
            GlideBars = false,
            Pools = PoolView.CursorOnly,
            ShowRemaining = true,
            HideInFullscreen = false,
            ExtraCeiling = 15,
            ExtraKeepMinutes = 5,
            Taskbar = TaskbarKind.Windhawk,
            UseIsland = false,
            RingThickness = 3,
            RingDiameter = 32,
            IslandWidth = 300,
            IslandHeight = 48,
            IslandMarginLeft = 12,
            IslandMarginBottom = 2,
            IslandRadius = 14,
            IslandBackground = "#112233",
            IslandOpacity = 70,
            PaddingLeft = 10,
            PaddingRight = 3,
            PaddingLinked = false,
            BarThickness = 8,
            FloatingCustom = true,
            FloatingTextScale = 120,
            FloatingTextColor = "#EEEEEE",
            FloatingBarThickness = 10,
        };

        Assert.Equal(settings, AppSettings.Parse(settings.Format()));
    }

    [Fact]
    public void Existing_taskbars_keep_automatic_islands_and_safe_ring_sizes()
    {
        var settings = AppSettings.Parse("Taskbar=Windhawk\nRingThickness=90\nRingDiameter=0");
        Assert.True(settings.UseIsland);
        Assert.Equal(6, settings.RingThickness);
        Assert.Equal(24, settings.RingDiameter);
    }

    [Fact]
    public void The_taskbar_is_not_chosen_until_the_user_says()
    {
        Assert.Null(AppSettings.Default.Taskbar);
        Assert.Null(AppSettings.Parse("Theme=Dark").Taskbar);
        Assert.Null(AppSettings.Parse("Taskbar=Aero").Taskbar);
        Assert.Null(AppSettings.Parse("Taskbar=7").Taskbar);
        Assert.Equal(TaskbarKind.Start11, AppSettings.Parse("taskbar=start11").Taskbar);
        Assert.DoesNotContain("Taskbar=", AppSettings.Default.Format().Replace("Taskbar Island", ""));
        Assert.Contains("Taskbar=Windows", (AppSettings.Default with { Taskbar = TaskbarKind.Windows }).Format());
    }

    [Fact]
    public void The_island_follows_the_taskbar_style_until_the_user_sets_a_value()
    {
        var island = AppSettings.Default;

        Assert.Equal((-1, -1, -1, -1), (island.IslandHeight, island.IslandMarginBottom, island.IslandRadius, island.IslandOpacity));
        Assert.Null(island.IslandBackground);
        Assert.Equal(252, island.IslandWidth);
    }

    [Fact]
    public void Island_numbers_are_brought_into_range_and_any_negative_means_automatic()
    {
        var parsed = AppSettings.Parse(
            "IslandWidth=9999\nIslandHeight=-40\nIslandMarginLeft=-3\nIslandMarginBottom=900\nIslandRadius=-1\nIslandOpacity=300\n"
            + "TextScale=900\nPaddingLinked=0\nPaddingLeft=99\nPaddingRight=-4\nBarThickness=0\nFloatingTextScale=1\nFloatingBarThickness=99\n"
            + "IslandBackground=blue");

        Assert.Equal(600, parsed.IslandWidth);
        Assert.Equal(-1, parsed.IslandHeight);
        Assert.Equal(0, parsed.IslandMarginLeft);
        Assert.Equal(32, parsed.IslandMarginBottom);
        Assert.Equal(-1, parsed.IslandRadius);
        Assert.Equal(100, parsed.IslandOpacity);
        Assert.Equal(AppSettings.MaxTextScale, parsed.TextScale);
        Assert.Equal(32, parsed.PaddingLeft);
        Assert.Equal(0, parsed.PaddingRight);
        Assert.Equal(2, parsed.BarThickness);
        Assert.Equal(AppSettings.MinTextScale, parsed.FloatingTextScale);
        Assert.Equal(14, parsed.FloatingBarThickness);
        Assert.Null(parsed.IslandBackground);
        Assert.Equal(28, AppSettings.Parse("IslandHeight=3").IslandHeight);
    }

    [Fact]
    public void The_inner_margins_are_equal_until_the_user_unlinks_them()
    {
        Assert.True(AppSettings.Default.PaddingLinked);
        Assert.Equal((8, 8), (AppSettings.Default.PaddingLeft, AppSettings.Default.PaddingRight));

        // Linked, the right margin follows the left one whatever the file says.
        var linked = AppSettings.Parse("PaddingLeft=12\nPaddingRight=3");
        Assert.Equal((12, 12), (linked.PaddingLeft, linked.PaddingRight));

        var apart = AppSettings.Parse("PaddingLinked=0\nPaddingLeft=12\nPaddingRight=3");
        Assert.Equal((12, 3), (apart.PaddingLeft, apart.PaddingRight));
        Assert.Equal(apart, AppSettings.Parse(apart.Format()));
    }

    [Fact]
    public void The_old_island_padding_becomes_both_inner_margins()
    {
        var old = AppSettings.Parse("IslandPadding=10");
        Assert.Equal((10, 10), (old.PaddingLeft, old.PaddingRight));

        var both = AppSettings.Parse("IslandPadding=10\nPaddingLinked=0\nPaddingLeft=4\nPaddingRight=5");
        Assert.Equal((4, 5), (both.PaddingLeft, both.PaddingRight));
    }

    [Fact]
    public void The_text_and_bars_of_the_old_windhawk_island_become_the_general_ones()
    {
        // Changed by the user: carried over. 14 px against the 10.67 px of the default text is 131%.
        var changed = AppSettings.Parse("IslandTextSize=14\nIslandBarThickness=9\nIslandTextColor=#EEEEEE");
        Assert.Equal((131, 9, "#EEEEEE"), (changed.TextScale, changed.BarThickness, changed.TextColor));

        // The old defaults, which every settings file has, change nothing.
        var untouched = AppSettings.Parse("IslandTextSize=11\nTextScale=90\nIslandBarThickness=6");
        Assert.Equal((90, 6, (string?)null), (untouched.TextScale, untouched.BarThickness, untouched.TextColor));

        // What was set in the general settings wins.
        var general = AppSettings.Parse("IslandTextSize=14\nTextColor=#112233\nIslandTextColor=#EEEEEE\nBarThickness=4\nIslandBarThickness=9");
        Assert.Equal(("#112233", 4), (general.TextColor, general.BarThickness));
    }

    [Fact]
    public void The_floating_bars_follow_the_general_look_until_the_user_customises_it()
    {
        Assert.False(AppSettings.Default.FloatingCustom);
        Assert.False(AppSettings.Parse("Theme=Dark").FloatingCustom);
        Assert.True(AppSettings.Parse("FloatingCustom=1").FloatingCustom);
    }

    [Fact]
    public void The_bars_hide_in_full_screen_unless_the_user_turns_it_off()
    {
        Assert.True(AppSettings.Default.HideInFullscreen);
        Assert.True(AppSettings.Parse("Theme=Dark").HideInFullscreen);
        Assert.False(AppSettings.Parse("HideInFullscreen=0").HideInFullscreen);
        Assert.True(AppSettings.Parse("HideInFullscreen=maybe").HideInFullscreen);
    }

    [Fact]
    public void The_bars_glide_unless_the_user_turns_it_off()
    {
        Assert.True(AppSettings.Default.GlideBars);
        Assert.True(AppSettings.Parse("Theme=Dark").GlideBars);
        Assert.False(AppSettings.Parse("GlideBars=0").GlideBars);
        Assert.True(AppSettings.Parse("GlideBars=maybe").GlideBars);
    }

    [Fact]
    public void Colours_are_kept_in_capitals_and_bad_ones_are_dropped()
    {
        var parsed = AppSettings.Parse("TextColor=#ffeedd\nMutedColor=red\nCursorColor=#12345\nOtherColor=#GG0000\nHotColor= #aabbcc ");

        Assert.Equal("#FFEEDD", parsed.TextColor);
        Assert.Null(parsed.MutedColor);
        Assert.Null(parsed.CursorColor);
        Assert.Null(parsed.OtherColor);
        Assert.Equal("#AABBCC", parsed.HotColor);
    }

    [Fact]
    public void Numbers_are_brought_into_range()
    {
        var parsed = AppSettings.Parse("BackgroundOpacity=400\nTextScale=10\nRadius=99\nBarSpacing=99\nRefreshMinutes=0\nFadedOpacity=0");

        Assert.Equal(100, parsed.BackgroundOpacity);
        Assert.Equal(80, parsed.TextScale);
        Assert.Equal(16, parsed.Radius);
        Assert.Equal(16, parsed.BarSpacing);
        Assert.Equal(0, AppSettings.Parse("BarSpacing=-5").BarSpacing);
        Assert.Equal(1, parsed.RefreshMinutes);
        Assert.Equal(10, parsed.FadedOpacity);
        Assert.Equal(500, AppSettings.Parse("ExtraCeiling=900").ExtraCeiling);
        Assert.Equal(0, AppSettings.Parse("ExtraCeiling=-4").ExtraCeiling);
        Assert.Equal(15, AppSettings.Parse("ExtraCeiling=15").ExtraCeiling);
        Assert.Equal(2, AppSettings.Default.ExtraKeepMinutes);
        Assert.Equal(2, AppSettings.Parse("Theme=Dark").ExtraKeepMinutes);
        Assert.Equal(1, AppSettings.Parse("ExtraKeepMinutes=0").ExtraKeepMinutes);
        Assert.Equal(60, AppSettings.Parse("ExtraKeepMinutes=900").ExtraKeepMinutes);
    }

    [Fact]
    public void The_critical_threshold_stays_above_the_warning_one()
    {
        var parsed = AppSettings.Parse("WarnAt=95\nHotAt=50");

        Assert.Equal(95, parsed.WarnAt);
        Assert.Equal(96, parsed.HotAt);
        Assert.Equal((98, 99), (AppSettings.Parse("WarnAt=200").WarnAt, AppSettings.Parse("WarnAt=200").HotAt));
    }

    [Fact]
    public void Garbage_and_unknown_lines_fall_back_to_the_defaults()
    {
        var parsed = AppSettings.Parse("Theme=Neon\nPools=7\nOutline=maybe\nRadius=wide\nFuture=1\n=\nnot a line\n\u0000");

        Assert.Equal(AppSettings.Default, parsed);
    }

    [Fact]
    public void Names_and_booleans_are_read_loosely()
    {
        var parsed = AppSettings.Parse("theme=transparent\nPOOLS=otheronly\nOutline=false\nShowRemaining=true\r\nWarnAt = 50 \r\n");

        Assert.Equal(BarTheme.Transparent, parsed.Theme);
        Assert.Equal(PoolView.OtherOnly, parsed.Pools);
        Assert.False(parsed.Outline);
        Assert.True(parsed.ShowRemaining);
        Assert.Equal(50, parsed.WarnAt);
    }

    [Theory]
    [InlineData(69.9, QuotaTone.Ok)]
    [InlineData(70, QuotaTone.Warn)]
    [InlineData(89.9, QuotaTone.Warn)]
    [InlineData(90, QuotaTone.Hot)]
    [InlineData(double.NaN, QuotaTone.Unknown)]
    public void The_default_thresholds_are_the_ones_the_bars_always_used(double percent, QuotaTone tone)
        => Assert.Equal(tone, UsageQuotas.ToneOf(percent));

    [Fact]
    public void Thresholds_can_be_moved()
    {
        Assert.Equal(QuotaTone.Ok, UsageQuotas.ToneOf(49, 50, 80));
        Assert.Equal(QuotaTone.Warn, UsageQuotas.ToneOf(50, 50, 80));
        Assert.Equal(QuotaTone.Hot, UsageQuotas.ToneOf(80, 50, 80));
    }
}
