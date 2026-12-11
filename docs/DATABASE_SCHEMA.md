# Database Schema

> ملخص بالعربي: قاعدة SQLite واحدة، ٢٤ جدول، ٢٨ فهرس، ومفيش تكرار لمصدر الحقيقة. الملف ده والكود (`ZamanDbContext.cs`) لازم يفضلوا متطابقين.

Implemented in `src/ZamanGames.Domain/Entities` (entities) and
`src/ZamanGames.Database/ZamanDbContext.cs` (mapping, keys, indexes, cascade rules).
Migration: `src/ZamanGames.Database/Migrations/20261211125148_InitialCreate.cs`
(24 tables, 28 indexes). Verified by three tests that apply the real migration to a real
SQLite file: schema creation, a full round trip, and the per-game mapping uniqueness rule.

## Ownership rules

1. One source of truth per fact. A core's version lives in `CoreRegistry.InstalledVersion`
   (current) and `CoreVersionRecords` (history) - never duplicated on the game.
2. A library record outlives its file. `Games.FilePath` is not a foreign key to anything on
   disk; a missing file sets `Games.Status` and never deletes the row.
3. Per-game core choice is one row in `GameEngineMappings` (unique index on `GameId`).
4. In-game saves and save states are one table with a `Kind` discriminator, and the UI never
   mixes them.
5. Enums are stored as strings so the database stays readable and migrations stay stable.

## Tables

| Table | Key | Purpose | Notable indexes / rules |
|---|---|---|---|
| `ConsoleSystems` | `Id` | Systems with status | unique `Slug`; `SupportStatus` as text |
| `GameGenres` | `Id` | Genres | unique `Slug` |
| `Games` | `Id` (Guid) | Library record | index `FilePath`, `(ConsoleSystemId, Title)`; console delete restricted |
| `GameMetadata` | `GameId` | Editable metadata | 1:1 with `Games`, cascade |
| `GameArtwork` | `Id` | Artwork paths | `(GameId, Kind)`; cascade |
| `EmulatorEngines` | `Id` | Engine definition, license, integration kind | unique `Slug` |
| `EmulatorVersions` | `Id` | Downloadable builds, checksums, channel | unique `(EmulatorEngineId, Version)` |
| `CoreRegistry` | `Id` | Installed, loadable cores | unique `CoreId`; engine delete restricted |
| `CoreVersionRecords` | `Id` | Installed-version history, rollback | unique `(CoreRegistryEntryId, Version)` |
| `CoreProfiles` | `Id` | Reusable configs | unique `(Name, CoreRegistryEntryId)` |
| `GameEngineMappings` | `Id` | Per-game core + options | unique `GameId`; core delete restricted |
| `GameFavorites` | `GameId` | Favorites | 1:1, cascade |
| `PlayHistory` | `Id` | Real sessions only | `(GameId, StartedAt)`; core delete sets null |
| `ControllerDevices` | `Id` | Known devices | `Api` as text |
| `ControllerProfiles` | `Id` | Global/console/game scopes | `(Scope, ConsoleSystemId, GameId)` |
| `SaveFiles` | `Id` | Saves and states | `(GameId, Kind)`, `Path` |
| `StorageLocations` | `Id` (Guid) | Configured roots per data kind | unique `(Kind, Path)` |
| `BiosFiles` | `Id` | User-supplied BIOS, verified by hash | unique `(ConsoleSystemId, FileName)` |
| `FirmwareFiles` | `Id` | Firmware, source recorded (user or official server) | unique `(ConsoleSystemId, FileName)` |
| `ApplicationSettings` | `Key` | Key/value settings | primary key is the key |
| `ThemeSettings` | `Id` = 1 | Active theme id | singleton row |
| `LanguageSettings` | `Id` = 1 | Language and direction | singleton row |
| `DownloadRecords` | `Id` | Every download attempt | `(Status, StartedAt)` |
| `DiagnosticsLogs` | `Id` | Structured diagnostics with codes | `(Severity, At)`, `Code` |

## Migration policy

- Migrations are additive. A destructive change needs a written migration note in
  `TECHNICAL_DECISIONS.md` and a backup step in `BUILD_AND_RELEASE.md`.
- The app runs `Migrate()` on startup with a backup of the previous file, and reports a
  typed failure instead of crashing when the database cannot be opened.
- No schema change ships without a test that applies it to an existing database file.
