using System.Text.Json;

namespace Greenlight.TaskbarClient;

/// <summary>What the taskbar is showing. One of these per thing Greenlight can say.</summary>
/// <remarks>
/// Four, and no more. Greenlight also says whether a build is running, and this client
/// deliberately ignores it: the taskbar is along the bottom of every screen all day, and one
/// that changed every time somebody pushed would be a flash in the corner of your eye several
/// times an hour — which is not a status light, it is a distraction.
/// </remarks>
public enum TaskbarState
{
    /// <summary>No Greenlight to ask. The grey taskbar, or the taskbar left alone — see <see cref="TaskbarConfig.ChangeWhenOff"/>.</summary>
    Off,
    Green,
    Amber,
    Red,
}

/// <summary>
/// The four colours and how they are shown, read from a JSON file the user can edit. Written out
/// with the defaults the first time it is missing, so "how do I use my own colours" has an
/// answer that does not involve rebuilding anything.
/// </summary>
public sealed class TaskbarConfig
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    // ── the colours ───────────────────────────────────────────────────────────
    // Deeper than the Greenlight brand colours the other clients draw with, on purpose. The
    // taskbar is a surface with white icons and a white clock on it, and #4BFF86 behind white
    // text is a status light nobody can read the time off. These still read unmistakably as
    // green, amber, red and grey from across the room.

    public const string DefaultOff = "#5E646D";
    public const string DefaultGreen = "#1F9A4F";
    public const string DefaultAmber = "#C98A0C";
    public const string DefaultRed = "#C8372A";

    /// <summary>Everything this client keeps: the file, and the note of what was there before.</summary>
    public static string HomeDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Greenlight.Taskbar");

    public static string DefaultPath { get; } = Path.Combine(HomeDirectory, "taskbar.json");

    /// <summary>The taskbar with no Greenlight to ask.</summary>
    public string WhenOff { get; set; } = DefaultOff;

    /// <summary>Everything passing.</summary>
    public string WhenGreen { get; set; } = DefaultGreen;

    /// <summary>A pull request waiting on you.</summary>
    public string WhenAmber { get; set; } = DefaultAmber;

    /// <summary>A broken pipeline.</summary>
    public string WhenRed { get; set; } = DefaultRed;

    /// <summary>Turn the taskbar grey when Greenlight is away, rather than leaving it alone.</summary>
    /// <remarks>
    /// On by default. With it off, "Greenlight has stopped" and "this has stopped" look
    /// identical — the taskbar simply keeps whatever colour it was last told, for ever, and the
    /// difference is exactly the thing a status light exists to show.
    /// </remarks>
    public bool ChangeWhenOff { get; set; } = true;

    /// <summary>How long a new colour has to hold before the taskbar changes, in seconds.</summary>
    /// <remarks>
    /// Greenlight can go green-amber-green inside a few seconds when a run finishes and the next
    /// one queues, and a taskbar blinking through three colours to end up where it started is
    /// worse than one that took two seconds to tell you the truth.
    /// </remarks>
    public double SettleSeconds { get; set; } = 2;

    /// <summary>
    /// Put the user's own taskbar colour back when this quits. On by default, and the reason it
    /// is a setting at all is the person who wants whatever colour it last showed to stay.
    /// </summary>
    public bool RestoreOnExit { get; set; } = true;

    /// <summary>
    /// The colour for a state: the one in the file if it reads as a colour, and the default for
    /// that state if it does not.
    /// </summary>
    /// <remarks>
    /// Falls back rather than giving up. Somebody who mistyped one of four colours should lose
    /// that one colour, not the whole toy — and a taskbar that has quietly stopped changing looks
    /// exactly like a pipeline that has not changed.
    /// </remarks>
    public Rgb ColourFor(TaskbarState state)
    {
        var (chosen, fallback) = state switch
        {
            TaskbarState.Green => (WhenGreen, DefaultGreen),
            TaskbarState.Amber => (WhenAmber, DefaultAmber),
            TaskbarState.Red => (WhenRed, DefaultRed),
            _ => (WhenOff, DefaultOff),
        };

        return Rgb.Parse(chosen) ?? Rgb.Parse(fallback)!.Value;
    }

    /// <summary>All four colours as they would be painted. What "is that one of ours?" checks against.</summary>
    public IEnumerable<Rgb> AllColours() =>
        [ColourFor(TaskbarState.Off), ColourFor(TaskbarState.Green), ColourFor(TaskbarState.Amber), ColourFor(TaskbarState.Red)];

    /// <summary>
    /// Load the file, writing the defaults out first if it is not there. A file that cannot be
    /// read or parsed falls back to the defaults rather than refusing to start: this is a desk
    /// toy, and a stray comma should not cost you the whole thing.
    /// </summary>
    public static TaskbarConfig Load(string? path = null)
    {
        var file = path ?? DefaultPath;

        try
        {
            if (!File.Exists(file))
            {
                var fresh = new TaskbarConfig();
                fresh.Save(file);
                return fresh;
            }

            var loaded = JsonSerializer.Deserialize<TaskbarConfig>(File.ReadAllText(file), Json);
            if (loaded is null) return new TaskbarConfig();

            // A hand edit that deleted a line deserializes it as null. ColourFor would cope, but
            // the file written back from the menu would then say null rather than the colour
            // actually in use.
            loaded.WhenOff ??= DefaultOff;
            loaded.WhenGreen ??= DefaultGreen;
            loaded.WhenAmber ??= DefaultAmber;
            loaded.WhenRed ??= DefaultRed;

            // Clamped on the way in. A settle of 90000 should give you a slow taskbar rather than
            // one that never changes again and no way to tell why.
            loaded.SettleSeconds = Math.Clamp(loaded.SettleSeconds, 0, 60);

            return loaded;
        }
        catch
        {
            return new TaskbarConfig();
        }
    }

    public void Save(string? path = null)
    {
        var file = path ?? DefaultPath;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, JsonSerializer.Serialize(this, Json));
        }
        catch
        {
            // A toy that cannot write its config still runs perfectly well on the defaults.
        }
    }

    /// <summary>Take on everything from a freshly-read file, in place.</summary>
    /// <remarks>
    /// Copied into this instance rather than swapping it for the new one: the tray is holding
    /// this object, and it is the tray's menu that has to keep agreeing with the file.
    /// </remarks>
    public void CopyFrom(TaskbarConfig other)
    {
        WhenOff = other.WhenOff;
        WhenGreen = other.WhenGreen;
        WhenAmber = other.WhenAmber;
        WhenRed = other.WhenRed;
        ChangeWhenOff = other.ChangeWhenOff;
        SettleSeconds = other.SettleSeconds;
        RestoreOnExit = other.RestoreOnExit;
    }
}
