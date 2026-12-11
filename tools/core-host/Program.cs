using ZamanGames.Application.Emulation;
using ZamanGames.Application.Emulation.Hosting;

// The standalone form of the core host, for scripts and for tests. The app ships the same code as
// a hidden mode, so there is one implementation of the protocol, not two.
//
// The core runs on its own thread with a generous stack: a Dreamcast core boots a whole BIOS in its
// emulated CPU, and the default stack on a Windows main thread runs out during that boot.
var exitCode = 0;
var thread = new Thread(() => exitCode = CoreHostRunner.Run(args), LibretroRunner.CoreStackBytes)
{
    IsBackground = false,
    Name = "ZamanGames.CoreHost",
};
thread.Start();
thread.Join();
return exitCode;
