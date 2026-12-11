using ZamanGames.Domain.Enums;

namespace ZamanGames.Domain.Entities;

/// <summary>
/// A record that a real game ran on a real core for a console, kept as the evidence behind a
/// console being called supported. A console becomes Supported because of one of these rows, never
/// because someone typed the status in: the row says which game, which core, how many frames the
/// core actually delivered, and when.
/// </summary>
public sealed class CoreVerification
{
    /// <summary>Frames a run must deliver before it counts as proof. A core that opens a game and
    /// dies after two frames has not shown it can run it.</summary>
    public const int MinimumFrames = 60;

    public Guid Id { get; set; } = Guid.NewGuid();

    public int ConsoleSystemId { get; set; }

    public ConsoleSystem? ConsoleSystem { get; set; }

    /// <summary>The game that was run, when it came from the library.</summary>
    public Guid? GameId { get; set; }

    public string GameTitle { get; set; } = "";

    /// <summary>The libretro core id, for example "fceumm".</summary>
    public string CoreId { get; set; } = "";

    public int FramesDelivered { get; set; }

    /// <summary>The rate the run actually reached, in frames per second.</summary>
    public double ActualFps { get; set; }

    public DateTimeOffset VerifiedAtUtc { get; set; }

    /// <summary>Which machine produced the run. Only a native Windows run can make a console
    /// Supported, because that is the machine the app ships to.</summary>
    public VerificationEnvironment Environment { get; set; } = VerificationEnvironment.WindowsNative;

    /// <summary>How it was proven, in words: where the game was started and what was seen.</summary>
    public string Evidence { get; set; } = "";
}
