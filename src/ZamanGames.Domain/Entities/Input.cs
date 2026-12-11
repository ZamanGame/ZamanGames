using ZamanGames.Domain.Enums;

namespace ZamanGames.Domain.Entities;

public sealed class ControllerDevice
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? VendorId { get; set; }
    public string? ProductId { get; set; }
    public ControllerApi Api { get; set; }
    public bool IsConnected { get; set; }
    public DateTimeOffset LastSeenAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>Mapping at three levels: global, per console, per game.</summary>
public sealed class ControllerProfile
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public ControllerProfileScope Scope { get; set; }
    public int? ConsoleSystemId { get; set; }
    public Guid? GameId { get; set; }
    public int? ControllerDeviceId { get; set; }
    public string MappingJson { get; set; } = "{}";
    public double DeadZone { get; set; } = 0.15;
    public bool IsDefault { get; set; }

    public ControllerDevice? Device { get; set; }
}
