# ZamanGames / ألعاب زمان

Your Ultimate Retro & Multi-Console Gaming Hub.

A Windows 10/11 desktop platform for retro and multi-console gaming, built on a
three-layer architecture:

    Frontend  ->  Zaman Core  ->  Emulation Cores  ->  Games

- **Frontend** (C# / WPF / MVVM): dashboard, library, console explorer, core
  manager, controller center, save manager, settings. No emulator-specific logic.
- **Zaman Core** (C#): core registry and discovery, core selection, lifecycle,
  configuration, input routing, save and save-state integration, diagnostics, and
  a stable versioned API for the frontend.
- **Emulation Cores**: third-party open-source engines behind adapters, plus
  original ZamanGames technology over time.

## Repository visibility

This GitHub repository (`ZamanGame/ZamanGames`) is **public**: it is the public mirror and the
Windows build lane. The source of truth is the private GitLab repository
`gitlab.com/zamangames1/zamangames`. Nothing here is a secret: the automated security scan in
CI (`scripts/security-scan.sh`) fails the build if a credential, a personal email address or a
machine-specific path ever reaches the tree or the history.

## Repository layout

```
src/   16 projects: App (WPF) plus the platform-neutral runtime, domain, data and services
tests/ automated tests (run on Linux CI and on Windows)
docs/  architecture, decisions, schema, integration guides, status and release docs
```

Only `ZamanGames.App` is Windows-bound. Everything else targets plain `net10.0` so the
runtime, the database and the use cases are testable on a Linux build agent.

## Build

```bash
dotnet build ZamanGames.slnx -c Release
dotnet test  ZamanGames.slnx -c Release
```

The WPF shell compiles on Linux via `EnableWindowsTargeting`; running it requires Windows.

## Documentation

| Document | Contents |
|---|---|
| [ARCHITECTURE.md](docs/ARCHITECTURE.md) | Layers, projects, rules, data ownership |
| [ZAMAN_CORE_ARCHITECTURE.md](docs/ZAMAN_CORE_ARCHITECTURE.md) | Contracts, launch pipeline, isolation, events |
| [CORE_INTEGRATION_GUIDE.md](docs/CORE_INTEGRATION_GUIDE.md) | How to add an engine adapter |
| [EMULATOR_INTEGRATION.md](docs/EMULATOR_INTEGRATION.md) | Candidate engines and their real status |
| [DATABASE_SCHEMA.md](docs/DATABASE_SCHEMA.md) | 24 tables, indexes, ownership rules |
| [UI_DESIGN_SYSTEM.md](docs/UI_DESIGN_SYSTEM.md) | Six themes, tokens, components, 18 screens |
| [PRODUCT_REQUIREMENTS.md](docs/PRODUCT_REQUIREMENTS.md) | V1 capabilities and acceptance |
| [DEVELOPMENT_ROADMAP.md](docs/DEVELOPMENT_ROADMAP.md) | Phases 0-12 and their gates |
| [TECHNICAL_DECISIONS.md](docs/TECHNICAL_DECISIONS.md) | Every decision with its owner and reason |
| [TEST_RESULTS.md](docs/TEST_RESULTS.md) | What was actually run, with numbers |
| [KNOWN_ISSUES.md](docs/KNOWN_ISSUES.md) | Limitations and risks, stated plainly |
| [BUILD_AND_RELEASE.md](docs/BUILD_AND_RELEASE.md) | Build, publish, installer, release gate |
| [DEVELOPMENT_STATUS.md](docs/DEVELOPMENT_STATUS.md) | Current state and next task |

## License

MIT - see [LICENSE](LICENSE). Copyright (c) 2026 Sana Software / سنا للبرمجيات.

ZamanGames is free and open source: no paid tier, nothing sold, and the code stays public on
GitHub. Cores are picked by which one works best, not by which licence is easiest (owner
decision 2026-12-11 18:27, TD-019); the licence of every core is still recorded for the public
record in [THIRD_PARTY_LICENSES.md](docs/THIRD_PARTY_LICENSES.md).

ZamanGames does not bundle or distribute ROMs, commercial games, BIOS files,
firmware, encryption keys or proprietary system files. Users supply files they
are legally entitled to use. Third-party engine licenses are documented in
[THIRD_PARTY_LICENSES.md](docs/THIRD_PARTY_LICENSES.md).
