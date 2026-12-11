# Known Issues and Limitations

> ملخص بالعربي: كل حاجة ناقصة أو فيها خطر معروف، مكتوبة هنا صراحة، ومفيش حاجة مخفية.

## Current limitations (Phase 0)

1. **No emulator is integrated.** Nothing can launch a real game yet. The launch pipeline is
   proven against the development test adapter only.
2. **The app cannot be run on this build agent.** WPF builds here but needs Windows to run.
   Layout and Arabic RTL were spot-checked under Wine, which is not an acceptance gate.
3. **Only the Phase 1 shell exists.** One screen, one theme resource dictionary, inert
   navigation entries. The other 17 screens and five themes are specified, not built.
3a. **Bidi edge cases in mixed Arabic/Latin lines.** Paths and core names inside an RTL line
   still need Unicode isolation applied centrally; today only two lines do it. Phase 2 fixes
   this in the localization layer, and no screen is accepted until it is verified on a
   screenshot.
4. **The database has no seed data.** Console systems, genres and engine definitions will be
   seeded in Phase 1-3; nothing is hardcoded in the UI.
5. **CI has only a Linux lane.** Windows build, run and installer verification need a Windows
   runner and are not yet wired.
6. **Engine licenses are unverified.** See `THIRD_PARTY_LICENSES.md`; no engine may be
   packaged before that changes.
7. **1 vCPU / 1.9 GiB build agent.** Full builds are fast today (about 10 s) because the
   solution is small; this will grow. Builds are measured and reported, and a full build over
   3 minutes is reported as a problem.
8. **The repository credential is a deploy key with no automatic rotation.** It expires
   2027-01-10 and must be replaced before then.

## Risks being watched

- **DuckStation's license.** Reported to be a non-commercial Creative Commons variant, which
  would restrict distributing modified builds. Must be confirmed before PS1 work starts, and
  the PS1 candidate may have to change.
- **PS3 complexity.** Firmware handling, performance and the engine's own release cadence are
  the highest-risk part of V1; it stays `In Development` until a real game runs.
- **Storage on external drives.** Losing a drive must never lose library records; this is
  designed in (`StorageLocations`, `Games.Status`) but not yet implemented.
