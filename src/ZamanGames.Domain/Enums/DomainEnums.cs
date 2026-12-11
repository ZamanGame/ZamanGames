namespace ZamanGames.Domain.Enums;

public enum SupportStatus { Planned = 0, Experimental = 1, InDevelopment = 2, Supported = 3 }

public enum GameStatus { Ok = 0, MissingFile = 1, UnsupportedFormat = 2, NeedsBiosOrFirmware = 3 }

public enum ArtworkKind { Cover = 0, BoxArt = 1, FanArt = 2, Screenshot = 3, Icon = 4 }

public enum EngineChannel { Stable = 0, Nightly = 1, BuiltFromSource = 2 }

public enum CoreHealthState { Unknown = 0, Healthy = 1, Degraded = 2, Broken = 3 }

public enum ControllerApi { XInput = 0, DirectInput = 1, Hid = 2 }

public enum ControllerProfileScope { Global = 0, Console = 1, Game = 2 }

public enum SaveKind { InGameSave = 0, SaveState = 1 }

public enum StorageKind { Games = 0, Engines = 1, Bios = 2, Firmware = 3, Saves = 4, SaveStates = 5, Artwork = 6, Cache = 7, Backups = 8, Logs = 9, Downloads = 10 }

public enum FirmwareSource { UserProvided = 0, OfficialServer = 1 }

public enum DownloadStatus { Queued = 0, Running = 1, Completed = 2, Failed = 3, Cancelled = 4 }

public enum LogSeverity { Info = 0, Warning = 1, Error = 2 }
