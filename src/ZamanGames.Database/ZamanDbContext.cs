using Microsoft.EntityFrameworkCore;
using ZamanGames.Domain.Entities;

namespace ZamanGames.Database;

/// <summary>
/// The single SQLite schema for ZamanGames. Ownership rules and indexes are
/// documented in docs/DATABASE_SCHEMA.md; keep this file and that document in step.
/// </summary>
public sealed class ZamanDbContext : DbContext
{
    public ZamanDbContext(DbContextOptions<ZamanDbContext> options) : base(options) { }

    // Catalog
    public DbSet<ConsoleSystem> ConsoleSystems => Set<ConsoleSystem>();
    public DbSet<CoreVerification> CoreVerifications => Set<CoreVerification>();
    public DbSet<GameGenre> GameGenres => Set<GameGenre>();
    public DbSet<Game> Games => Set<Game>();
    public DbSet<GameMetadata> GameMetadata => Set<GameMetadata>();
    public DbSet<GameArtwork> GameArtwork => Set<GameArtwork>();

    // Emulation
    public DbSet<EmulatorEngine> EmulatorEngines => Set<EmulatorEngine>();
    public DbSet<EmulatorVersion> EmulatorVersions => Set<EmulatorVersion>();
    public DbSet<CoreRegistryEntry> CoreRegistry => Set<CoreRegistryEntry>();
    public DbSet<CoreVersionRecord> CoreVersionRecords => Set<CoreVersionRecord>();
    public DbSet<CoreProfile> CoreProfiles => Set<CoreProfile>();
    public DbSet<GameEngineMapping> GameEngineMappings => Set<GameEngineMapping>();

    // Play
    public DbSet<GameFavorite> GameFavorites => Set<GameFavorite>();
    public DbSet<PlayHistory> PlayHistory => Set<PlayHistory>();

    // Input
    public DbSet<ControllerDevice> ControllerDevices => Set<ControllerDevice>();
    public DbSet<ControllerProfile> ControllerProfiles => Set<ControllerProfile>();

    // Saves
    public DbSet<SaveFile> SaveFiles => Set<SaveFile>();

    // System
    public DbSet<StorageLocation> StorageLocations => Set<StorageLocation>();
    public DbSet<BiosFile> BiosFiles => Set<BiosFile>();
    public DbSet<FirmwareFile> FirmwareFiles => Set<FirmwareFile>();
    public DbSet<ApplicationSetting> ApplicationSettings => Set<ApplicationSetting>();
    public DbSet<ThemeSetting> ThemeSettings => Set<ThemeSetting>();
    public DbSet<LanguageSetting> LanguageSettings => Set<LanguageSetting>();
    public DbSet<DownloadRecord> DownloadRecords => Set<DownloadRecord>();
    public DbSet<DiagnosticsLog> DiagnosticsLogs => Set<DiagnosticsLog>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        ArgumentNullException.ThrowIfNull(b);

        b.Entity<ConsoleSystem>(e =>
        {
            e.HasIndex(x => x.Slug).IsUnique();
            e.Property(x => x.SupportStatus).HasConversion<string>();
        });

        b.Entity<GameGenre>(e => e.HasIndex(x => x.Slug).IsUnique());

