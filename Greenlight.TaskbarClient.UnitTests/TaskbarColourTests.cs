namespace Greenlight.TaskbarClient.UnitTests;

public class TaskbarColourTests
{
    [Theory]
    [InlineData("#1F9A4F", 0x1F, 0x9A, 0x4F)]
    [InlineData("1f9a4f", 0x1F, 0x9A, 0x4F)]
    [InlineData("  #C8372A  ", 0xC8, 0x37, 0x2A)]
    public void Parse_reads_the_ways_people_write_a_colour(string text, byte r, byte g, byte b)
    {
        Assert.Equal(new Rgb(r, g, b), Rgb.Parse(text));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("green")]
    [InlineData("#FFF")]
    [InlineData("#GG0000")]
    [InlineData("#FF000000")]
    public void Parse_is_null_for_anything_that_is_not_a_colour(string? text)
    {
        Assert.Null(Rgb.Parse(text));
    }

    [Fact]
    public void ToAbgr_is_backwards_the_way_the_registry_wants_it()
    {
        // #FFB900 is the Windows gold accent, which the registry stores as FF00B9FF.
        Assert.Equal(unchecked((int)0xFF00B9FF), new Rgb(0xFF, 0xB9, 0x00).ToAbgr());
    }

    [Fact]
    public void The_taskbar_slot_is_exactly_the_colour_asked_for()
    {
        // The whole reason this builds its own palette: slot 5 is what the taskbar is drawn
        // from, and the colour in the file should be the colour on the taskbar.
        var colour = new Rgb(0x1F, 0x9A, 0x4F);
        var bytes = AccentPalette.Bytes(colour);

        var slot = AccentPalette.TaskbarSlot * 4;
        Assert.Equal([0x1F, 0x9A, 0x4F, 0x00], bytes[slot..(slot + 4)]);
    }

    [Fact]
    public void The_palette_is_32_bytes_lightest_first()
    {
        var shades = AccentPalette.Shades(new Rgb(0xC8, 0x37, 0x2A));

        Assert.Equal(32, AccentPalette.Bytes(new Rgb(0xC8, 0x37, 0x2A)).Length);
        Assert.Equal(8, shades.Length);

        var brightness = shades.Select(s => s.R + s.G + s.B).ToArray();
        Assert.Equal(brightness.OrderByDescending(b => b), brightness);
    }

    [Fact]
    public void Every_fourth_palette_byte_is_zero()
    {
        // RGB and a zero, not the ABGR the neighbouring DWORDs use — getting the two layouts
        // mixed up is a blue taskbar when red was asked for.
        var bytes = AccentPalette.Bytes(new Rgb(0xFF, 0xFF, 0xFF));

        for (var i = 3; i < bytes.Length; i += 4) Assert.Equal(0, bytes[i]);
    }

    [Fact]
    public void For_turns_the_taskbar_switch_on_and_Windows_own_picking_off()
    {
        var settings = AccentSettings.For(new Rgb(0x1F, 0x9A, 0x4F));

        Assert.Equal(1, settings.ColorPrevalence);
        Assert.Equal(0, settings.AutoColorization);
        Assert.Equal(settings.AccentColorMenu, settings.DwmAccentColor);
    }

    [Fact]
    public void Shows_recognises_its_own_colour_and_nobody_else_s()
    {
        var green = new Rgb(0x1F, 0x9A, 0x4F);
        var painted = AccentSettings.For(green);

        Assert.True(painted.Shows(green));
        Assert.False(painted.Shows(new Rgb(0xC8, 0x37, 0x2A)));

        // The same palette with the taskbar switch off is the user's accent, not our taskbar.
        Assert.False((painted with { ColorPrevalence = 0 }).Shows(green));
    }

    [Fact]
    public void Settings_compare_their_palettes_by_content()
    {
        var a = AccentSettings.For(new Rgb(1, 2, 3));
        var b = AccentSettings.For(new Rgb(1, 2, 3));

        Assert.NotSame(a.AccentPalette, b.AccentPalette);
        Assert.Equal(a, b);
        Assert.NotEqual(a, AccentSettings.For(new Rgb(1, 2, 4)));
    }
}
