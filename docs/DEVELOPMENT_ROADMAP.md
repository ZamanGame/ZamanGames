# Development Roadmap

> ملخص بالعربي: ١٣ مرحلة، وكل مرحلة ليها بوابة قبول. مفيش انتقال لمرحلة معتمدة على اللي قبلها لو البوابة فشلت.

Each phase closes only when: implementation + clean build + automated tests + regression
check + documentation update + known-issues entry + acceptance decision.

| Phase | Content | Gate |
|---|---|---|
| 0 | Requirements, architecture, contracts, DB design, design system, repository | Clean build from a fresh clone, tests pass, architecture reviewed, docs published |
| 1 | Solution bootstrap: DI, logging, SQLite, migrations, first runnable shell | App launches on Windows, DB created and migrated, log file written |
| 2 | UI foundation: shell, navigation, dashboard, theme engine, localization, RTL/LTR, first-run | Six themes switch without restart; Arabic and English both correct; no hardcoded strings |
| 3 | Game library: import, scanning, DB, search, filter, artwork, favorites, history | Scan runs async with progress and cancel; UI never freezes; missing files detected |
| 4 | Storage management: configurable locations, multiple roots, external drives, missing-file recovery | Unplugging a drive loses no library record and shows a corrective action |
| 5 | Zaman Core foundation: contracts, registry, discovery, lifecycle, selection, diagnostics | Pipeline works end-to-end with the test adapter; every failure path has a test |
| 6 | First real engines (V1 list) | A real game runs through the pipeline and the app reports the real state |
| 7 | Controllers and saves | Mapping works per global/console/game; saves and states are listed, backed up, restored |
| 8 | Arcade and retro experience | Arcade and retro sections use real library data, no placeholder screens |
| 9 | Additional systems (V2) | Each system meets the same gate as V1 |
| 10 | Proprietary components | Small original components, independently tested, clearly separated from third-party engines |
| 11 | Release candidate | Full regression, performance, reliability, security review, install/upgrade/data preservation |
| 12 | Final release | Tested `ZamanGames-Setup.exe` plus release documentation |

## System status policy

A system is `Supported` only after a real game has run through the pipeline on a real
Windows machine. Otherwise it is `In Development`, `Experimental`, or `Planned`.
Statuses live in `EMULATOR_INTEGRATION.md` and are never inflated for a report.

## V1 candidate engines (to be verified one by one)

PS1 DuckStation · PS2 PCSX2 · PS3 RPCS3 · PSP PPSSPP · NES Mesen · SNES Snes9x ·
GB/GBC/GBA mGBA · N64 Mupen64Plus · Mega Drive Genesis Plus GX · Dreamcast Flycast · Arcade MAME.

Verification per engine: current status, Windows compatibility, license, redistribution
rights, dependencies, integration interface, build requirements, performance, real
compatibility. A candidate that fails verification is replaced, not faked.

## V2 / V3

V2: GameCube, Wii, DS, Saturn, Original Xbox, Atari, NEC, Neo Geo, classic computers.
V3: 3DS, Wii U, Xbox 360, PS Vita.
Excluded permanently: PS4, PS5, Switch, Xbox One, Xbox Series X/S.
