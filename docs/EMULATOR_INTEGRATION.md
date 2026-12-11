# Emulator Integration Status

> ملخص بالعربي: الجدول ده بيقول الحقيقة دلوقتي: **مفيش محاكي واحد متكامل لحد الآن**. كلهم مرشحين، وكل واحد لازم يتأكد ترخيصه وتكامله ويشتغل بلعبة حقيقية قبل ما يتكتب "مدعوم".

**Current state: Phase 0. No engine is integrated, no engine license has been verified,
no game has been launched. Every row below is a candidate under evaluation.**

## V1 candidates

| System | Candidate engine | Integration kind | License (unverified, to confirm) | Status |
|---|---|---|---|---|
| PS1 | DuckStation | ProcessAdapter | Reported as a non-commercial Creative Commons variant; redistribution rules must be confirmed before packaging | Candidate |
| PS2 | PCSX2 | ProcessAdapter | Reported LGPL-3.0; confirm current text | Candidate |
| PS3 | RPCS3 | ProcessAdapter | Reported GPL-2.0; confirm current text | Candidate (owner amendment: PS3 in V1) |
| PSP | PPSSPP | ProcessAdapter | Reported GPL-2.0-or-later | Candidate |
| NES | Mesen | LibretroNative or ProcessAdapter | Reported GPL-3.0 | Candidate |
| SNES | Snes9x | LibretroNative or ProcessAdapter | Reported custom non-commercial license; redistribution rules must be confirmed | Candidate |
| GB/GBC/GBA | mGBA | LibretroNative | Reported MPL-2.0 | Candidate |
| N64 | Mupen64Plus | LibretroNative | Reported GPL-2.0 | Candidate |
| Mega Drive / Genesis | Genesis Plus GX | LibretroNative | Reported custom non-commercial license; confirm | Candidate |
| Dreamcast | Flycast | LibretroNative | Reported GPL-2.0 | Candidate |
| Arcade | MAME | ProcessAdapter | Reported GPL-2.0 with special-case clauses | Candidate |

The license column is recorded from general knowledge only. **No license in this table has
been read in this project.** Each one is verified from the engine's own repository before an
adapter is written, and the result is recorded in `THIRD_PARTY_LICENSES.md`.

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
