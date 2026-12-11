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

## Status

Phase 0 (product foundation: architecture, core contracts, database design, UI
design system, repository) is in progress. The full documentation set lands as
Phase 0 completes; see `DEVELOPMENT_STATUS.md` for the current state.

## License

MIT - see [LICENSE](LICENSE). Copyright (c) 2026 Sana Software / سنا للبرمجيات.

ZamanGames does not bundle or distribute ROMs, commercial games, BIOS files,
firmware, encryption keys or proprietary system files. Users supply files they
are legally entitled to use. Third-party engine licenses are documented in
`THIRD_PARTY_LICENSES.md`.
