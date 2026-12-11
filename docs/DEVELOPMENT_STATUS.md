# Development Status

Updated: 2026-12-11 16:00 EET. Source of truth for code: GitLab. GitHub is a private mirror
used only to run Windows jobs (nothing has run there yet).

## What works today, and how it was verified

| Area | State | Evidence |
|---|---|---|
| Solution | 16 projects, only the WPF shell is Windows-bound | `dotnet build ZamanGames.slnx -c Release`: 0 warnings, 0 errors, 8-12 s on a 1 vCPU Linux agent |
| Automated tests | 32 tests | `dotnet test`: 32 passed, 0 failed, 4 s |
| Clean clone | Builds and tests from a fresh clone | 12 s build, all tests green |
| Core contracts v1.0 | Adapter, registry, launch pipeline with typed failures | 6 tests, including "never report running unless the engine says so" |
| Database | 24 tables, 28 indexes, migration applied to a real SQLite file | 3 tests; second launch writes exactly one backup |
| Logging | Structured file log with level/category/event | Format asserted by a test |
| Themes | Six dictionaries generated from `design/tokens.json`, each with a `danger` token | A test asserts every file matches the tokens exactly; live switching verified by clicking in the running app |
| Localization | Arabic default + English, centralized bidi isolation | Tests for every key in both languages; RTL/LTR verified in screenshots |
| Themed controls | TextBox, ComboBox, Button, ScrollBar, ListBox, ProgressBar | Verified by eye in Cyber Gaming and Modern Minimal |
| First-run wizard | Language, theme, games folder, summary; persisted | Screenshot verified (Wine) |
| Library import | Scanner with progress/cancel/dedupe + importer | 5 tests |
| Console catalog | 36 systems, owner's order, honest statuses | Test asserts idempotent seeding and PS1 first |
| Library screen | Grid of real rows, search with placeholder, console filter, sort (title A-Z, Z-A, console), empty state | Screenshot verified (Wine); sort logic covered by 4 tests |
| Missing files | `Check files` sets `MissingFile` on games whose file is gone, never deletes rows; relocation re-points a record to a moved file | 4 tests + the button clicked in the running app: 3 seeded games reported missing, each card showed the red `الملف ناقص` label |
| Linux CI | Restore, build, test on .NET 10 | Two pipelines passed (1 min 25 s, 1 min 30 s) |
| Windows CI | Workflow exists, manual dispatch only | **Never executed.** Blocked by GitHub billing, see below |

## Verified only on Linux (Wine), never on Windows

Everything visual in this file was checked on a Linux machine running the app under Wine and
capturing screenshots. That proves the process starts, reads its data and renders Arabic and
English correctly. It does **not** prove Windows font rendering, DPI, GPU behaviour, controller
input or installer behaviour. Nothing in this project is claimed as Windows-verified.

## Blocked

- **Windows verification lane.** The private GitHub mirror and its workflow exist, but private
  repository jobs cannot start: the account's included Actions usage for December 2026 was
  already consumed by the previous project's workflows. Plan agreed with the owner: make the
  mirror public only while an approved run is active, run one manual dispatch, return it to
  private in the same minute, and record the run in `TEST_RESULTS.md`.

## Open risks

- Engine licenses are unverified; DuckStation's reported non-commercial terms may force a change
  of the PS1 candidate. See `EMULATOR_INTEGRATION.md`.
- No real emulator is integrated; the launch pipeline is proven against a development adapter.

## Next actionable tasks

1. Finish Phase 3: metadata and artwork editing, then the game details panel.
2. Phase 4: configurable storage locations with multiple roots and external drives.
3. Phase 5: real Zaman Core discovery, dependency checks and diagnostics before any engine work.
