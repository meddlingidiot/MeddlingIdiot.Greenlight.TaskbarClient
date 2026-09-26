namespace Greenlight.TaskbarClient.UnitTests;

public sealed class TaskbarConfigTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "Greenlight.Taskbar.Tests", Guid.NewGuid().ToString("N"));

    private string File(string name = "taskbar.json") => Path.Combine(_dir, name);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { /* temp */ }
    }

    [Fact]
    public void A_missing_file_is_written_out_with_the_defaults()
    {
        var config = TaskbarConfig.Load(File());

        Assert.True(System.IO.File.Exists(File()));
        Assert.Equal(TaskbarConfig.DefaultGreen, config.WhenGreen);
        Assert.True(config.ChangeWhenOff);
        Assert.True(config.RestoreOnExit);
    }

    [Fact]
    public void A_file_that_will_not_parse_is_the_defaults_rather_than_a_crash()
    {
        Directory.CreateDirectory(_dir);
        System.IO.File.WriteAllText(File(), "{ \"WhenRed\": \"#FF0000\", ");

        var config = TaskbarConfig.Load(File());

        Assert.Equal(TaskbarConfig.DefaultRed, config.WhenRed);
    }

    [Fact]
    public void A_deleted_line_comes_back_as_that_colour_s_default()
    {
        Directory.CreateDirectory(_dir);
        System.IO.File.WriteAllText(File(), "{ \"WhenRed\": null, \"WhenGreen\": \"#00FF00\" }");

        var config = TaskbarConfig.Load(File());

        Assert.Equal(TaskbarConfig.DefaultRed, config.WhenRed);
        Assert.Equal("#00FF00", config.WhenGreen);
    }

    [Fact]
    public void The_settle_is_clamped_on_the_way_in()
    {
        Directory.CreateDirectory(_dir);
        System.IO.File.WriteAllText(File(), "{ \"SettleSeconds\": 90000 }");

        Assert.Equal(60, TaskbarConfig.Load(File()).SettleSeconds);
    }

    [Fact]
    public void A_mistyped_colour_costs_that_colour_and_not_the_others()
    {
        var config = new TaskbarConfig { WhenRed = "redd", WhenGreen = "#00FF00" };

        Assert.Equal(Rgb.Parse(TaskbarConfig.DefaultRed), config.ColourFor(TaskbarState.Red));
        Assert.Equal(new Rgb(0, 0xFF, 0), config.ColourFor(TaskbarState.Green));
    }

    [Fact]
    public void Every_default_is_a_colour()
    {
        // A default that did not parse would turn ColourFor's fallback into a crash on the one
        // snapshot that needed it.
        foreach (var text in new[] { TaskbarConfig.DefaultOff, TaskbarConfig.DefaultGreen, TaskbarConfig.DefaultAmber, TaskbarConfig.DefaultRed })
            Assert.NotNull(Rgb.Parse(text));
    }

    [Fact]
    public void The_four_colours_are_four_different_colours()
    {
        Assert.Equal(4, new TaskbarConfig().AllColours().Distinct().Count());
    }

    [Fact]
    public void What_is_saved_is_what_is_loaded()
    {
        var saved = new TaskbarConfig { WhenAmber = "#FFAA00", SettleSeconds = 10, ChangeWhenOff = false, RestoreOnExit = false };
        saved.Save(File());

        var loaded = TaskbarConfig.Load(File());

        Assert.Equal("#FFAA00", loaded.WhenAmber);
        Assert.Equal(10, loaded.SettleSeconds);
        Assert.False(loaded.ChangeWhenOff);
        Assert.False(loaded.RestoreOnExit);
    }
}
