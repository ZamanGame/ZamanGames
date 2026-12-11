using ZamanGames.Domain.Enums;

namespace ZamanGames.Domain.Entities;

/// <summary>A configured root for one kind of data. Multiple roots per kind are allowed.</summary>
public sealed class StorageLocation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public StorageKind Kind { get; set; }
    public string Path { get; set; } = "";
    public bool IsPrimary { get; set; }
    public bool IsAvailable { get; set; } = true;
    public int Priority { get; set; }
    public DateTimeOffset? LastCheckedAt { get; set; }
}

public sealed class BiosFile
{
    public int Id { get; set; }
    public int ConsoleSystemId { get; set; }
    public string FileName { get; set; } = "";
    public string Path { get; set; } = "";
    public string? Sha256 { get; set; }
    public long SizeBytes { get; set; }
    public bool IsVerified { get; set; }
    public DateTimeOffset? VerifiedAt { get; set; }

    public ConsoleSystem? ConsoleSystem { get; set; }
}

public sealed class FirmwareFile
{
    public int Id { get; set; }
    public int ConsoleSystemId { get; set; }
    public string FileName { get; set; } = "";
    public string Path { get; set; } = "";
    public string? Sha256 { get; set; }
    public long SizeBytes { get; set; }
    public string? Version { get; set; }
    public FirmwareSource Source { get; set; } = FirmwareSource.UserProvided;
    public bool IsVerified { get; set; }
    public DateTimeOffset? VerifiedAt { get; set; }

    public ConsoleSystem? ConsoleSystem { get; set; }
}

public sealed class ApplicationSetting
{
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class ThemeSetting
{
    public int Id { get; set; } = 1;
    public string ThemeId { get; set; } = "cyber-gaming";
}

public sealed class LanguageSetting
{
    public int Id { get; set; } = 1;
    public string Language { get; set; } = "ar";
    public bool RightToLeft { get; set; } = true;
}

public sealed class DownloadRecord
{
    public long Id { get; set; }
    public string Kind { get; set; } = "";
    public string Url { get; set; } = "";
    public string TargetPath { get; set; } = "";
    public DownloadStatus Status { get; set; }
    public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAt { get; set; }
    public long? BytesTotal { get; set; }
    public long BytesReceived { get; set; }
    public string? ExpectedSha256 { get; set; }
    public string? ErrorCode { get; set; }
}

public sealed class DiagnosticsLog
{
    public long Id { get; set; }
    public DateTimeOffset At { get; set; } = DateTimeOffset.UtcNow;
    public LogSeverity Severity { get; set; }
    public string Code { get; set; } = "";
    public string Message { get; set; } = "";
    public string? ContextJson { get; set; }
    public Guid? GameId { get; set; }
    public int? CoreRegistryEntryId { get; set; }
}
