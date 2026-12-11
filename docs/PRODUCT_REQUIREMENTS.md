# Product Requirements

> ملخص بالعربي: البرنامج منصة ألعاب ريترو على ويندوز ١٠/١١، عربي افتراضي مع إنجليزي، ستة ثيمات، مكتبة ألعاب، إدارة كورات، تحكم، حفظ، تشخيص، ومثبّت. كل ميزة ليها حالة صريحة، ومفيش ميزة تتقال "خلصت" قبل ما تتجرب بلعبة حقيقية.

## 1. Product

- Name: ZamanGames / ألعاب زمان.
- Tagline: Your Ultimate Retro & Multi-Console Gaming Hub.
- Platform: Windows 10 and Windows 11 desktop.
- Free. No card, no donations, no paid tiers.
- Long-lived product: the architecture must absorb years of expansion without rewrites.

## 2. Required capabilities (V1)

| # | Capability | Acceptance |
|---|---|---|
| 1 | Windows install and run | Installer produces a working app on a clean Windows machine |
| 2 | Arabic (default) and English | Full RTL and LTR, switchable at runtime, no hardcoded user-facing strings |
| 3 | Six themes | Switch instantly, no restart, tokens only |
| 4 | Configurable storage locations | Games, engines, BIOS, firmware, saves, states, artwork, cache, backups, logs, downloads each configurable; multiple roots; external drives |
| 5 | Game import and scanning | Manual import plus folder scan, async, progress, cancel, duplicate detection |
| 6 | Search, filter, sort | By system, genre, status; grid and list views |
| 7 | Metadata and artwork | Editable metadata, artwork management, missing-file detection and relocation |
| 8 | Favorites and history | Real data only, never fake statistics |
| 9 | Zaman Core architecture | Frontend talks only to `IZamanCore`; cores are adapters |
| 10 | Real emulator integration | At least one real game runs through the pipeline and the app reports the true state |
| 11 | Controller profiles | Global, per console, per game; mapping, dead zones, testing |
| 12 | Save management | In-game saves and save states kept distinct; backup, restore, export, import |
| 13 | Offline library | Library, search, launch, favorites, history, settings work with no network |
| 14 | Diagnostics | Every failure has a code and a corrective action in Arabic and English |
| 15 | Data safety | No user-data loss after restart or update; uninstall never deletes games, saves, BIOS or firmware |
| 16 | Installer | `ZamanGames-Setup.exe` with install path, shortcuts, icon, uninstaller, upgrade, data preservation |

## 3. Screen inventory (18)

Splash, First-Run Setup, Home Dashboard, Game Library, Console Explorer, Arcade Center,
Retro Gaming, Favorites, Recently Played, Game Details, Emulator Manager, Core Manager,
Controller Center, Save Manager, Downloads and Components, Diagnostics, Settings, About.

## 4. System scope

- In scope: PS1, PS2, PS3, PSP, PS Vita, NES, SNES, N64, GameCube, Wii, Wii U, GB, GBC, GBA,
  DS, 3DS, Master System, Mega Drive/Genesis, Sega CD, 32X, Saturn, Dreamcast, Xbox, Xbox 360,
  Atari 2600/5200/7800, Lynx, PC Engine/TurboGrafx-16/SuperGrafx/PC-FX,
  Neo Geo AES/MVS/CD, Neo Geo Pocket/Color, Arcade (MAME, CPS-1/2/3), C64, Amiga, ZX Spectrum, MSX, DOS.
- Permanently excluded: PS4, PS5, Switch, Xbox One, Xbox Series X/S.
- Every system carries an explicit status: Supported / In Development / Experimental / Planned.
  `Supported` requires a real game running through the pipeline on real Windows.

## 5. Legal boundaries

- No ROMs, commercial games, BIOS files, firmware, encryption keys or proprietary system
  files are bundled, linked or downloaded by the product.
- Users supply files they are legally entitled to use.
- Every engine passes a license and redistribution review before packaging.
- Third-party notices and source-code obligations are maintained.

## 6. Quality bar

- Untested means Not Tested, never Passed.
- No fake success messages, no placeholder screens presented as features, no disabled tests,
  no empty catch blocks, no hardcoded production data.
- Every phase closes on a written acceptance decision.
