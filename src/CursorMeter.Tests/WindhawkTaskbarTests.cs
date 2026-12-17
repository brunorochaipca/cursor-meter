using Xunit;

namespace CursorMeter.Tests;

public sealed class WindhawkTaskbarTests
{
    private static Dictionary<string, string> Island(int left = 320, int gap = 24) => new()
    {
        ["leftReservePx"] = left.ToString(),
        ["rightReservePx"] = "310",
        ["safetyGapPx"] = gap.ToString(),
        ["maximumIslandPx"] = "1200",
    };

    /// <summary>The settings of the Windows 11 Taskbar Styler with its DockLike theme, as Windhawk keeps them.</summary>
    private static Dictionary<string, string> Styler() => new()
    {
        ["theme"] = "DockLike",
        ["styleConstants[0]"] = "DockTopGap=3",
        ["styleConstants[1]"] = "DockBottomGap=4",
        ["styleConstants[2]"] = "DockBackground=<AcrylicBrush TintColor=\"#303a4b\" TintOpacity=\"0.85\" FallbackColor=\"#202020\"/>",
        ["controlStyles[0].target"] = "Taskbar.TaskbarFrame > Grid#RootGrid > Taskbar.TaskbarBackground > Grid",
        ["controlStyles[0].styles[0]"] = "CornerRadius=12",
        ["controlStyles[1].target"] = "StackPanel#SystemTrayFrameGrid",
        ["controlStyles[1].styles[0]"] = "CornerRadius=16",
    };

    [Fact]
    public void Island_outline_keeps_the_gradient_direction_colors_and_offsets()
    {
        var styler = Styler();
        styler["styleConstants[4]"] = "IslandOutlineEnabled=1";
        styler["styleConstants[5]"] = "IslandOutlineWidth=2";
        styler["styleConstants[6]"] = """
            IslandOutlineBrush=<LinearGradientBrush StartPoint="0,0" EndPoint="0,1"><GradientStop Color="#EAF8F2" Offset="0"/><GradientStop Color="#A7CBC1" Offset="0.42"/><GradientStop Color="#36B7A9" Offset="1"/></LinearGradientBrush>
            """;

        var outline = Assert.IsType<WindhawkOutline>(WindhawkTaskbar.Read(Island(), styler).Outline);
        Assert.Equal(2, outline.Width);
        Assert.Equal((0d, 0d), outline.Start);
        Assert.Equal((0d, 1d), outline.End);
        Assert.Equal(new[] { ("#EAF8F2", 0d), ("#A7CBC1", 0.42), ("#36B7A9", 1d) }, outline.Stops);
    }

    [Theory]
    [InlineData("0", "2", "#EAF8F2")]
    [InlineData("1", "0", "#EAF8F2")]
    [InlineData("1", "NaN", "#EAF8F2")]
    [InlineData("1", "2", "<LinearGradientBrush>")]
    [InlineData("1", "2", "<LinearGradientBrush><GradientStop Color='bad' Offset='0'/></LinearGradientBrush>")]
    public void Disabled_or_invalid_outline_does_not_affect_the_background(string enabled, string width, string brush)
    {
        var styler = Styler();
        styler["styleConstants[4]"] = $"IslandOutlineEnabled={enabled}";
        styler["styleConstants[5]"] = $"IslandOutlineWidth={width}";
        styler["styleConstants[6]"] = $"IslandOutlineBrush={brush}";

        var read = WindhawkTaskbar.Read(Island(), styler);
        Assert.Null(read.Outline);
        Assert.Equal("#303A4B", read.DockColor);
    }

    [Fact]
    public void The_reserve_and_the_gap_come_from_the_island_mod()
    {
        var read = WindhawkTaskbar.Read(Island(400, 30), null);

        Assert.Equal((400, 30), (read.LeftReservePx, read.SafetyGapPx));
    }

    [Fact]
    public void A_mod_with_nothing_saved_has_its_documented_defaults()
    {
        var read = WindhawkTaskbar.Read(new Dictionary<string, string>(), null);

        Assert.Equal((320, 24), (read.LeftReservePx, read.SafetyGapPx));
        Assert.True(read.DefaultReserveUsed);
        Assert.True(read.DefaultGapUsed);
        Assert.Null(read.DockColor);
        Assert.Null(read.DockOpacity);
    }

