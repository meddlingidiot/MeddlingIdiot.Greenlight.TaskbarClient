namespace Greenlight.TaskbarClient;

/// <summary>
/// Every registry value this client touches, exactly as it found them — or as it wants them.
/// <c>null</c> means "not there", and writing a <c>null</c> back deletes the value rather than
/// inventing one.
/// </summary>
/// <remarks>
/// <para>
/// Six values across four keys, and that spread is the reason for this record. The taskbar's
/// colour is not a setting; it is the accent colour, the switch that says "show it on the
/// taskbar", and whether Windows is allowed to pick an accent of its own from the wallpaper.
/// Give back five of those six and the user is left with a taskbar that is almost their own.
/// </para>
/// <para>
/// Kept raw rather than translated into colours. These are put back verbatim, and a value this
/// client does not understand — a palette some other tool wrote, a flag from a future Windows —
/// should survive being borrowed for an afternoon.
/// </para>
/// </remarks>
/// <param name="AccentPalette">The eight shades, 32 bytes, under <c>Explorer\Accent</c>.</param>
/// <param name="AccentColorMenu">The accent colour itself, ABGR, under <c>Explorer\Accent</c>.</param>
/// <param name="StartColorMenu">The Start menu's shade, ABGR, under <c>Explorer\Accent</c>.</param>
/// <param name="DwmAccentColor">DWM's copy of the accent, ABGR, under <c>DWM</c>.</param>
/// <param name="ColorPrevalence">"Show accent colour on Start and taskbar", under <c>Themes\Personalize</c>.</param>
/// <param name="AutoColorization">"Pick an accent colour from my background", under <c>Control Panel\Desktop</c>.</param>
public sealed record AccentSettings(
    byte[]? AccentPalette,
    int? AccentColorMenu,
    int? StartColorMenu,
    int? DwmAccentColor,
    int? ColorPrevalence,
    int? AutoColorization)
{
    /// <summary>What to write for the taskbar to be <paramref name="colour"/>.</summary>
    /// <remarks>
    /// <c>AutoColorization</c> goes off, not merely unchanged. With it on, Windows picks a new
    /// accent from the wallpaper whenever the wallpaper changes — and a machine running the
    /// Greenlight wallpaper client beside this one changes its wallpaper every time the pipeline
    /// does, which would be Windows and this client taking turns at the taskbar.
    /// </remarks>
    public static AccentSettings For(Rgb colour)
    {
        var shades = TaskbarClient.AccentPalette.Shades(colour);
        var accent = shades[TaskbarClient.AccentPalette.AccentSlot].ToAbgr();

        return new AccentSettings(
            TaskbarClient.AccentPalette.Bytes(colour),
            accent,
            shades[TaskbarClient.AccentPalette.StartSlot].ToAbgr(),
            accent,
            ColorPrevalence: 1,
            AutoColorization: 0);
    }

    /// <summary>Whether this is the taskbar showing <paramref name="colour"/>, the way this client paints it.</summary>
    /// <remarks>
    /// Only the palette and the switch. Those two are what the taskbar is actually drawn from,
    /// and the other four are the ones Windows is most likely to have tidied behind our back.
    /// </remarks>
    public bool Shows(Rgb colour) =>
        ColorPrevalence == 1
        && AccentPalette is not null
        && AccentPalette.AsSpan().SequenceEqual(TaskbarClient.AccentPalette.Bytes(colour));

    // A record compares arrays by reference, which would make every snapshot unequal to every
    // other. Only the palette needs the help.
    public bool Equals(AccentSettings? other) =>
        other is not null
        && AccentColorMenu == other.AccentColorMenu
        && StartColorMenu == other.StartColorMenu
        && DwmAccentColor == other.DwmAccentColor
        && ColorPrevalence == other.ColorPrevalence
        && AutoColorization == other.AutoColorization
        && (AccentPalette ?? []).AsSpan().SequenceEqual(other.AccentPalette ?? [])
        && AccentPalette is null == other.AccentPalette is null;

    public override int GetHashCode() =>
        HashCode.Combine(AccentColorMenu, StartColorMenu, DwmAccentColor, ColorPrevalence, AutoColorization, AccentPalette?.Length);
}
