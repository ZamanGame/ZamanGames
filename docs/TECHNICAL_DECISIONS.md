# Technical Decisions

> ملخص بالعربي: كل قرار تقني مهم ومين صاحبه وليه. أي قرار جديد يتكتب هنا قبل ما يتحوّل لكود.

Format: number, date, decision, owner, why.

## TD-001 - New independent project, not a branch of the old one (2026-12-11)
Owner decision (product owner, via main). ZamanGames is a new C#/.NET product with its
own repository. The previous Electron project (`gitlab.com/zamangames1/zamangames-prompt`)
and the published app are untouched, keep running, and are not read or modified by this work.

## TD-002 - Stack: C# 14 / .NET 10 LTS / WPF / MVVM (2026-12-11)
Directive, verified available: SDK 10.0.405 installs on the Linux build agent and builds
WPF with `EnableWindowsTargeting`. SQLite + EF Core for storage. No extra framework is
introduced until a concrete need exists.

## TD-003 - Only the WPF shell is Windows-bound (2026-12-11)
Every other project targets plain `net10.0`. Reason: on a 1 vCPU Linux agent, the whole
runtime, database and use-case layer must be buildable and testable in CI. Measured:
full solution build 8 s, tests 3 s.

## TD-004 - Versioned core contract from day one (2026-12-11)
`CoreContract.Version = "1.0"` with additive-only changes and a documented migration path.
Reason: game configurations and per-game core mappings must survive core updates.

## TD-005 - Engine integration is per-engine, not one-size (2026-12-11)
Owner decision: the new directive supersedes the old "RetroArch only, no standalone
emulators" rule, which applied to the previous app. Integration kinds: `LibretroNative`,
`ProcessAdapter`, `InProcessManaged`. The old rule is not a constraint on ZamanGames.

## TD-006 - PS3 is in V1 (2026-12-11)
Owner amendment to the directive ("ضيف ps3 الي v1"). PS3 firmware is provided by the user
or downloaded from Sony's own servers; it is never bundled. The candidate engine is
recorded in `EMULATOR_INTEGRATION.md` and must pass a real launch test before it is
marked Supported.

## TD-007 - Real Windows verification on GitHub Actions, not on the owner's PC (2026-12-11)
Owner decision. Windows runners on the existing ZamanGame account build, run and screenshot
the app. Standing rule from 2026-12-06: the GitHub repository is made public only while a
Windows test run is active and is returned to private the same day, and the owner is told
each time. The owner's personal PC is never used for builds or tests.

## TD-008 - Repository credential: project-scoped deploy key (2026-12-11)
Project access tokens require GitLab Premium, so a write-enabled deploy key scoped to this
repository only is used instead: `instinct-zamangames-deploy-2026-12`, expiry 2027-01-10,
fingerprint `SHA256:/XubVXG2eYzJlzscuLfBHtqLpNKr7KVTTCaXoDefYmg`. The private key lives
outside the repository and is never committed or pasted into a message.

## TD-009 - License: MIT, copyright Sana Software (2026-12-11)
Owner decision, matching the previous product: MIT, "Copyright (c) 2026 Sana Software /
سنا للبرمجيات".

## TD-010 - No bundled games, BIOS, firmware or keys (2026-12-11)
Directive and standing owner rule. `.gitignore` blocks game images, system files and secrets.
Third-party engine licenses and source-code obligations are tracked in `THIRD_PARTY_LICENSES.md`.

## TD-011 - GitHub is a private mirror for Windows verification only (2026-12-11)
Owner decision, replacing the earlier "public only during test runs" rule. The GitHub
repository `ZamanGame/ZamanGames` is created private and stays private; it is never made
public. GitLab (`zamangames1/zamangames`) remains the source of truth for code, issues and
Linux CI; GitHub exists only to run Windows jobs, and it is updated by pushing from GitLab.
The Windows workflow runs on pushes to `main` and on pull requests, never on every branch
commit. GitHub Free includes 12 USD of compute per month and a Windows 2-core runner costs
0.010 USD per minute, so roughly 1,200 Windows minutes per month are available; usage is
reported with each status report. If a month needs more, work stops and the owner is asked
before anything about the repository's visibility changes.

## TD-012 - The app ships a `--self-test` mode (2026-12-11)
`ZamanGames.App --self-test` composes the real services, creates or migrates the database,
writes a structured log line and exits with 0 (usable) or 2 (failed) without opening a
window. It exists so the Windows CI lane can verify real Windows behaviour (file paths,
SQLite, logging, DI) instead of only compiling, and it doubles as a support diagnostic.
