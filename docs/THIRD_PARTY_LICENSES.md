# Third-Party Licenses and Notices

> ملخص بالعربي: كل مكتبة أو محاكي بنستخدمه لازم ترخيصه يتقرأ من مصدره ويتكتب هنا. اللي مكتوب "لسه" معناه مش متحقق.

## Rules

1. No dependency is added without recording its license here in the same change.
2. No engine is packaged before its redistribution rights are confirmed in writing here.
3. The shipped app carries the full notices of everything it bundles.
4. Nothing in this project is a claim of ownership over a third-party engine.

## Build and runtime dependencies (verified by use in this repository)

| Dependency | Version | License | Status |
|---|---|---|---|
| .NET SDK / runtime | 10.0.405 (SDK), 10.0.16 (runtime) | MIT (dotnet/runtime, dotnet/sdk) | In use |
| Microsoft.EntityFrameworkCore.Sqlite | 10.0.16 | MIT | In use |
| Microsoft.EntityFrameworkCore.Design | 10.0.16 | MIT | Build-time only |
| SQLite (via SQLitePCLRaw bundle) | as resolved by EF Core 10 | SQLite is public domain; bundled native provider licenses ship with the app | In use |
| xUnit test stack (xunit, Microsoft.NET.Test.Sdk) | as pinned by the template | Apache-2.0 / MIT | Test only |
| OpenBIOS (PS1 firmware image) | built from `pcsx-redux/nugget` at commit `55442e5` | MIT, Copyright (c) 2019 PCSX-Redux authors | Shipped with the build |

OpenBIOS is the only firmware the product ships. It is a clean reimplementation of the PlayStation
boot ROM, not Sony's: nothing Sony-owned is downloaded, bundled or requested. The MIT notice travels
with the binary as `firmware/OpenBIOS-LICENSE.txt` next to `firmware/openbios.bin`, and the About
screen names the licence, the copyright holder and the source.

The `nugget` repository is a submodule of `pcsx-redux`, whose own LICENSE is GPL-2.0; the OpenBIOS
source it holds carries the MIT licence in `nugget/LICENSE`, and `pcsx-redux`'s `LICENSES.md` names
that file as the licence for OpenBIOS. The firmware binary is therefore distributed under MIT.
| NSIS (installer tooling) | 3.08 | zlib/libpng-style license | Build-time only |
| Noto Sans Arabic (UI font) | SIL Open Font License 1.1 | Must be shipped with the app if bundled | Planned |

## Emulator engines

**None yet.** No engine has been integrated, so no engine license has been verified or
packaged. Candidate licenses are listed in `EMULATOR_INTEGRATION.md` and are marked
unverified. Each engine's license is read from its own repository and recorded here before
any adapter is written or any binary is packaged.

## Game content

No ROMs, BIOS files, firmware, encryption keys or proprietary system files are part of this
repository or its releases. `.gitignore` blocks them. Users supply files they are legally
entitled to use.

## mGBA (libretro core) - MPL-2.0, verified 2026-12-11

- Source: https://github.com/mgba-emu/mgba - its own `LICENSE` file was fetched on 2026-12-11 and
  begins "Mozilla Public License Version 2.0".
- The core file used for testing is mGBA's libretro target, built by libretro's buildbot
  (`buildbot.libretro.com`, nightly channel). No core file is stored in this repository; the
  verification scripts download it at run time.
- MPL-2.0 is a file-level copyleft: it does not affect the licence of this project's own code, and
  it requires that mGBA's own source stays available under MPL-2.0, which it is.
