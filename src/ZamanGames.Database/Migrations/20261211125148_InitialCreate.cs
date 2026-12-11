using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZamanGames.Database.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ApplicationSettings",
                columns: table => new
                {
                    Key = table.Column<string>(type: "TEXT", nullable: false),
                    Value = table.Column<string>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationSettings", x => x.Key);
                });

            migrationBuilder.CreateTable(
                name: "ConsoleSystems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Slug = table.Column<string>(type: "TEXT", nullable: false),
                    NameEn = table.Column<string>(type: "TEXT", nullable: false),
                    NameAr = table.Column<string>(type: "TEXT", nullable: false),
                    Manufacturer = table.Column<string>(type: "TEXT", nullable: false),
                    SortOrder = table.Column<int>(type: "INTEGER", nullable: false),
                    SupportStatus = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConsoleSystems", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ControllerDevices",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    VendorId = table.Column<string>(type: "TEXT", nullable: true),
                    ProductId = table.Column<string>(type: "TEXT", nullable: true),
                    Api = table.Column<string>(type: "TEXT", nullable: false),
                    IsConnected = table.Column<bool>(type: "INTEGER", nullable: false),
                    LastSeenAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ControllerDevices", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DiagnosticsLogs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    At = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    Severity = table.Column<string>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", nullable: false),
                    Message = table.Column<string>(type: "TEXT", nullable: false),
                    ContextJson = table.Column<string>(type: "TEXT", nullable: true),
                    GameId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CoreRegistryEntryId = table.Column<int>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiagnosticsLogs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DownloadRecords",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Kind = table.Column<string>(type: "TEXT", nullable: false),
                    Url = table.Column<string>(type: "TEXT", nullable: false),
                    TargetPath = table.Column<string>(type: "TEXT", nullable: false),
                    Status = table.Column<string>(type: "TEXT", nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    CompletedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    BytesTotal = table.Column<long>(type: "INTEGER", nullable: true),
                    BytesReceived = table.Column<long>(type: "INTEGER", nullable: false),
                    ExpectedSha256 = table.Column<string>(type: "TEXT", nullable: true),
                    ErrorCode = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DownloadRecords", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EmulatorEngines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Slug = table.Column<string>(type: "TEXT", nullable: false),
                    DisplayName = table.Column<string>(type: "TEXT", nullable: false),
                    IntegrationKind = table.Column<string>(type: "TEXT", nullable: false),
                    LicenseName = table.Column<string>(type: "TEXT", nullable: false),
                    LicenseUrl = table.Column<string>(type: "TEXT", nullable: true),
                    SourceUrl = table.Column<string>(type: "TEXT", nullable: true),
                    IsBundled = table.Column<bool>(type: "INTEGER", nullable: false),
                    RequiresBios = table.Column<bool>(type: "INTEGER", nullable: false),
                    RequiresFirmware = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmulatorEngines", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "GameGenres",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Slug = table.Column<string>(type: "TEXT", nullable: false),
                    NameEn = table.Column<string>(type: "TEXT", nullable: false),
                    NameAr = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GameGenres", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LanguageSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Language = table.Column<string>(type: "TEXT", nullable: false),
                    RightToLeft = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LanguageSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "StorageLocations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Kind = table.Column<string>(type: "TEXT", nullable: false),
                    Path = table.Column<string>(type: "TEXT", nullable: false),
                    IsPrimary = table.Column<bool>(type: "INTEGER", nullable: false),
                    IsAvailable = table.Column<bool>(type: "INTEGER", nullable: false),
                    Priority = table.Column<int>(type: "INTEGER", nullable: false),
                    LastCheckedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StorageLocations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ThemeSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ThemeId = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ThemeSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BiosFiles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ConsoleSystemId = table.Column<int>(type: "INTEGER", nullable: false),
                    FileName = table.Column<string>(type: "TEXT", nullable: false),
                    Path = table.Column<string>(type: "TEXT", nullable: false),
                    Sha256 = table.Column<string>(type: "TEXT", nullable: true),
                    SizeBytes = table.Column<long>(type: "INTEGER", nullable: false),
                    IsVerified = table.Column<bool>(type: "INTEGER", nullable: false),
                    VerifiedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BiosFiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BiosFiles_ConsoleSystems_ConsoleSystemId",
                        column: x => x.ConsoleSystemId,
                        principalTable: "ConsoleSystems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FirmwareFiles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ConsoleSystemId = table.Column<int>(type: "INTEGER", nullable: false),
                    FileName = table.Column<string>(type: "TEXT", nullable: false),
                    Path = table.Column<string>(type: "TEXT", nullable: false),
                    Sha256 = table.Column<string>(type: "TEXT", nullable: true),
                    SizeBytes = table.Column<long>(type: "INTEGER", nullable: false),
                    Version = table.Column<string>(type: "TEXT", nullable: true),
                    Source = table.Column<string>(type: "TEXT", nullable: false),
                    IsVerified = table.Column<bool>(type: "INTEGER", nullable: false),
                    VerifiedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FirmwareFiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FirmwareFiles_ConsoleSystems_ConsoleSystemId",
                        column: x => x.ConsoleSystemId,
                        principalTable: "ConsoleSystems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ControllerProfiles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Scope = table.Column<string>(type: "TEXT", nullable: false),
                    ConsoleSystemId = table.Column<int>(type: "INTEGER", nullable: true),
                    GameId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ControllerDeviceId = table.Column<int>(type: "INTEGER", nullable: true),
                    MappingJson = table.Column<string>(type: "TEXT", nullable: false),
                    DeadZone = table.Column<double>(type: "REAL", nullable: false),
                    IsDefault = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ControllerProfiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ControllerProfiles_ControllerDevices_ControllerDeviceId",
                        column: x => x.ControllerDeviceId,
                        principalTable: "ControllerDevices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "CoreRegistry",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    EmulatorEngineId = table.Column<int>(type: "INTEGER", nullable: false),
                    CoreId = table.Column<string>(type: "TEXT", nullable: false),
                    DisplayName = table.Column<string>(type: "TEXT", nullable: false),
                    InstallPath = table.Column<string>(type: "TEXT", nullable: false),
                    InstalledVersion = table.Column<string>(type: "TEXT", nullable: true),
                    Sha256 = table.Column<string>(type: "TEXT", nullable: true),
                    Health = table.Column<string>(type: "TEXT", nullable: false),
                    InstalledAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    LastCheckedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CoreRegistry", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CoreRegistry_EmulatorEngines_EmulatorEngineId",
                        column: x => x.EmulatorEngineId,
                        principalTable: "EmulatorEngines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EmulatorVersions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    EmulatorEngineId = table.Column<int>(type: "INTEGER", nullable: false),
                    Version = table.Column<string>(type: "TEXT", nullable: false),
                    Channel = table.Column<string>(type: "TEXT", nullable: false),
                    ReleasedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    DownloadUrl = table.Column<string>(type: "TEXT", nullable: true),
                    Sha256 = table.Column<string>(type: "TEXT", nullable: true),
                    IsPinned = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmulatorVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EmulatorVersions_EmulatorEngines_EmulatorEngineId",
                        column: x => x.EmulatorEngineId,
                        principalTable: "EmulatorEngines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Games",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Title = table.Column<string>(type: "TEXT", nullable: false),
                    SortTitle = table.Column<string>(type: "TEXT", nullable: true),
                    ConsoleSystemId = table.Column<int>(type: "INTEGER", nullable: false),
                    GenreId = table.Column<int>(type: "INTEGER", nullable: true),
                    FilePath = table.Column<string>(type: "TEXT", nullable: false),
                    FileFormat = table.Column<string>(type: "TEXT", nullable: false),
                    FileSizeBytes = table.Column<long>(type: "INTEGER", nullable: false),
                    Region = table.Column<string>(type: "TEXT", nullable: true),
                    ReleaseYear = table.Column<int>(type: "INTEGER", nullable: true),
                    Status = table.Column<string>(type: "TEXT", nullable: false),
                    AddedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    LastPlayedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    Serial = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Games", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Games_ConsoleSystems_ConsoleSystemId",
                        column: x => x.ConsoleSystemId,
                        principalTable: "ConsoleSystems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Games_GameGenres_GenreId",
                        column: x => x.GenreId,
                        principalTable: "GameGenres",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "CoreProfiles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    CoreRegistryEntryId = table.Column<int>(type: "INTEGER", nullable: true),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    IsDefault = table.Column<bool>(type: "INTEGER", nullable: false),
                    ConfigJson = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CoreProfiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CoreProfiles_CoreRegistry_CoreRegistryEntryId",
                        column: x => x.CoreRegistryEntryId,
                        principalTable: "CoreRegistry",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CoreVersionRecords",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    CoreRegistryEntryId = table.Column<int>(type: "INTEGER", nullable: false),
                    Version = table.Column<string>(type: "TEXT", nullable: false),
                    Sha256 = table.Column<string>(type: "TEXT", nullable: true),
                    InstalledAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CoreVersionRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CoreVersionRecords_CoreRegistry_CoreRegistryEntryId",
                        column: x => x.CoreRegistryEntryId,
                        principalTable: "CoreRegistry",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GameArtwork",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    GameId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Kind = table.Column<string>(type: "TEXT", nullable: false),
                    Path = table.Column<string>(type: "TEXT", nullable: false),
                    Width = table.Column<int>(type: "INTEGER", nullable: true),
                    Height = table.Column<int>(type: "INTEGER", nullable: true),
                    Source = table.Column<string>(type: "TEXT", nullable: true),
                    IsPrimary = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GameArtwork", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GameArtwork_Games_GameId",
                        column: x => x.GameId,
                        principalTable: "Games",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GameFavorites",
                columns: table => new
                {
                    GameId = table.Column<Guid>(type: "TEXT", nullable: false),
                    AddedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GameFavorites", x => x.GameId);
                    table.ForeignKey(
                        name: "FK_GameFavorites_Games_GameId",
                        column: x => x.GameId,
                        principalTable: "Games",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GameMetadata",
                columns: table => new
                {
                    GameId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: true),
                    Publisher = table.Column<string>(type: "TEXT", nullable: true),
                    Developer = table.Column<string>(type: "TEXT", nullable: true),
                    Rating = table.Column<string>(type: "TEXT", nullable: true),
                    Source = table.Column<string>(type: "TEXT", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GameMetadata", x => x.GameId);
                    table.ForeignKey(
                        name: "FK_GameMetadata_Games_GameId",
                        column: x => x.GameId,
                        principalTable: "Games",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PlayHistory",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    GameId = table.Column<Guid>(type: "TEXT", nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    EndedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    DurationSeconds = table.Column<int>(type: "INTEGER", nullable: true),
                    CoreRegistryEntryId = table.Column<int>(type: "INTEGER", nullable: true),
                    ExitReason = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlayHistory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlayHistory_CoreRegistry_CoreRegistryEntryId",
                        column: x => x.CoreRegistryEntryId,
                        principalTable: "CoreRegistry",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_PlayHistory_Games_GameId",
                        column: x => x.GameId,
                        principalTable: "Games",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SaveFiles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    GameId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Kind = table.Column<string>(type: "TEXT", nullable: false),
                    Path = table.Column<string>(type: "TEXT", nullable: false),
                    Slot = table.Column<string>(type: "TEXT", nullable: true),
                    SizeBytes = table.Column<long>(type: "INTEGER", nullable: false),
                    Sha256 = table.Column<string>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    ModifiedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SaveFiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SaveFiles_Games_GameId",
                        column: x => x.GameId,
                        principalTable: "Games",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GameEngineMappings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    GameId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CoreRegistryEntryId = table.Column<int>(type: "INTEGER", nullable: false),
                    CoreProfileId = table.Column<int>(type: "INTEGER", nullable: true),
                    OptionsJson = table.Column<string>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GameEngineMappings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GameEngineMappings_CoreProfiles_CoreProfileId",
                        column: x => x.CoreProfileId,
                        principalTable: "CoreProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_GameEngineMappings_CoreRegistry_CoreRegistryEntryId",
                        column: x => x.CoreRegistryEntryId,
                        principalTable: "CoreRegistry",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GameEngineMappings_Games_GameId",
                        column: x => x.GameId,
                        principalTable: "Games",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BiosFiles_ConsoleSystemId_FileName",
                table: "BiosFiles",
                columns: new[] { "ConsoleSystemId", "FileName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ConsoleSystems_Slug",
                table: "ConsoleSystems",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ControllerProfiles_ControllerDeviceId",
                table: "ControllerProfiles",
                column: "ControllerDeviceId");

            migrationBuilder.CreateIndex(
                name: "IX_ControllerProfiles_Scope_ConsoleSystemId_GameId",
                table: "ControllerProfiles",
                columns: new[] { "Scope", "ConsoleSystemId", "GameId" });

            migrationBuilder.CreateIndex(
                name: "IX_CoreProfiles_CoreRegistryEntryId",
                table: "CoreProfiles",
                column: "CoreRegistryEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_CoreProfiles_Name_CoreRegistryEntryId",
                table: "CoreProfiles",
                columns: new[] { "Name", "CoreRegistryEntryId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CoreRegistry_CoreId",
                table: "CoreRegistry",
                column: "CoreId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CoreRegistry_EmulatorEngineId",
                table: "CoreRegistry",
                column: "EmulatorEngineId");

            migrationBuilder.CreateIndex(
                name: "IX_CoreVersionRecords_CoreRegistryEntryId_Version",
                table: "CoreVersionRecords",
                columns: new[] { "CoreRegistryEntryId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticsLogs_Code",
                table: "DiagnosticsLogs",
                column: "Code");

            migrationBuilder.CreateIndex(
                name: "IX_DiagnosticsLogs_Severity_At",
                table: "DiagnosticsLogs",
                columns: new[] { "Severity", "At" });

            migrationBuilder.CreateIndex(
                name: "IX_DownloadRecords_Status_StartedAt",
                table: "DownloadRecords",
                columns: new[] { "Status", "StartedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_EmulatorEngines_Slug",
                table: "EmulatorEngines",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EmulatorVersions_EmulatorEngineId_Version",
                table: "EmulatorVersions",
                columns: new[] { "EmulatorEngineId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FirmwareFiles_ConsoleSystemId_FileName",
                table: "FirmwareFiles",
                columns: new[] { "ConsoleSystemId", "FileName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GameArtwork_GameId_Kind",
                table: "GameArtwork",
                columns: new[] { "GameId", "Kind" });

            migrationBuilder.CreateIndex(
                name: "IX_GameEngineMappings_CoreProfileId",
                table: "GameEngineMappings",
                column: "CoreProfileId");

            migrationBuilder.CreateIndex(
                name: "IX_GameEngineMappings_CoreRegistryEntryId",
                table: "GameEngineMappings",
                column: "CoreRegistryEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_GameEngineMappings_GameId",
                table: "GameEngineMappings",
                column: "GameId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GameGenres_Slug",
                table: "GameGenres",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Games_ConsoleSystemId_Title",
                table: "Games",
                columns: new[] { "ConsoleSystemId", "Title" });

            migrationBuilder.CreateIndex(
                name: "IX_Games_FilePath",
                table: "Games",
                column: "FilePath");

            migrationBuilder.CreateIndex(
                name: "IX_Games_GenreId",
                table: "Games",
                column: "GenreId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayHistory_CoreRegistryEntryId",
                table: "PlayHistory",
                column: "CoreRegistryEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayHistory_GameId_StartedAt",
                table: "PlayHistory",
                columns: new[] { "GameId", "StartedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_SaveFiles_GameId_Kind",
                table: "SaveFiles",
                columns: new[] { "GameId", "Kind" });

            migrationBuilder.CreateIndex(
                name: "IX_SaveFiles_Path",
                table: "SaveFiles",
                column: "Path");

            migrationBuilder.CreateIndex(
                name: "IX_StorageLocations_Kind_Path",
                table: "StorageLocations",
                columns: new[] { "Kind", "Path" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ApplicationSettings");

            migrationBuilder.DropTable(
                name: "BiosFiles");

            migrationBuilder.DropTable(
                name: "ControllerProfiles");

            migrationBuilder.DropTable(
                name: "CoreVersionRecords");

            migrationBuilder.DropTable(
                name: "DiagnosticsLogs");

            migrationBuilder.DropTable(
                name: "DownloadRecords");

            migrationBuilder.DropTable(
                name: "EmulatorVersions");

            migrationBuilder.DropTable(
                name: "FirmwareFiles");

            migrationBuilder.DropTable(
                name: "GameArtwork");

            migrationBuilder.DropTable(
                name: "GameEngineMappings");

            migrationBuilder.DropTable(
                name: "GameFavorites");

            migrationBuilder.DropTable(
                name: "GameMetadata");

            migrationBuilder.DropTable(
                name: "LanguageSettings");

            migrationBuilder.DropTable(
                name: "PlayHistory");

            migrationBuilder.DropTable(
                name: "SaveFiles");

            migrationBuilder.DropTable(
                name: "StorageLocations");

            migrationBuilder.DropTable(
                name: "ThemeSettings");

            migrationBuilder.DropTable(
                name: "ControllerDevices");

            migrationBuilder.DropTable(
                name: "CoreProfiles");

            migrationBuilder.DropTable(
                name: "Games");

            migrationBuilder.DropTable(
                name: "CoreRegistry");

            migrationBuilder.DropTable(
                name: "ConsoleSystems");

            migrationBuilder.DropTable(
                name: "GameGenres");

            migrationBuilder.DropTable(
                name: "EmulatorEngines");
        }
    }
}
