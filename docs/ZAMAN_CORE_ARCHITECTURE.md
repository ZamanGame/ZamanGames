# Zaman Core Architecture

> ملخص بالعربي: الكور هو قلب البرنامج. بيسجّل الكورات، بيختار المناسب لكل لعبة، بيتأكد من الملفات والمتطلبات، بيشغّل المحاكي، وبيتابع حالته الحقيقية. مفيش رسالة "تم التشغيل" غير لما المحاكي يقول إنه شغال فعلاً.

## 1. Contract surface

`ZamanGames.Core.Contracts`, version `1.0` (`CoreContract.Version`):

| Type | Purpose |
|---|---|
| `CoreDescriptor` | Identity, version, integration kind, systems, extensions, license, source |
| `CoreIntegrationKind` | `InProcessManaged`, `LibretroNative`, `ProcessAdapter`, `TestAdapter` |
| `CoreHealth` | Healthy/unhealthy plus a reason code |
| `LaunchRequest` | Game, system, profile, save/state directories, per-launch options |
| `ILaunchSession` | Live session: state, events, `WaitForRunningAsync` |
| `ICoreAdapter` | One engine: descriptor, health check, launch |
| `ICoreRegistry` | Installed cores and lookup by system |
| `IZamanCore` | The only frontend entry point |

Rules:

1. Contracts are additive. A breaking change is a new version plus a documented
   migration in `CORE_INTEGRATION_GUIDE.md`; existing game configurations must keep working.
2. `LaunchState.Running` is only set when the engine itself confirms it is running.
   A started process is not a running game.
3. Every failure carries a `LaunchFailure` value; the UI maps that value to Arabic
   and English text. No free-text-only errors.

## 2. Launch pipeline (implemented shape)

1. Validate the request and the game file exists (`InvalidGameFile`).
2. Resolve the system for the game (Phase 3+; Phase 0 takes it from the request).
3. Ask the registry for adapters for that system (`NoCompatibleCore` when empty).
4. Health-check each candidate in order; skip unhealthy ones.
5. Start the engine through the adapter.
6. Wait for the engine to report running (`EngineStartFailed` if it never does).
7. Return `GameLaunchResult` with the session id, and stream `RuntimeEvent`s.

Phase 5 adds: dependency validation (engine binaries, native host), BIOS/firmware
checks (`MissingBiosOrFirmware`), storage availability (`StorageUnavailable`), and
controller profile preparation. The failure enum already carries those values so
the UI can be built against them now.

## 3. Registry and selection

- Selection is by system id and adapter health, never by UI order or by "first installed".
- `TestAdapter` entries sort last so a development core can never win over a real one.
- Per-game core mapping (Phase 5) overrides the default selection for one game only.

## 4. Integration kinds

| Kind | Used for | Why |
|---|---|---|
| `LibretroNative` | libretro cores (Mesen, Snes9x, mGBA, Mupen64Plus, Genesis Plus GX, Flycast, PCSX-ReARMed, ...) | One host can load many cores; keeps the "cores are components" model |
| `ProcessAdapter` | engines that are their own applications (DuckStation, PCSX2, PPSSPP, RPCS3 for PS3, MAME) | Each engine keeps its own window, config and update path; no reimplementation |
| `InProcessManaged` | future original ZamanGames components | Managed, testable, no native boundary |
| `TestAdapter` | development only | Lets the pipeline and UI be built and tested before real engines land |

Per-engine choice is recorded in `EMULATOR_INTEGRATION.md` with the license and
redistribution status of each engine.

## 5. Process isolation

- Engines run as child processes (or in the native host process), never inside the WPF process.
- The runtime owns process creation, environment, working directory, save paths and shutdown.
- Unexpected termination becomes a `RuntimeEvent` with `RuntimeEventKind.Error` plus a
  typed failure; the frontend shows a corrective action, not a stack trace.
- Killing leftovers from a previous run is part of startup (the previous product's
  PS3 regression came from exactly this class of bug).

## 6. Events and diagnostics

- Runtime events: `Info`, `Warning`, `Error`, `Exited`, each with a stable `Code`.
- Diagnostics store structured records (timestamp, game id, core id, code, detail)
  and never secrets, tokens or full user paths in shared logs.
- Health checks are cheap and safe to call from the Core Manager screen at any time.

## 7. What Phase 0 proves

- The contract compiles and is pinned at `1.0`.
- A registry resolves adapters by system.
- The launch pipeline refuses a missing game file, refuses an unknown system,
  refuses an unhealthy core, and reports a running session only when the adapter
  says it is running.
- All of the above is covered by 6 automated tests that run on Linux CI.
