using ZamanGames.Domain.Enums;

namespace ZamanGames.Domain.Entities;

/// <summary>A third-party or original engine (DuckStation, PCSX2, RPCS3, a libretro core family...).</summary>
public sealed class EmulatorEngine
{
    public int Id { get; set; }
    public string Slug { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string IntegrationKind { get; set; } = "";
    public string LicenseName { get; set; } = "";
    public string? LicenseUrl { get; set; }
    public string? SourceUrl { get; set; }
    public bool IsBundled { get; set; }
    public bool RequiresBios { get; set; }
    public bool RequiresFirmware { get; set; }

    public ICollection<EmulatorVersion> Versions { get; set; } = new List<EmulatorVersion>();
    public ICollection<CoreRegistryEntry> Cores { get; set; } = new List<CoreRegistryEntry>();
}

/// <summary>A downloadable engine build. One source of truth for binaries, checksums and channels.</summary>
public sealed class EmulatorVersion
{
    public int Id { get; set; }
    public int EmulatorEngineId { get; set; }
    public string Version { get; set; } = "";
    public EngineChannel Channel { get; set; }
    public DateTimeOffset? ReleasedAt { get; set; }
    public string? DownloadUrl { get; set; }
    public string? Sha256 { get; set; }
    public bool IsPinned { get; set; }

    public EmulatorEngine? Engine { get; set; }
}

/// <summary>An installed core instance the runtime can actually load right now.</summary>
public sealed class CoreRegistryEntry
{
    public int Id { get; set; }
    public int EmulatorEngineId { get; set; }
    public string CoreId { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string InstallPath { get; set; } = "";
    public string? InstalledVersion { get; set; }
    public string? Sha256 { get; set; }
    public CoreHealthState Health { get; set; } = CoreHealthState.Unknown;
    public DateTimeOffset InstalledAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? LastCheckedAt { get; set; }

    public EmulatorEngine? Engine { get; set; }
    public ICollection<CoreVersionRecord> VersionHistory { get; set; } = new List<CoreVersionRecord>();
}

/// <summary>Installed-version history so a core update can be traced and rolled back.</summary>
public sealed class CoreVersionRecord
{
    public int Id { get; set; }
    public int CoreRegistryEntryId { get; set; }
    public string Version { get; set; } = "";
    public string? Sha256 { get; set; }
    public DateTimeOffset InstalledAt { get; set; } = DateTimeOffset.UtcNow;
    public bool IsActive { get; set; }

    public CoreRegistryEntry? Core { get; set; }
}

/// <summary>Reusable core configuration. Per-game overrides live in <see cref="GameEngineMapping"/>.</summary>
public sealed class CoreProfile
{
    public int Id { get; set; }
    public int? CoreRegistryEntryId { get; set; }
    public string Name { get; set; } = "";
    public bool IsDefault { get; set; }
    public string ConfigJson { get; set; } = "{}";

    public CoreRegistryEntry? Core { get; set; }
}

/// <summary>Per-game core selection and options. Survives core updates.</summary>
public sealed class GameEngineMapping
{
    public int Id { get; set; }
    public Guid GameId { get; set; }
    public int CoreRegistryEntryId { get; set; }
    public int? CoreProfileId { get; set; }
    public string? OptionsJson { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Game? Game { get; set; }
    public CoreRegistryEntry? Core { get; set; }
    public CoreProfile? Profile { get; set; }
}
