using System.Diagnostics;
using ZamanGames.Application.Emulation.Hosting;

namespace ZamanGames.Tests;

/// <summary>
/// The core host is what keeps a bad core from ending the session: it runs in its own process, and
/// when it dies the app is still there to say so. These tests hold the protocol and that promise.
/// </summary>
public sealed class CoreHostTests
{
    [Fact]
    public void The_host_refuses_to_start_without_a_core_and_a_game()
    {
        var output = new StringWriter();

        var code = CoreHostRunner.Run(Array.Empty<string>(), new StringReader(string.Empty), output);

        Assert.Equal(2, code);
        Assert.Contains("usage", output.ToString());
    }

    [Fact]
    public void A_core_that_cannot_be_loaded_is_reported_and_does_not_throw()
    {
        var output = new StringWriter();
        var missing = Path.Combine(Path.GetTempPath(), $"not-a-core-{Guid.NewGuid():N}.so");
        var rom = Path.Combine(Path.GetTempPath(), $"not-a-game-{Guid.NewGuid():N}.bin");
        File.WriteAllBytes(rom, new byte[16]);
        try
        {
            var code = CoreHostRunner.Run(new[] { missing, rom }, new StringReader("stop\n"), output);

            Assert.Equal(3, code);
            Assert.StartsWith("error", output.ToString());
        }
        finally
        {
            File.Delete(rom);
        }
    }

    [Fact]
    public void A_host_that_dies_is_seen_as_dead_and_this_process_survives()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        // A stand-in host: says it is ready, answers one run, then aborts the way a native fault
        // does. The point is that this process is still alive to make the assertion.
        var script = "echo ready 320 240 60 44100; read line; echo 'frames 5 100'; kill -SEGV $$";
        var info = new ProcessStartInfo("/bin/sh") { ArgumentList = { "-c", script } };

        using var client = CoreHostClient.Start(info, TimeSpan.FromSeconds(10));

        Assert.NotNull(client.Info);
        Assert.Equal(320, client.Info!.Width);
        Assert.Equal((5, 100), client.Run(1));
        client.Stop();
        Assert.True(client.ExitCode is not null);
    }
}
