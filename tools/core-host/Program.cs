using ZamanGames.Application.Emulation.Hosting;

// The standalone form of the core host, for scripts and for tests. The app ships the same code as
// a hidden mode, so there is one implementation of the protocol, not two.
return CoreHostRunner.Run(args);