    [Fact]
    public void The_dock_look_comes_from_the_styler()
    {
        var read = WindhawkTaskbar.Read(Island(), Styler());

        Assert.Equal("#303A4B", read.DockColor);
        Assert.Equal(85, read.DockOpacity);
        Assert.False(read.DefaultReserveUsed);
        Assert.False(read.DefaultGapUsed);
        Assert.Equal(12, read.DockRadius);
        Assert.Equal((3, 4), (read.DockTopGap, read.DockBottomGap));
    }

    [Fact]
    public void A_dock_colour_without_opacity_does_not_claim_the_default_was_read()
    {
        var styler = Styler();
        styler["styleConstants[2]"] = "DockBackground=<SolidColorBrush Color=\"#363636\"/>";
        var read = WindhawkTaskbar.Read(Island(), styler);
        Assert.Equal("#363636", read.DockColor);
        Assert.Null(read.DockOpacity);
    }

    [Fact]
    public void A_solid_dock_can_reference_a_separate_opacity_setting()
    {
        var styler = Styler();
        styler["styleConstants[2]"] = "DockBackground=<SolidColorBrush Color=\"#363636\" Opacity=\"$IslandOpacity\"/>";
        styler["styleConstants[3]"] = "IslandOpacity=0.42";
        Assert.Equal(42, WindhawkTaskbar.Read(Island(), styler).DockOpacity);
        styler["styleConstants[3]"] = "IslandOpacity=0";
        Assert.Equal(0, WindhawkTaskbar.Read(Island(), styler).DockOpacity);
    }

    [Fact]
    public void Without_the_styler_the_dock_look_is_left_open()
    {
        var read = WindhawkTaskbar.Read(Island(), null);

        Assert.Null(read.DockColor);
        Assert.Null(read.DockRadius);
        Assert.Null(read.DockTopGap);
    }

    [Fact]
    public void A_radius_may_be_a_named_constant()
    {
        var styler = Styler();
        styler["styleConstants[3]"] = "DockRadius=8";
        styler["controlStyles[0].styles[0]"] = "CornerRadius=$DockRadius";

        Assert.Equal(8, WindhawkTaskbar.Read(Island(), styler).DockRadius);
    }

    [Theory]
    [InlineData("<AcrylicBrush TintColor=\"#202020\" TintOpacity=\"0.85\"/>", "#202020", 85)]
    [InlineData("<AcrylicBrush TintColor=\"#80FF0000\" TintOpacity=\"0.5\"/>", "#FF0000", 50)]
    [InlineData("<AcrylicBrush TintColor=\"#80FF0000\"/>", "#FF0000", 50)]
    [InlineData("<SolidColorBrush Color=\"#1c1c1c\"/>", "#1C1C1C", null)]
    [InlineData("<SolidColorBrush Color=\"#363636\" Opacity=\"0.85\"/>", "#363636", 85)]
    [InlineData("<SolidColorBrush Color=\"#363636\" Opacity=\"0.37\"/>", "#363636", 37)]
    [InlineData("<SolidColorBrush Opacity=\"$Missing\"/>", null, null)]
    [InlineData("<SolidColorBrush Opacity=\"2\"/>", null, null)]
    [InlineData("<AcrylicBrush TintLuminosityOpacity=\"0.3\" TintOpacity=\"0.7\"/>", null, 70)]
    [InlineData("<AcrylicBrush TintOpacity=\"0,6\"/>", null, 60)]
    [InlineData("Transparent", null, null)]
    public void A_brush_gives_its_colour_and_opacity(string xaml, string? color, int? opacity)
        => Assert.Equal((color, opacity), WindhawkTaskbar.Brush(xaml));

    [Fact]
    public void The_island_starts_at_the_left_margin_and_sits_on_the_bottom_margin()
    {
        var taskbar = new PxRect(0, 1030, 1920, 1080);

        var slot = WindhawkIsland.Slot(taskbar, BarEdge.Bottom, 320, 24, 252, 44, 8, 3);

        Assert.Equal(new PxRect(8, 1033, 260, 1077), slot);
    }