        b.Entity<CoreVerification>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.ConsoleSystemId, x.VerifiedAtUtc });
            e.HasOne(x => x.ConsoleSystem).WithMany()
                .HasForeignKey(x => x.ConsoleSystemId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Game>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Status).HasConversion<string>();
            e.HasIndex(x => x.FilePath);
            e.HasIndex(x => new { x.ConsoleSystemId, x.Title });
            e.HasOne(x => x.ConsoleSystem).WithMany(c => c.Games)
                .HasForeignKey(x => x.ConsoleSystemId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Genre).WithMany()
                .HasForeignKey(x => x.GenreId).OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<GameMetadata>(e =>
        {
            e.HasKey(x => x.GameId);
            e.HasOne(x => x.Game).WithOne(g => g.Metadata)
                .HasForeignKey<GameMetadata>(x => x.GameId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<GameArtwork>(e =>
        {
            e.Property(x => x.Kind).HasConversion<string>();
            e.HasIndex(x => new { x.GameId, x.Kind });
            e.HasOne(x => x.Game).WithMany(g => g.Artwork)
                .HasForeignKey(x => x.GameId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<EmulatorEngine>(e => e.HasIndex(x => x.Slug).IsUnique());

        b.Entity<EmulatorVersion>(e =>
        {
            e.Property(x => x.Channel).HasConversion<string>();
            e.HasIndex(x => new { x.EmulatorEngineId, x.Version }).IsUnique();
            e.HasOne(x => x.Engine).WithMany(v => v.Versions)
                .HasForeignKey(x => x.EmulatorEngineId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<CoreRegistryEntry>(e =>
        {
            e.Property(x => x.Health).HasConversion<string>();
            e.HasIndex(x => x.CoreId).IsUnique();
            e.HasOne(x => x.Engine).WithMany(v => v.Cores)
                .HasForeignKey(x => x.EmulatorEngineId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<CoreVersionRecord>(e =>
        {
            e.HasIndex(x => new { x.CoreRegistryEntryId, x.Version }).IsUnique();
            e.HasOne(x => x.Core).WithMany(c => c.VersionHistory)
                .HasForeignKey(x => x.CoreRegistryEntryId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<CoreProfile>(e =>
        {
            e.HasIndex(x => new { x.Name, x.CoreRegistryEntryId }).IsUnique();
            e.HasOne(x => x.Core).WithMany()
                .HasForeignKey(x => x.CoreRegistryEntryId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<GameEngineMapping>(e =>
        {
            e.HasIndex(x => x.GameId).IsUnique();
            e.HasOne(x => x.Game).WithMany()
                .HasForeignKey(x => x.GameId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Core).WithMany()
                .HasForeignKey(x => x.CoreRegistryEntryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Profile).WithMany()
                .HasForeignKey(x => x.CoreProfileId).OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<GameFavorite>(e =>
        {
            e.HasKey(x => x.GameId);
            e.HasOne(x => x.Game).WithMany()
                .HasForeignKey(x => x.GameId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<PlayHistory>(e =>
        {
            e.HasIndex(x => new { x.GameId, x.StartedAt });
            e.HasOne(x => x.Game).WithMany()
                .HasForeignKey(x => x.GameId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Core).WithMany()
                .HasForeignKey(x => x.CoreRegistryEntryId).OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<ControllerDevice>(e => e.Property(x => x.Api).HasConversion<string>());

        b.Entity<ControllerProfile>(e =>
        {
            e.Property(x => x.Scope).HasConversion<string>();
            e.HasIndex(x => new { x.Scope, x.ConsoleSystemId, x.GameId });
            e.HasOne(x => x.Device).WithMany()
                .HasForeignKey(x => x.ControllerDeviceId).OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<SaveFile>(e =>
        {
            e.Property(x => x.Kind).HasConversion<string>();
            e.HasIndex(x => new { x.GameId, x.Kind });
            e.HasIndex(x => x.Path);
            e.HasOne(x => x.Game).WithMany()
                .HasForeignKey(x => x.GameId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<StorageLocation>(e =>
        {
            e.Property(x => x.Kind).HasConversion<string>();
            e.HasIndex(x => new { x.Kind, x.Path }).IsUnique();
        });

        b.Entity<BiosFile>(e =>
        {
            e.HasIndex(x => new { x.ConsoleSystemId, x.FileName }).IsUnique();
            e.HasOne(x => x.ConsoleSystem).WithMany()
                .HasForeignKey(x => x.ConsoleSystemId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<FirmwareFile>(e =>
        {
            e.Property(x => x.Source).HasConversion<string>();
            e.HasIndex(x => new { x.ConsoleSystemId, x.FileName }).IsUnique();
            e.HasOne(x => x.ConsoleSystem).WithMany()
                .HasForeignKey(x => x.ConsoleSystemId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<ApplicationSetting>(e => e.HasKey(x => x.Key));
        b.Entity<ThemeSetting>(e => e.HasKey(x => x.Id));
        b.Entity<LanguageSetting>(e => e.HasKey(x => x.Id));

        b.Entity<DownloadRecord>(e =>
        {
            e.Property(x => x.Status).HasConversion<string>();
            e.HasIndex(x => new { x.Status, x.StartedAt });
        });

        b.Entity<DiagnosticsLog>(e =>
        {
            e.Property(x => x.Severity).HasConversion<string>();
            e.HasIndex(x => new { x.Severity, x.At });
            e.HasIndex(x => x.Code);
        });
    }
}
