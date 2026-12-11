# Emulator Integration Status

> ملخص بالعربي: الجدول ده بيقول الحقيقة دلوقتي: **مفيش محاكي واحد متكامل لحد الآن**. كلهم مرشحين، والاختيار بقى على أساس الكور اللي بيشتغل أحسن (قرار المالك ١١ ديسمبر ٦:٢٧ م)، والترخيص بيتسجل للمعلومة بس مش معيار اختيار. وأي كور لازم يشتغل بلعبة حقيقية قبل ما يتكتب "مدعوم".

**Current state: Phase 5 closed, Phase 6 started. The bridge exists and is tested headless (probe,
session, adapter, input, audio), and on 2026-12-11 a real core ran a real game for the first time:
mGBA (Linux build, nightly) ran Libbet and the Magic Floor through `LibretroSession` on the build
machine - 600 frames at 160x144, 84 of them distinct, 1,318,400 audio frames, 600 input polls.
That is one platform, one core, one homebrew ROM, on Linux. Nothing has run on Windows, so **no
system is `Supported`** and the table below is unchanged in status.
Every row below is a candidate under evaluation. The licence column is recorded for the public
record only: per the owner's decision of 2026-12-11 18:27 (TD-019) a core is chosen by which one
works best, not by its licence.**

**Loading path (owner instruction 2026-12-11, TD-015): libretro cores only.** No standalone
emulator is launched and no process adapter is written. A row whose engine has no usable
libretro core is "not available" for that system until an alternative core exists.

## V1 candidates

| System | Candidate engine | Integration kind | License (unverified, to confirm) | Status |
|---|---|---|---|---|
| PS1 | DuckStation (libretro core) or Beetle PSX | Libretro core | DuckStation: reported non-commercial; Beetle PSX: reported GPL-2.0 | Both are candidates again since TD-019; the one that works better is picked, licence recorded either way |
| PS2 | PCSX2 (libretro core) | Libretro core | Reported LGPL-3.0; confirm current text | Candidate |
| PS3 | RPCS3 (libretro core) | Libretro core | Reported GPL-2.0; confirm current text | Candidate (owner amendment: PS3 in V1) |
| PSP | PPSSPP (libretro core) | Libretro core | Reported GPL-2.0-or-later | Candidate |
| NES | Mesen (libretro core) | Libretro core | Reported GPL-3.0 | Candidate |
| SNES | Snes9x (libretro core) | Libretro core | Reported custom non-commercial license | Candidate (licence recorded, not a blocker per TD-019) |
| GB/GBC/GBA | mGBA (libretro core) | Libretro core | Reported MPL-2.0 | **Supported (pipeline)** - Libbet v0.08 ran through the pipeline on a real Windows machine (GitHub Actions run #34: 600 frames at 160x144, 1,318,400 audio frames, 600 input polls), and with the Linux build and the Windows DLL under Wine as well. The app's own window, keyboard and sound on Windows are still Wine-verified only |
| N64 | Mupen64Plus (libretro core) | Libretro core | Reported GPL-2.0 | Candidate |
| Mega Drive / Genesis | Genesis Plus GX (libretro core) | Libretro core | Reported custom non-commercial license | Candidate (licence recorded, not a blocker per TD-019) |
| Dreamcast | Flycast (libretro core) | Libretro core | Reported GPL-2.0 | Candidate |
| Arcade | MAME (libretro core) | Libretro core | Reported GPL-2.0 with special-case clauses | Candidate |

The licence column is recorded from general knowledge only. **No licence in this table has been
read in this project.** Each one is read from the core's own repository before that core ships,
and the result is recorded in `THIRD_PARTY_LICENSES.md`. Per TD-019 the licence is recorded, not
used to filter: the core that works best is the one that ships.

## PS3 specifics (owner amendment, 2026-12-11)

- PS3 firmware (`PS3UPDAT.PUP`) is never bundled. The user supplies it, or the app downloads
  it from Sony's own update server at the user's explicit request, verifies it, and keeps it
  in the configured firmware location.
- No PSN sign-in, no keys, no encrypted content handling.
- PS3 is `In Development` until a real game runs through the pipeline on real Windows.

## Verification protocol per engine

1. Read the current license from the project's own repository and record it verbatim.
2. Confirm redistribution and source-offer obligations for a packaged Windows build.
3. Confirm Windows build availability, dependencies and current project status.
4. Write the adapter and its tests.
5. Run a real game on real Windows; record the evidence in `TEST_RESULTS.md`.
6. Only then change the status to Supported, and say which game proved it.

## Systems not yet assigned an engine

Wii U, 3DS, Xbox 360, PS Vita (V3), and the remaining Atari, NEC, SNK and classic-computer
systems. No engine is claimed for any of them.
