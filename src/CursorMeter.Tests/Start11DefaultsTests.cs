using Xunit;

namespace CursorMeter.Tests;

public class DemoQuotasTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Two_numbers_set_the_two_pools()
    {
        var quotas = DemoQuotas.Parse("18 60", Now)!;
        Assert.Equal(18, quotas.CursorModelsPercent);
        Assert.Equal(60, quotas.OtherModelsPercent);
        Assert.NotNull(quotas.CycleEnd);
    }

    [Fact]
    public void One_number_sets_both_pools_and_percent_signs_are_ignored()
    {
        var quotas = DemoQuotas.Parse("85%", Now)!;
        Assert.Equal(85, quotas.CursorModelsPercent);
        Assert.Equal(85, quotas.OtherModelsPercent);
    }

    [Fact]
    public void Values_are_kept_between_0_and_100_and_commas_separate()
    {
        var quotas = DemoQuotas.Parse("150,-5\r\n", Now)!;
        Assert.Equal(100, quotas.CursorModelsPercent);
        Assert.Equal(0, quotas.OtherModelsPercent);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1 2 3")]
    public void Anything_else_is_not_a_demo(string? text)
    {
        Assert.Null(DemoQuotas.Parse(text, Now));
    }
}

public class Start11DefaultsTests
{
    [Fact]
    public void A_missing_outline_switch_means_the_outline_is_on()
    {
        // A pristine Start11 3 writes no TaskbarBorder, and draws the outline.
        Assert.True(Start11Defaults.OutlineOn(null));
        Assert.True(Start11Defaults.OutlineOn(true));
    }

    [Fact]
    public void Only_an_explicit_zero_turns_the_outline_off()
    {
        Assert.False(Start11Defaults.OutlineOn(false));
    }

    [Theory]
    [InlineData(100, 1d)]
    [InlineData(125, 1.25d)]
    [InlineData(250, 2.5d)]
    [InlineData(400, 4d)]
    [InlineData(500, 5d)]
    public void Every_thickness_Start11_offers_is_kept(int hundredths, double expected)
    {
        Assert.Equal(expected, Start11Defaults.WidthOf(hundredths));
    }

    [Theory]
    [InlineData(0, 0.5d)]
    [InlineData(9999, 5d)]
    public void A_thickness_outside_what_Start11_offers_is_clamped(int hundredths, double expected)
    {
        Assert.Equal(expected, Start11Defaults.WidthOf(hundredths));
    }

    [Theory]
    [InlineData(25, 25)]
    [InlineData(100, 100)]
    [InlineData(200, 200)]
    [InlineData(5, 25)]
    [InlineData(500, 200)]
    public void The_glass_glow_stays_between_25_and_200_percent(int percent, int expected)
    {
        Assert.Equal(expected, Start11Defaults.GlassStrengthOf(percent));
    }

    [Theory]
    // Measured on Start11 3: a 3 px outline of (45,191,166) at 200% was about (225,250,240) on the top edge and
    // (35,196,162) on the bottom one; Água (0,130,150) at 100% was about (155,207,221) on the top edge.
    [InlineData(45, 191, 166, 200, 0.0, 223, 245, 242)]
    [InlineData(45, 191, 166, 200, 1.0, 54, 194, 170)]
    [InlineData(45, 191, 166, 200, 0.5, 85, 203, 183)]
    [InlineData(0, 130, 150, 100, 0.0, 153, 205, 213)]
    [InlineData(0, 0, 0, 100, 1.0, 8, 8, 8)]
    public void The_glass_outline_lightens_the_chosen_colour_most_on_the_top_edge(
        int r, int g, int b, int percent, double fromTop, int er, int eg, int eb)
    {
        Assert.Equal(((byte)er, (byte)eg, (byte)eb), Start11Defaults.GlassOutline((byte)r, (byte)g, (byte)b, percent, fromTop));
    }

    [Fact]
    public void The_automatic_colour_follows_the_windows_theme()
    {
        Assert.Equal(((byte)0xF8, (byte)0xF8, (byte)0xF8), Start11Defaults.AutomaticBackground(lightTheme: true));
        Assert.Equal(((byte)0x20, (byte)0x20, (byte)0x20), Start11Defaults.AutomaticBackground(lightTheme: false));
    }

    [Theory]
    [InlineData(false, null, 255)]
    [InlineData(false, 102, 255)]
    [InlineData(true, null, 204)]
    [InlineData(true, 102, 102)]
    public void The_transparency_slider_only_counts_when_the_wallpaper_blur_is_off(bool blurOff, int? alpha, int expected)
    {
        Assert.Equal(expected, Start11Defaults.FillAlpha(blurOff, (byte?)alpha));
    }

    [Fact]
    public void The_default_transparency_is_80_percent()
    {
        Assert.Equal(204, Start11Defaults.Alpha);
        Assert.Equal(1.25d, Start11Defaults.Width);
    }

    [Fact]
    public void The_default_outline_is_darker_than_a_light_island_and_lighter_than_a_dark_one()
    {
        var (lr, _, _, la) = Start11Defaults.AutomaticOutline(lightTheme: true);
        var (dr, _, _, da) = Start11Defaults.AutomaticOutline(lightTheme: false);
        Assert.Equal(0, lr);
        Assert.Equal(255, dr);
        Assert.InRange(la, 1, 254);
        Assert.InRange(da, 1, 254);
    }
}