    [Fact]
    public void The_width_preview_and_the_actual_slot_share_the_limit_at_125_percent()
    {
        var info = WindhawkTaskbar.Read(Island(), null);
        var limit = WindhawkIsland.WidthLimit(1920, info, 8, 120);
        Assert.Equal(286, limit.AvailablePx);
        Assert.Equal(228.8, limit.PreviewWidth(255));
        Assert.Equal(228.8, limit.PreviewWidth(229));
        Assert.Equal(200, limit.PreviewWidth(200));
        Assert.Equal(353, limit.RequiredReserve(255));
        var slot = WindhawkIsland.Slot(new PxRect(0, 1140, 1920, 1200), BarEdge.Bottom,
            353, 24, TaskbarLayout.Scale(255, 120), 50, 10, 5);
        Assert.Equal(319, slot.Width);
    }

    [Theory]
    [InlineData(1920, 96, 8, 288)]
    [InlineData(1920, 144, 16, 272)]
    [InlineData(250, 120, 8, 240)]
    public void The_limit_respects_the_taskbar_width_and_scaled_margin(int width, int dpi, int margin, int expected)
    {
        var info = WindhawkTaskbar.Read(Island(), null);
        var limit = WindhawkIsland.WidthLimit(width, info, margin, dpi);
        Assert.Equal(expected, limit.AvailablePx);
        var slot = WindhawkIsland.Slot(new PxRect(-width, 0, 0, 60), BarEdge.Top,
            info.LeftReservePx, info.SafetyGapPx, 600, 40, TaskbarLayout.Scale(margin, dpi), 0);
        Assert.Equal(expected, slot.Width);
    }

    [Fact]
    public void The_island_never_goes_past_the_reserve_less_the_gap()
    {
        var taskbar = new PxRect(0, 1010, 2560, 1080);

        // 150%: 252 DIP are 378 px, but only 296 px are free and 12 px go to the margin.
        var slot = WindhawkIsland.Slot(taskbar, BarEdge.Bottom, 320, 24, 378, 66, 12, 5);

        Assert.Equal(296, slot.Right);
        Assert.Equal(12, slot.Left);
    }

    [Fact]
    public void The_island_is_measured_from_the_taskbar_of_a_screen_that_does_not_start_at_zero()
    {
        var taskbar = new PxRect(1920, 1030, 3840, 1080);

        var slot = WindhawkIsland.Slot(taskbar, BarEdge.Bottom, 320, 24, 252, 44, 8, 3);

        Assert.Equal(1928, slot.Left);
        Assert.Equal(2180, slot.Right);
    }

    [Fact]
    public void A_taller_island_than_the_taskbar_is_cut_to_it()
    {
        var taskbar = new PxRect(0, 1024, 1920, 1080);

        var slot = WindhawkIsland.Slot(taskbar, BarEdge.Bottom, 320, 24, 252, 200, 8, 3);

        Assert.Equal((1024, 1080), (slot.Top, slot.Bottom));
    }

    [Fact]
    public void On_a_taskbar_at_the_top_the_margin_is_from_the_top()
    {
        var taskbar = new PxRect(0, 0, 1920, 50);

        var slot = WindhawkIsland.Slot(taskbar, BarEdge.Top, 320, 24, 252, 44, 8, 3);

        Assert.Equal((3, 47), (slot.Top, slot.Bottom));
    }

    [Theory]
    [InlineData(100, 24)] // 76 px of reserve, less than the minimum
    [InlineData(320, 300)]
    public void No_room_gives_an_empty_slot(int reserve, int gap)
    {
        var taskbar = new PxRect(0, 1030, 1920, 1080);

        Assert.True(WindhawkIsland.Slot(taskbar, BarEdge.Bottom, reserve, gap, 252, 44, 8, 3).IsEmpty);
    }

    [Fact]
    public void A_vertical_taskbar_has_no_island()
    {
        var taskbar = new PxRect(0, 0, 60, 1080);

        Assert.True(WindhawkIsland.Slot(taskbar, BarEdge.Left, 320, 24, 252, 44, 8, 3).IsEmpty);
        Assert.True(WindhawkIsland.Slot(default, BarEdge.Bottom, 320, 24, 252, 44, 8, 3).IsEmpty);
    }
}
