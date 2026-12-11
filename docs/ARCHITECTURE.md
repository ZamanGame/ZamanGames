# ZamanGames Architecture

> ملخص بالعربي: الواجهة بتكلم Zaman Core بس، والكور بيكلم المحاكيات من خلال محوّلات (adapters) بعقد ثابت ومُصدَّر برقم إصدار. الواجهة عمرها ما بتلمس محاكي مباشرة.

## 1. The one rule

```
Frontend (WPF)  ->  Zaman Core  ->  Emulation Cores  ->  Games
```

- The frontend never references an engine, a core binary, or an adapter.
- The frontend talks only to `IZamanCore` (`ZamanGames.Core.Contracts`).
- Adapters are the only code that knows how a specific engine works.
- A new engine is a new core adapter plus a registry entry, never a frontend change.
- **Loading path is libretro only** (owner instruction, TD-015): Zaman Core loads a libretro
  core library and talks to it through the libretro API. The app never launches a standalone
  emulator program and never supervises one as a child process.

## 2. Layers and projects

| Project | Target | Responsibility | May reference |
|---|---|---|---|
| `ZamanGames.App` | `net10.0-windows` (WPF) | Shell, navigation, 18 screens, theming, RTL/LTR | Application, Core, Infrastructure, Controllers, Metadata, Localization, Diagnostics, Emulation |
| `ZamanGames.Core` | `net10.0` | Facade that composes the runtime for the app | Core.Contracts, Core.Runtime |
| `ZamanGames.Core.Contracts` | `net10.0` | Versioned contracts: descriptors, launch request/result, adapter and registry interfaces | nothing |
| `ZamanGames.Core.Runtime` | `net10.0` | Registry, selection, launch pipeline, lifecycle, runtime events | Core.Contracts, Domain, Diagnostics |
| `ZamanGames.Emulation.Abstractions` | `net10.0` | Shared engine-side abstractions (host protocols, process supervision) | Core.Contracts |
| `ZamanGames.Emulation.Adapters` | `net10.0` | One adapter per engine, plus the development test adapter | Core.Contracts, Emulation.Abstractions |
| `ZamanGames.Emulation` | `net10.0` | Composition of adapters into the runtime | Core.Contracts, Emulation.Adapters |
| `ZamanGames.Domain` | `net10.0` | Entities and value objects (games, consoles, cores, saves, storage) | nothing |
| `ZamanGames.Application` | `net10.0` | Use cases: import, scan, launch, favorites, history | Domain, Core.Contracts |
| `ZamanGames.Infrastructure` | `net10.0` | File system, storage locations, downloads, settings persistence | Domain, Application, Database |
| `ZamanGames.Database` | `net10.0` | SQLite schema, EF Core context, migrations | Domain |
| `ZamanGames.Controllers` | `net10.0` | Controller abstraction and profiles (XInput/DirectInput behind interfaces) | Core.Contracts |
| `ZamanGames.Metadata` | `net10.0` | Artwork and metadata providers, caching | Domain |
| `ZamanGames.Localization` | `net10.0` | Arabic/English resources, formatting, RTL rules | nothing |
| `ZamanGames.Diagnostics` | `net10.0` | Structured logging, health checks, error codes with Arabic+English text | nothing |
| `ZamanGames.Tests` | `net10.0` | Automated tests. Runs on Linux CI and on Windows | all `net10.0` projects |

Everything except `ZamanGames.App` targets plain `net10.0` on purpose: the whole
runtime, the database and the use cases must be testable on a Linux build agent.
Only the WPF shell is Windows-bound.

## 3. Why the frontend cannot crash with an engine

Engines run outside the frontend process (see `ZAMAN_CORE_ARCHITECTURE.md` §5).
The runtime supervises them, detects unexpected termination, and reports a typed
failure. The UI stays responsive because every launch is asynchronous and every
engine failure is an event, not an exception on the UI thread.

## 4. Data ownership

- `ZamanGames.Database` owns the library, cores registry, profiles, play history,
  saves index, storage locations, settings.
- Engines own nothing that matters to the user: saves and states are written to
  directories Zaman Core assigns per game.
- Artwork and metadata caches are disposable; losing them never loses library records.

## 5. Non-goals for V1

- No bundling of ROMs, BIOS files, firmware, keys or proprietary system files.
- No PS4, PS5, Switch, Xbox One or Xbox Series X/S (excluded by product scope).
- No claim of support for a system before a real game has run through the pipeline.

## 6. Build reality (measured)

- `dotnet build ZamanGames.slnx -c Release` on a 1 vCPU Linux agent: 8 s, 0 warnings, 0 errors.
- `dotnet test`: 6 tests, 6 passed, 3 s.
- The WPF app compiles on Linux via `EnableWindowsTargeting`; running it needs Windows
  (Wine is used for layout/RTL spot checks only, never as an acceptance gate).
