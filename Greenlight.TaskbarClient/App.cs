using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Greenlight.Sdk;
using Greenlight.Sdk.Protocol;

namespace Greenlight.TaskbarClient;

/// <summary>
/// The whole of the Greenlight integration, which is the point of the sample: attach, translate
/// the colour, and never care whether Greenlight is actually there.
/// </summary>
/// <remarks>
/// <para>
/// The tray icon and the registry that colours the taskbar are ordinary Windows and have nothing
/// to do with Greenlight — the integration is still the twenty-odd lines in
/// <see cref="StartWatchingGreenlight"/>.
/// </para>
/// <para>
/// One thing this client deliberately does not use: <see cref="GreenlightSnapshot.IsBuilding"/>.
/// The other clients draw a small thing in a corner and can afford to breathe or bubble while a
/// build runs. The taskbar runs along the bottom of every screen, and one that changed every
/// time somebody pushed would be a flicker at the edge of your eye all day.
/// </para>
/// </remarks>
[SupportedOSPlatform("windows")]
public sealed class App : Application
{
    private GreenlightClient? _greenlight;
    private TaskbarTray? _tray;
    private TaskbarConfig _config = new();
    private TaskbarAccent? _taskbar;
    private DispatcherTimer? _settling;

    /// <summary>
    /// The last thing Greenlight said. Held here rather than only on the taskbar because the
    /// taskbar comes and goes — switched off, handed back, reloaded — and a taskbar that came back
    /// green after a restart would be the toy lying.
    /// </summary>
    private TaskbarState _state = TaskbarState.Off;

    private bool _running = true;

    /// <summary>Whether the taskbar is actually showing the answer. What the tray reports.</summary>
    private bool _showing;

    public override void Initialize() => Styles.Add(new FluentTheme());

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // There is no window in this app at all — the taskbar is the window. On the default
            // setting Avalonia would shut down the moment it noticed.
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            _config = TaskbarConfig.Load();

            // If Windows is set to start this, make sure it is still pointed at the right
            // executable. An update moves the versioned copy out from under an older
            // registration, and the symptom is the taskbar silently not following Greenlight one
            // morning — weeks after anybody touched the setting.
            WindowsStartup.Refresh();

            _taskbar = new TaskbarAccent(TaskbarConfig.HomeDirectory, AccentNative.Read, AccentNative.Write);

            _tray = new TaskbarTray(_config)
            {
                IsRunning = () => _running,
                HasSomethingToGiveBack = () => _taskbar?.HasSomethingToGiveBack ?? false,
                OnSetRunning = SetRunning,
                OnConfigChanged = () => Settle(now: true),
                OnReloadConfig = ReloadConfig,
                OnGiveItBack = GiveItBack,
                OnQuit = () => desktop.Shutdown(),
            };

            Settle(now: true);
            StartWatchingGreenlight();

            desktop.Exit += async (_, _) =>
            {
                // Before the tray goes, and before the SDK: this is the only promise this client
                // makes about something the user owns, and an exit path that skipped it because
                // a pipe was slow to close would be the one bug worth caring about here.
                if (_config.RestoreOnExit) _taskbar?.GiveItBack();

                _tray?.Dispose();
                if (_greenlight is not null) await _greenlight.DisposeAsync();
            };
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void StartWatchingGreenlight()
    {
        _greenlight = new GreenlightClient();

        // Both of these arrive on a background thread — the SDK says so, loudly, and this is what
        // it means in practice. Writing the registry from the pipe's thread would be racing the
        // settle timer on the UI thread.
        _greenlight.Changed += (_, e) => Apply(Translate(e.Snapshot.Status));
        _greenlight.AvailabilityChanged += (_, e) =>
        {
            // Anything other than Connected means we have nothing to show, and going grey is
            // more honest than leaving a green taskbar up on stale data.
            if (e.Availability != GreenlightAvailability.Connected) Apply(TaskbarState.Off);
        };

        // Deliberately not awaited and deliberately not guarded: StartAsync returns as soon as the
        // background loop is running, and an absent Greenlight is not an error. The taskbar sits
        // grey until one turns up, then takes its colour on its own.
        _ = _greenlight.StartAsync();
    }

    private static TaskbarState Translate(GreenlightStatus status) => status switch
    {
        GreenlightStatus.Green => TaskbarState.Green,
        GreenlightStatus.Yellow => TaskbarState.Amber,
        GreenlightStatus.Red => TaskbarState.Red,
        _ => TaskbarState.Off,
    };

    private void Apply(TaskbarState state) =>
        Dispatcher.UIThread.Post(() =>
        {
            if (_state == state) return;

            _state = state;
            Settle(now: false);
        });

    /// <summary>
    /// Wait for the colour to hold, then paint it. A setting changed from the menu goes up at
    /// once — the user is looking at the menu and has just asked for it.
    /// </summary>
    private void Settle(bool now, bool force = false)
    {
        _settling?.Stop();
        _settling = null;

        var wait = now ? 0 : _config.SettleSeconds;

        if (wait <= 0)
        {
            Paint(force);
            return;
        }

        _settling = new DispatcherTimer { Interval = TimeSpan.FromSeconds(wait) };
        _settling.Tick += (_, _) =>
        {
            _settling?.Stop();
            _settling = null;
            Paint(force);
        };
        _settling.Start();

        // The menu says what Greenlight is saying straight away, even while the taskbar is still
        // catching up — but it does not guess at the second half of that. Whether the taskbar is
        // showing the answer stays whatever it last actually was until Paint finds out.
        _tray?.ShowState(_state, _showing);
    }

    /// <summary>Put the colour for the current state on the taskbar, if it is wanted.</summary>
    private void Paint(bool force = false)
    {
        if (!_running || _taskbar is null) return;

        if (_state == TaskbarState.Off && !_config.ChangeWhenOff)
        {
            // Not grey, so the user's own colour — not whichever of ours it last happened to be.
            // A green taskbar with no Greenlight behind it is the one answer this must never give.
            _taskbar.GiveItBack();
            _showing = false;
        }
        else
        {
            // False when the user's colour could not be written down first, and the honest thing
            // to do with a setting you cannot give back is not to borrow it.
            _showing = _taskbar.Paint(_config.ColourFor(_state), _config.AllColours(), force);
        }

        _tray?.ShowState(_state, _showing);
    }

    private void SetRunning(bool running)
    {
        _running = running;

        if (running)
        {
            Settle(now: true);
            return;
        }

        _settling?.Stop();
        _settling = null;

        // Switched off means switched off — not "stops updating and keeps whichever colour it
        // happened to be on". The other clients take their window away; this one has to hand
        // back what it borrowed to do the same thing.
        GiveItBack();
    }

    private void GiveItBack()
    {
        _taskbar?.GiveItBack();
        _showing = false;
        _tray?.ShowState(_state, showing: false);
    }

    /// <summary>Re-read the file, for colours changed by hand while this was running.</summary>
    private void ReloadConfig()
    {
        _config.CopyFrom(TaskbarConfig.Load());

        // Forced: the usual reason somebody reloads is that the taskbar is not the colour they
        // expected, and that is as likely to be Settings having changed the accent behind our
        // back as it is the file.
        Settle(now: true, force: true);
    }
}
