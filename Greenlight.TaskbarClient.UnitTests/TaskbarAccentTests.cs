namespace Greenlight.TaskbarClient.UnitTests;

/// <summary>
/// The borrowing and the giving back, against a fake registry. Every test hands
/// <see cref="TaskbarAccent"/> a pretend one that records what it was told and tells Windows
/// nothing — the real one would turn the taskbar of whoever ran the suite red.
/// </summary>
public sealed class TaskbarAccentTests : IDisposable
{
    private static readonly Rgb Green = new(0x1F, 0x9A, 0x4F);
    private static readonly Rgb Red = new(0xC8, 0x37, 0x2A);
    private static readonly Rgb[] Ours = [Green, Red];

    /// <summary>A user with a gold accent who has never had it on the taskbar.</summary>
    private static readonly AccentSettings Theirs = new(
        [0xFF, 0xE8, 0x45, 0, 0xFF, 0xD5, 0x2A, 0, 0xFF, 0xC2, 0x0D, 0, 0xFF, 0xB9, 0, 0,
         0xE1, 0x9D, 0, 0, 0x9B, 0x5D, 0, 0, 0x5C, 0x21, 0, 0, 0, 0xB2, 0x94, 0],
        unchecked((int)0xFF00B9FF),
        unchecked((int)0xFF009DE1),
        unchecked((int)0xFF00B9FF),
        ColorPrevalence: 0,
        AutoColorization: null);

    private readonly string _home = Path.Combine(Path.GetTempPath(), "Greenlight.Taskbar.Tests", Guid.NewGuid().ToString("N"));

    private AccentSettings _registry = Theirs;
    private readonly List<AccentSettings> _writes = [];
    private bool _writable = true;

    private TaskbarAccent Taskbar() => new(_home, () => _registry, settings =>
    {
        _writes.Add(settings);
        if (_writable) _registry = settings;
        return _writable;
    });

    public void Dispose()
    {
        try { Directory.Delete(_home, recursive: true); } catch { /* temp */ }
    }

    [Fact]
    public void Painting_writes_down_theirs_first_and_gives_exactly_that_back()
    {
        var taskbar = Taskbar();

        Assert.True(taskbar.Paint(Green, Ours));
        Assert.True(_registry.Shows(Green));
        Assert.True(taskbar.HasSomethingToGiveBack);

        Assert.True(taskbar.GiveItBack());
        Assert.Equal(Theirs, _registry);
        Assert.False(taskbar.HasSomethingToGiveBack);
    }

    [Fact]
    public void A_value_they_never_had_is_given_back_as_not_there()
    {
        var taskbar = Taskbar();
        taskbar.Paint(Green, Ours);

        // Painting turned AutoColorization off; theirs had none at all, and that is what they
        // get back — not a zero they never had.
        Assert.Equal(0, _registry.AutoColorization);
        taskbar.GiveItBack();
        Assert.Null(_registry.AutoColorization);
    }

    [Fact]
    public void The_same_colour_twice_is_one_write()
    {
        var taskbar = Taskbar();

        taskbar.Paint(Green, Ours);
        taskbar.Paint(Green, Ours);

        Assert.Single(_writes);
    }

    [Fact]
    public void Forced_paints_the_same_colour_again()
    {
        var taskbar = Taskbar();

        taskbar.Paint(Green, Ours);
        taskbar.Paint(Green, Ours, force: true);

        Assert.Equal(2, _writes.Count);
    }

    [Fact]
    public void A_second_colour_does_not_overwrite_the_note()
    {
        var taskbar = Taskbar();

        taskbar.Paint(Green, Ours);
        taskbar.Paint(Red, Ours);
        taskbar.GiveItBack();

        Assert.Equal(Theirs, _registry);
    }

    [Fact]
    public void A_note_left_by_a_crash_survives_the_next_start()
    {
        Taskbar().Paint(Red, Ours);

        // A new process: nothing in memory, the taskbar still red, the note still on the disk.
        var restarted = Taskbar();
        restarted.Paint(Green, Ours);
        restarted.GiveItBack();

        Assert.Equal(Theirs, _registry);
    }

    [Fact]
    public void A_taskbar_already_showing_ours_is_not_noted_as_theirs()
    {
        // A crash whose note was lost. Writing down our red as "what they had" would make
        // giving it back paint it red.
        _registry = AccentSettings.For(Red);

        var taskbar = Taskbar();
        Assert.True(taskbar.Paint(Green, Ours));

        Assert.False(taskbar.HasSomethingToGiveBack);
        Assert.False(taskbar.GiveItBack());
    }

    [Fact]
    public void Nothing_is_painted_when_theirs_cannot_be_written_down()
    {
        // A file where the home directory should be makes the note impossible to write.
        Directory.CreateDirectory(Path.GetDirectoryName(_home)!);
        System.IO.File.WriteAllText(_home, "in the way");

        try
        {
            var taskbar = Taskbar();

            Assert.False(taskbar.Paint(Green, Ours));
            Assert.Empty(_writes);
            Assert.Equal(Theirs, _registry);
        }
        finally
        {
            System.IO.File.Delete(_home);
        }
    }

    [Fact]
    public void A_write_that_fails_is_tried_again_next_time()
    {
        var taskbar = Taskbar();
        _writable = false;

        Assert.False(taskbar.Paint(Green, Ours));

        _writable = true;
        Assert.True(taskbar.Paint(Green, Ours));
        Assert.True(_registry.Shows(Green));
    }

    [Fact]
    public void After_giving_it_back_the_next_paint_borrows_afresh()
    {
        var taskbar = Taskbar();
        taskbar.Paint(Green, Ours);
        taskbar.GiveItBack();

        // They changed their accent in Settings while we were off.
        var changed = Theirs with { AccentColorMenu = 0x12345678 };
        _registry = changed;

        taskbar.Paint(Green, Ours);
        taskbar.GiveItBack();

        Assert.Equal(changed, _registry);
    }

    [Fact]
    public void Giving_back_with_nothing_borrowed_touches_nothing()
    {
        Assert.False(Taskbar().GiveItBack());
        Assert.Empty(_writes);
    }
}
