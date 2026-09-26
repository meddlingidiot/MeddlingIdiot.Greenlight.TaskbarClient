using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace Greenlight.TaskbarClient;

/// <summary>
/// The accent colour in the registry, and the one broadcast that makes the shell look at it
/// again.
/// </summary>
/// <remarks>
/// <para>
/// There is no documented API for the taskbar's colour. There is the accent colour — the one on
/// Settings' Colours page — and a switch that says "show it on Start and the taskbar". Both live
/// in the registry, and Explorer rereads them when it is sent <c>WM_SETTINGCHANGE</c> with
/// <c>"ImmersiveColorSet"</c>: the same message the Settings app sends when you pick a colour.
/// Tried on Windows 11 25H2, the taskbar changes within a second and nothing needs restarting.
/// </para>
/// <para>
/// Deliberately not the ways around that. <c>uxtheme</c>'s <c>SetUserColorPreference</c> is
/// undocumented and exported only by ordinal, which moves between builds; and painting the
/// taskbar window itself means injecting into Explorer, which is how TranslucentTB has to do it
/// on Windows 11 and is a lot of blast radius for a status light.
/// </para>
/// </remarks>
[SupportedOSPlatform("windows")]
internal static class AccentNative
{
    private const string AccentKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent";
    private const string DwmKey = @"Software\Microsoft\Windows\DWM";
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string DesktopKey = @"Control Panel\Desktop";

    private const uint SettingChange = 0x001A;
    private static readonly IntPtr Broadcast = new(0xFFFF);

    /// <summary>Skip windows that are hung, rather than waiting on them.</summary>
    private const uint AbortIfHung = 0x0002;

    [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SendMessageTimeout(
        IntPtr window, uint message, IntPtr wParam, string lParam, uint flags, uint timeout, out IntPtr result);

    /// <summary>Every value this client touches, as it stands.</summary>
    public static AccentSettings Read()
    {
        return new AccentSettings(
            Get(AccentKey, "AccentPalette") as byte[],
            Number(Get(AccentKey, "AccentColorMenu")),
            Number(Get(AccentKey, "StartColorMenu")),
            Number(Get(DwmKey, "AccentColor")),
            Number(Get(PersonalizeKey, "ColorPrevalence")),
            Number(Get(DesktopKey, "AutoColorization")));
    }

    /// <summary>
    /// A <c>DWORD</c>, or a number some tool wrote as a string. Anything read as <c>null</c> here
    /// is deleted when it is given back, so a value that is merely the wrong type must not be
    /// mistaken for one that is not there.
    /// </summary>
    private static int? Number(object? value) => value switch
    {
        int number => number,
        string text when int.TryParse(text, out var number) => number,
        _ => null,
    };

    /// <summary>Write every value, then tell the shell. Says whether the registry took all of it.</summary>
    /// <remarks>
    /// The broadcast is synchronous, and that matters on the way out: this is called from the
    /// exit handler to give the user's colour back, and a broadcast left for a background thread
    /// would die with the process — the registry saying gold, and the taskbar still red until
    /// something else happened to nudge it.
    /// </remarks>
    public static bool Write(AccentSettings settings)
    {
        var ok = true;

        ok &= Set(AccentKey, "AccentPalette", settings.AccentPalette, RegistryValueKind.Binary);
        ok &= Set(AccentKey, "AccentColorMenu", settings.AccentColorMenu, RegistryValueKind.DWord);
        ok &= Set(AccentKey, "StartColorMenu", settings.StartColorMenu, RegistryValueKind.DWord);
        ok &= Set(DwmKey, "AccentColor", settings.DwmAccentColor, RegistryValueKind.DWord);
        ok &= Set(DesktopKey, "AutoColorization", settings.AutoColorization, RegistryValueKind.DWord);

        // The switch last. Turned on before the palette arrives, the taskbar would spend a
        // moment in whatever accent was there before — usually the user's own, which is the one
        // colour guaranteed not to mean anything here.
        ok &= Set(PersonalizeKey, "ColorPrevalence", settings.ColorPrevalence, RegistryValueKind.DWord);

        try
        {
            // Every top-level window, a quarter of a second each at most. The shell answers in a
            // few milliseconds; the timeout is for the one app that has stopped pumping messages.
            SendMessageTimeout(Broadcast, SettingChange, IntPtr.Zero, "ImmersiveColorSet", AbortIfHung, 250, out _);
        }
        catch
        {
            // The registry is right, and the next setting change anywhere will pick it up.
        }

        return ok;
    }

    private static object? Get(string keyPath, string name)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(keyPath);
            return key?.GetValue(name);
        }
        catch
        {
            return null;
        }
    }

    private static bool Set(string keyPath, string name, object? value, RegistryValueKind kind)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(keyPath, writable: true);

            // Not there before means not there after. Writing a zero instead would be a value
            // the user never had, and one some future Windows might read differently from
            // "absent".
            if (value is null) key.DeleteValue(name, throwOnMissingValue: false);
            else key.SetValue(name, value, kind);

            return true;
        }
        catch
        {
            return false;
        }
    }
}
