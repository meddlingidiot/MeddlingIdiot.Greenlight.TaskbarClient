using System.Diagnostics;
using System.Runtime.Versioning;
using Avalonia.Controls;
using Avalonia.Platform;

namespace Greenlight.TaskbarClient;

/// <summary>
/// The mascot in the notification area — on the very taskbar he is colouring — and the menu
/// hanging off him: the only part of this toy a person can click.
/// </summary>
/// <remarks>
/// There is no window at all here — the taskbar is the UI — so the tray is not merely the
/// convenient place for the settings, it is the only place. Every setting in
/// <see cref="TaskbarConfig"/> that can be changed while this is running is reachable from here,
/// and each change is written straight back to the file, so the menu and the JSON are always the
/// same settings.
/// </remarks>
[SupportedOSPlatform("windows")]
public sealed class TaskbarTray : IDisposable
{
    private static readonly Uri IconUri = new("avares://Greenlight.TaskbarClient/Assets/MeddlingIdiot.ico");

    private readonly TaskbarConfig _config;
    private readonly TrayIcon _tray;
    private readonly NativeMenuItem _status;
    private readonly NativeMenuItem _running;
    private readonly NativeMenuItem _giveBack;
    private readonly NativeMenuItem _startup;

    public TaskbarTray(TaskbarConfig config)
    {
        _config = config;

        _status = new NativeMenuItem { Header = "Waiting for Greenlight…", IsEnabled = false };

        _running = new NativeMenuItem
        {
            Header = "Greenlight on the taskbar",
            ToggleType = MenuItemToggleType.CheckBox,
            IsChecked = true,
        };
        _running.Click += (_, _) => SetRunning(!IsRunning?.Invoke() ?? true);

        // Greyed out when there is nothing to give back, which is the usual state of it before
        // the first colour arrives and after it has been handed back.
        _giveBack = new NativeMenuItem { Header = "Give me my taskbar colour back" };
        _giveBack.Click += (_, _) => OnGiveItBack?.Invoke();

        // Read from the registry rather than from a setting of ours, every time it is shown: the
        // user can turn this off in Task Manager's Startup tab, and a tick remembering what we
        // last wrote would then be telling them the opposite of the truth.
        _startup = Check("Start with Windows", WindowsStartup.IsEnabled, value => WindowsStartup.Set(value));

        var menu = BuildMenu();

        // The top-level items are not inside a submenu, so nothing else re-ticks them.
        menu.Opening += (_, _) =>
        {
            _startup.IsChecked = WindowsStartup.IsEnabled();
            _giveBack.IsEnabled = HasSomethingToGiveBack?.Invoke() ?? false;
        };

        _tray = new TrayIcon
        {
            Icon = new WindowIcon(AssetLoader.Open(IconUri)),
            ToolTipText = "Greenlight taskbar",
            Menu = menu,
            IsVisible = true,
        };

        // The one thing a left click can mean here. There is no main window to open, and a tray
        // icon that does nothing at all when clicked reads as a hung one.
        _tray.Clicked += (_, _) => SetRunning(!IsRunning?.Invoke() ?? true);

        // Registered with the application, not just created. Up to Avalonia 12.1 a TrayIcon
        // built in code put itself in the notification area on IsVisible alone; from 12.2 one
        // the application does not know about never gets a real icon behind it — no error, the
        // app runs, and the tray is simply empty. Here that is worse than for the other clients:
        // with no window, the tray's Quit is the only clean way out, and so the only way the
        // user's own accent colour is ever handed back.
        TrayIcon.SetIcons(Avalonia.Application.Current!, [_tray]);
    }

    /// <summary>Whether the taskbar is currently following Greenlight.</summary>
    public Func<bool>? IsRunning { get; set; }

    /// <summary>Whether there is a colour of the user's own waiting to be handed back.</summary>
    public Func<bool>? HasSomethingToGiveBack { get; set; }

    /// <summary>Start following Greenlight, or stop and hand the taskbar back.</summary>
    public Action<bool>? OnSetRunning { get; set; }

    /// <summary>A setting changed that wants the taskbar looking at again.</summary>
    public Action? OnConfigChanged { get; set; }

    /// <summary>Re-read the file, for colours changed by hand.</summary>
    public Action? OnReloadConfig { get; set; }

    /// <summary>Hand the colour back now, without stopping.</summary>
    public Action? OnGiveItBack { get; set; }

    public Action? OnQuit { get; set; }

    /// <summary>Say what the taskbar is doing, in the tooltip and at the top of the menu.</summary>
    /// <param name="state">What Greenlight last said.</param>
    /// <param name="showing">Whether the taskbar is actually showing that answer.</param>
    public void ShowState(TaskbarState state, bool showing)
    {
        var running = IsRunning?.Invoke() ?? true;

        _status.Header = state switch
        {
            TaskbarState.Green => "Greenlight: green — all passing",
            TaskbarState.Amber => "Greenlight: yellow — a pull request wants you",
            TaskbarState.Red => "Greenlight: red — a pipeline is broken",
            _ => "Greenlight not running — nothing claimed",
        };

        // Said out loud rather than left to be inferred from a taskbar that has not changed.
        // "Greenlight is red and the taskbar is not" has two possible causes and the user can
        // only do something about one of them.
        if (running && !showing) _status.Header += " (taskbar left alone)";

        _running.IsChecked = running;

        _tray.ToolTipText = running
            ? $"Greenlight taskbar — {Short(state)}"
            : "Greenlight taskbar — off";
    }

