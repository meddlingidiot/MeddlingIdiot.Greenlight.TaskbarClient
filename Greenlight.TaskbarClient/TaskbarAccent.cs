using System.Text.Json;

namespace Greenlight.TaskbarClient;

/// <summary>
/// The taskbar's colour: what it was before this started, what it is now, and putting the first
/// back.
/// </summary>
/// <remarks>
/// <para>
/// Like the wallpaper client, this one changes something the user owns — and more of it than it
/// looks, because the taskbar's colour is the accent colour, and the accent colour is also the
/// highlight in Settings, the Start button's glow, and every app that draws in it. So it borrows
/// it the same careful way: write down everything that was there before touching anything, and
/// hand it all back on the way out.
/// </para>
/// <para>
/// The note goes on the disk rather than into a field, because the case that matters is the one
/// where this process never gets to run its exit: a crash, a hard reboot, a task manager. The
/// next start finds the note still there, leaves it alone, and can still give back the right
/// colour — rather than noting down our own red as "what the user had" and cheerfully restoring
/// that.
/// </para>
/// </remarks>
public sealed class TaskbarAccent
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    private readonly string _home;
    private readonly string _notePath;
    private readonly Func<AccentSettings> _read;
    private readonly Func<AccentSettings, bool> _write;

    /// <summary>
    /// The colour this last painted. Kept so an unchanged colour is not a registry write and a
    /// broadcast to every window on the machine: Greenlight re-sends its snapshot on every poll,
    /// and the answer is usually the same one.
    /// </summary>
    private Rgb? _painted;

    /// <param name="home">Where the note goes.</param>
    /// <param name="read">How to read the registry. A parameter so this can be tested.</param>
    /// <param name="write">
    /// How to write it. A parameter for the same reason, and not an optional nicety: the
    /// alternative is a test suite that turns the taskbar of whoever runs it red, which is
    /// exactly the accident this class exists to prevent.
    /// </param>
    public TaskbarAccent(string home, Func<AccentSettings> read, Func<AccentSettings, bool> write)
    {
        _home = home;
        _notePath = Path.Combine(home, "borrowed.json");
        _read = read;
        _write = write;
    }

    /// <summary>Whether there is a taskbar colour of the user's own waiting to be given back.</summary>
    public bool HasSomethingToGiveBack => Read() is not null;

    /// <summary>Write down what the taskbar is showing, if it has not already been written down.</summary>
    /// <param name="ours">The four colours this client paints, to recognise a taskbar it left behind.</param>
    /// <returns>
    /// Whether it is safe to start painting. <c>false</c> means the user's colour could not be
    /// put somewhere it can be got back from, and the honest thing to do with a setting you
    /// cannot give back is not to borrow it.
    /// </returns>
    public bool RememberTheirs(IEnumerable<Rgb> ours)
    {
        // An existing note is from a run that never got to give it back. It is the older and
        // therefore the truer answer, and overwriting it now would replace the user's colour
        // with one of ours in the only record that still has it.
        if (Read() is not null) return true;

        var current = _read();

        // Already showing one of ours — a crash whose note was lost. There is nothing of theirs
        // left to write down, and writing down ours would be worse than nothing: "give it back"
        // would then paint it red and call it done.
        if (ours.Any(current.Shows)) return true;

        return Write(current);
    }

    /// <summary>
    /// Paint the taskbar, writing down the user's own colour first if it has not been. Says
    /// whether the taskbar is now showing <paramref name="colour"/>.
    /// </summary>
    /// <param name="colour">The colour.</param>
    /// <param name="ours">The four colours this client paints — see <see cref="RememberTheirs"/>.</param>
    /// <param name="force">
    /// Paint it even if nothing here has changed — for a reload, where the user may have been in
    /// Settings changing the accent behind this client's back.
    /// </param>
    /// <remarks>
    /// The note is written here rather than once at startup, because the taskbar is handed back
    /// in the middle of a run too — switched off, "give it back", Greenlight going away with the
    /// grey turned off — and each borrow after that is a fresh one of whatever the user has now.
    /// </remarks>
    public bool Paint(Rgb colour, IEnumerable<Rgb> ours, bool force = false)
    {
        if (colour == _painted && !force) return true;

        if (!RememberTheirs(ours)) return false;

        if (!_write(AccentSettings.For(colour)))
        {
            // Some of it went in, so what is on the taskbar is anybody's guess. Forgetting what
            // was painted means the next snapshot tries again rather than trusting a half-write.
            _painted = null;
            return false;
        }

        _painted = colour;
        return true;
    }

    /// <summary>
    /// Put the user's own colour back and tear up the note. Says whether there was anything to
    /// put back.
    /// </summary>
    public bool GiveItBack()
    {
        var note = Read();
        if (note is null) return false;

        _write(note);

        // Torn up whether or not the registry took all of it. A note that cannot be honoured —
        // a policy that has since locked the key — is not worth offering again at every start
        // for ever, and half of it will have gone back.
        _painted = null;
        Forget();
        return true;
    }

    private AccentSettings? Read()
    {
        try
        {
            if (!File.Exists(_notePath)) return null;
            return JsonSerializer.Deserialize<AccentSettings>(File.ReadAllText(_notePath), Json);
        }
        catch
        {
            return null;
        }
    }

    private bool Write(AccentSettings note)
    {
        try
        {
            Directory.CreateDirectory(_home);
            File.WriteAllText(_notePath, JsonSerializer.Serialize(note, Json));
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void Forget()
    {
        try
        {
            File.Delete(_notePath);
        }
        catch
        {
            // It will be read again next start, and giving the same colour back twice is
            // harmless.
        }
    }
}
