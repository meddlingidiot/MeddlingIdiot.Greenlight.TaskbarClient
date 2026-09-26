using System.Globalization;

namespace Greenlight.TaskbarClient;

/// <summary>A colour, as the three bytes Windows actually stores.</summary>
public readonly record struct Rgb(byte R, byte G, byte B)
{
    /// <summary>
    /// Read <c>#RRGGBB</c> or <c>RRGGBB</c>, the way people write colours by hand. Anything else
    /// is <c>null</c>, so a typo in the file costs that one colour and not a crash.
    /// </summary>
    public static Rgb? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        var hex = text.Trim().TrimStart('#');
        if (hex.Length != 6) return null;

        return uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var value)
            ? new Rgb((byte)(value >> 16), (byte)(value >> 8), (byte)value)
            : null;
    }

    public override string ToString() => $"#{R:X2}{G:X2}{B:X2}";

    /// <summary>
    /// The colour as a registry <c>DWORD</c>: <c>0xAABBGGRR</c>, fully opaque. Backwards from
    /// the way anybody writes it, because that is how <c>COLORREF</c> has always been laid out.
    /// </summary>
    public int ToAbgr() => unchecked((int)(0xFF000000u | (uint)B << 16 | (uint)G << 8 | R));

    /// <summary>Part of the way to white. <paramref name="amount"/> 0 is this colour, 1 is white.</summary>
    public Rgb Lighten(double amount) => new(Mix(R, 255, amount), Mix(G, 255, amount), Mix(B, 255, amount));

    /// <summary>Part of the way to black. <paramref name="amount"/> 0 is this colour, 1 is black.</summary>
    public Rgb Darken(double amount) => new(Mix(R, 0, amount), Mix(G, 0, amount), Mix(B, 0, amount));

    private static byte Mix(byte from, byte to, double amount) =>
        (byte)Math.Round(from + (to - from) * Math.Clamp(amount, 0, 1));
}

/// <summary>
/// The eight shades Windows keeps for an accent colour, built around the one this client wants
/// the taskbar to be.
/// </summary>
/// <remarks>
/// <para>
/// Windows does not store "the accent colour" once. It stores <c>AccentPalette</c> — eight
/// shades, lightest first, four bytes each — and each part of the shell reads its own slot. The
/// taskbar reads slot 5, which in a palette Windows built itself is two steps darker than the
/// colour picked in Settings. That was found by painting every slot a different colour and
/// looking at the taskbar, and it is why this builds its own palette rather than handing
/// Windows the colour and letting it work out the rest: the colour in the file is the colour on
/// the taskbar, not two shades darker than it.
/// </para>
/// <para>
/// The slots either side are still filled in with something sensible, because the rest of the
/// shell reads them — the Start menu, and anything that draws in the accent colour. They are
/// all the same hue, so the machine looks tinted rather than broken.
/// </para>
/// </remarks>
public static class AccentPalette
{
    /// <summary>The slot the taskbar is painted from.</summary>
    public const int TaskbarSlot = 5;

    /// <summary>The slot Windows treats as "the" accent colour, and writes to <c>AccentColorMenu</c>.</summary>
    public const int AccentSlot = 3;

    /// <summary>The slot Windows writes to <c>StartColorMenu</c>.</summary>
    public const int StartSlot = 4;

    /// <summary>The eight shades, lightest first, with <paramref name="taskbar"/> in the taskbar's slot.</summary>
    public static Rgb[] Shades(Rgb taskbar) =>
    [
        taskbar.Lighten(0.75),
        taskbar.Lighten(0.55),
        taskbar.Lighten(0.35),
        taskbar.Lighten(0.15),
        taskbar,
        taskbar,
        taskbar.Darken(0.35),
        taskbar.Darken(0.6),
    ];

    /// <summary>The shades as the 32 bytes Windows keeps under <c>AccentPalette</c>.</summary>
    /// <remarks>Red, green, blue and a zero, per slot — not the ABGR the neighbouring <c>DWORD</c>s use.</remarks>
    public static byte[] Bytes(Rgb taskbar)
    {
        var shades = Shades(taskbar);
        var bytes = new byte[shades.Length * 4];

        for (var i = 0; i < shades.Length; i++)
        {
            bytes[i * 4] = shades[i].R;
            bytes[i * 4 + 1] = shades[i].G;
            bytes[i * 4 + 2] = shades[i].B;
        }

        return bytes;
    }
}
