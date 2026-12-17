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
        Assert.Null(read.DockColor);
        Assert.Null(read.DockOpacity);
    }

    [Fact]
    public void The_dock_look_comes_from_the_styler()
    {
        var read = WindhawkTaskbar.Read(Island(), Styler());

        Assert.Equal("#303A4B", read.DockColor);
        Assert.Equal(85, read.DockOpacity);
        Assert.Equal(12, read.DockRadius);
        Assert.Equal((3, 4), (read.DockTopGap, read.DockBottomGap));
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