    private static string Short(TaskbarState state) => state switch
    {
        TaskbarState.Green => "green",
        TaskbarState.Amber => "yellow",
        TaskbarState.Red => "red",
        _ => "not connected",
    };

    public void Dispose()
    {
        _tray.IsVisible = false;
        _tray.Dispose();
    }

    private void SetRunning(bool running)
    {
        OnSetRunning?.Invoke(running);
        _running.IsChecked = running;
        _tray.ToolTipText = running ? "Greenlight taskbar" : "Greenlight taskbar — off";
    }

    private NativeMenu BuildMenu() =>
    [
        _status,
        new NativeMenuItemSeparator(),
        _running,
        new NativeMenuItemSeparator(),
        Submenu("How long a colour has to hold",
            Settle("Change at once", 0),
            Settle("After 2 seconds", 2),
            Settle("After 10 seconds", 10),
            Settle("After a minute", 60)),
        Check("Grey taskbar when Greenlight is away",
            () => _config.ChangeWhenOff,
            value =>
            {
                _config.ChangeWhenOff = value;
                Persist();
                OnConfigChanged?.Invoke();
            }),
        Check("Put my colour back when this quits",
            () => _config.RestoreOnExit,
            value =>
            {
                _config.RestoreOnExit = value;
                Persist();
            }),
        _startup,
        new NativeMenuItemSeparator(),
        _giveBack,
        new NativeMenuItemSeparator(),
        Item("Edit the colours…", EditConfig),
        Item("Reload the file", () => OnReloadConfig?.Invoke()),
        new NativeMenuItemSeparator(),
        Item("Quit", () => OnQuit?.Invoke()),
    ];

    // ── the settings ──────────────────────────────────────────────────────────
    // Deliberately not here: the four colours. A colour picker per state is four dialogs and a
    // lot of window for a toy with no windows, so the menu's job there is to make the file
    // findable.

    private NativeMenuItem Settle(string header, double seconds) =>
        Choice(header, () => Math.Abs(_config.SettleSeconds - seconds) < 0.001, () =>
        {
            _config.SettleSeconds = seconds;
            Persist();
        });

    // ── Menu plumbing ─────────────────────────────────────────────────────────
    // Each option asks the config what it should look like when the menu opens rather than being
    // ticked once at startup: the file is editable by hand and reloadable from this very menu, so
    // anything remembering its own state would start lying the moment it was.

    private static NativeMenuItem Check(string header, Func<bool> isOn, Action<bool> set)
    {
        var item = new NativeMenuItem
        {
            Header = header,
            ToggleType = MenuItemToggleType.CheckBox,
            IsChecked = isOn(),
        };

        item.Click += (_, _) =>
        {
            set(!isOn());
            item.IsChecked = isOn();
        };

        return item;
    }

    private static NativeMenuItem Item(string header, Action click)
    {
        var item = new NativeMenuItem { Header = header };
        item.Click += (_, _) => click();
        return item;
    }

    private static NativeMenuItem Submenu(string header, params NativeMenuItem[] items)
    {
        var menu = new NativeMenu();
        foreach (var item in items) menu.Add(item);

        void Retick()
        {
            foreach (var item in items)
                if (item.CommandParameter is Func<bool> isChosen)
                    item.IsChecked = isChosen();
        }

        // Twice, because neither moment is reliable on its own: picking an option has to move
        // the tick off the old one straight away, and opening the menu has to account for the
        // file having been edited by hand behind its back.
        foreach (var item in items) item.Click += (_, _) => Retick();
        menu.Opening += (_, _) => Retick();

        return new NativeMenuItem { Header = header, Menu = menu };
    }

    private static NativeMenuItem Choice(string header, Func<bool> isChosen, Action choose)
    {
        var item = new NativeMenuItem
        {
            Header = header,
            ToggleType = MenuItemToggleType.Radio,
            IsChecked = isChosen(),

            // Parked here rather than in a dictionary: the menu owns its items, and a second
            // collection to keep in step with it is a second thing to get wrong.
            CommandParameter = isChosen,
        };

        item.Click += (_, _) => choose();
        return item;
    }

    private void Persist() => _config.Save();

    /// <summary>Open <c>taskbar.json</c> in whatever the machine opens JSON with.</summary>
    private void EditConfig()
    {
        // It is written out on first run, but a deleted file should still open something rather
        // than nothing.
        if (!File.Exists(TaskbarConfig.DefaultPath)) _config.Save();

        try
        {
            Process.Start(new ProcessStartInfo(TaskbarConfig.DefaultPath) { UseShellExecute = true });
        }
        catch
        {
            // No editor associated with .json, or the shell refused. A desk toy does not get to
            // interrupt anyone over it.
        }
    }
}
