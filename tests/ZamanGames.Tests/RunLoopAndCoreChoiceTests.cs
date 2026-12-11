using ZamanGames.Application.Diagnostics;
using ZamanGames.Application.Emulation;

namespace ZamanGames.Tests;

public sealed class RunLoopAndCoreChoiceTests
{
    [Fact]
    public void The_loop_runs_frames_at_about_the_rate_it_was_given()
    {
        var frames = 0;
        using var runner = new LibretroRunner(() => Interlocked.Increment(ref frames), 60);

        runner.Start();
        Thread.Sleep(520);
        runner.Stop();

        var stats = runner.Stats;
        Assert.False(stats.Running);
        Assert.InRange(stats.Frames, 24, 36);
        Assert.InRange(stats.ActualFps, 46, 74);
    }

    [Fact]
    public void A_slow_core_is_reported_as_a_low_rate_not_hidden()
    {
        var frames = 0;
        // Ten frames a second of work on a loop that wants sixty: the rate must say so.
        using var runner = new LibretroRunner(
            () =>
            {
                Interlocked.Increment(ref frames);
                Thread.Sleep(20);
            },
            60);

        runner.Start();
        Thread.Sleep(420);
        runner.Stop();

        var stats = runner.Stats;
        Assert.True(stats.Frames >= 10);
        Assert.True(stats.ActualFps < 60, $"reported {stats.ActualFps} fps for a slow core");
    }

    [Fact]
    public void A_frame_that_throws_stops_the_loop_and_keeps_the_reason()
    {
        var calls = 0;
        using var runner = new LibretroRunner(
            () =>
            {
                if (Interlocked.Increment(ref calls) == 3)
                {
                    throw new InvalidOperationException("the core fell over");
                }
            },
            1000);

        runner.Start();
        Thread.Sleep(200);

        var stats = runner.Stats;
        Assert.False(stats.Running);
        Assert.Equal(3, calls);
        Assert.Equal("the core fell over", stats.Error);
    }

    [Fact]
    public void Stopping_a_loop_that_never_started_is_harmless()
    {
        using var runner = new LibretroRunner(() => { }, 60);

        runner.Stop();

        Assert.False(runner.IsRunning);
        Assert.Equal(0, runner.Stats.Frames);
    }

    [Fact]
    public void A_frame_rate_that_is_not_a_positive_number_is_refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LibretroRunner(() => { }, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LibretroRunner(() => { }, double.NaN));
    }

    [Fact]
    public void A_core_that_lists_the_system_is_chosen()
    {
        var report = Report(new DiscoveredCore(
            "mgba", "mgba_libretro.dll", "/cores/mgba_libretro.dll", 10, "abc", "mGBA",
            new[] { "gb", "gbc", "gba" }, true));

        var choice = CoreResolver.ForSystem(report, "gba");

        Assert.True(choice.Found);
        Assert.Equal("mgba", choice.Core!.CoreId);
    }

    [Fact]
    public void A_core_that_does_not_list_the_system_is_not_used()
    {
        var report = Report(new DiscoveredCore(
            "snes9x", "snes9x_libretro.dll", "/cores/snes9x_libretro.dll", 10, "abc", "Snes9x",
            new[] { "snes" }, true));

        var choice = CoreResolver.ForSystem(report, "gba");

        Assert.False(choice.Found);
        Assert.Contains("no core for gba", choice.Reason);
    }

    [Fact]
    public void An_unknown_core_file_is_never_chosen()
    {
        var report = Report(new DiscoveredCore(
            "mystery", "mystery_libretro.dll", "/cores/mystery_libretro.dll", 10, "abc", "mystery",
            new[] { "gba" }, false));

        Assert.False(CoreResolver.ForSystem(report, "gba").Found);
    }

    [Fact]
    public void A_missing_cores_folder_says_so_rather_than_nothing_found()
    {
        var report = new CoreDiscoveryReport("/nope", false, Array.Empty<DiscoveredCore>(), Array.Empty<string>());

        var choice = CoreResolver.ForSystem(report, "gba");

        Assert.False(choice.Found);
        Assert.Contains("does not exist", choice.Reason);
    }

    [Fact]
    public void Each_reason_for_no_core_has_its_own_code_so_the_screen_can_translate_it()
    {
        var empty = Report();
        var noSystem = CoreResolver.ForSystem(empty, null);
        var noFolder = CoreResolver.ForSystem(
            new CoreDiscoveryReport("/nope", false, Array.Empty<DiscoveredCore>(), Array.Empty<string>()),
            "gba");
        var noCore = CoreResolver.ForSystem(empty, "gba");

        Assert.Equal(CoreChoiceReason.NoSystem, noSystem.Code);
        Assert.Equal(CoreChoiceReason.NoCoresFolder, noFolder.Code);
        Assert.Equal("/nope", noFolder.Detail);
        Assert.Equal(CoreChoiceReason.NoCoreForSystem, noCore.Code);
        Assert.Equal("gba", noCore.Detail);
    }

    private static CoreDiscoveryReport Report(params DiscoveredCore[] cores) =>
        new("/cores", true, cores, Array.Empty<string>());
}
