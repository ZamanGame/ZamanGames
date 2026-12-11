# UI Design System

> ملخص بالعربي: هوية واحدة، ستة ثيمات، عربي RTL افتراضي، ألوان مائية هادية من غير بهرجة، ومفيش شكل "تطبيق AI". كل الألوان والمسافات والخطوط من tokens، ومفيش لون مكتوب بالكود.

## 1. Principles

1. Looks like a real commercial desktop gaming product, not a generated template.
2. No neon clutter, no random decorative shapes, no gradient noise, no emoji icons.
3. One visual language across all 18 screens: same card shape, same spacing, same type scale.
4. Every screen must survive 1366x768, 1920x1080, 2560x1440 and 3840x2160 without breaking.
5. Arabic is the default. RTL is a first-class layout, not a mirror hack.

## 2. Design tokens

Tokens are the only source of colour, spacing, radius, elevation and type. A theme is a
token set; switching a theme swaps the set, never the layout. See `design/tokens.json`.

### 2.1 Theme palettes (exact, from the product directive)

| # | Theme | Background | Primary | Secondary | Accent |
|---|---|---|---|---|---|
| 1 | Cyber Gaming (default) | `#080B16` | `#176BFF` | `#8B5CF6` | `#00E5FF` |
| 2 | PlayStation Classic | `#101820` | `#003791` | `#0070D1` | `#B8C5D6` |
| 3 | Retro Arcade | `#100D0D` | `#E63946` | `#FF8C42` | `#FFD166` |
| 4 | Premium Gaming | `#101714` | `#174D38` | `#22C55E` | `#D4AF37` |
| 5 | Neon Purple | `#0D0818` | `#6D28D9` | `#A855F7` | `#EC4899` |
| 6 | Modern Minimal | `#181A1F` | `#343A40` | `#00B8A9` | `#FF784F` |

Text is white on all themes, with a muted variant at 70% opacity for secondary text and
50% for disabled. Surfaces derive from the background by fixed elevation steps so contrast
is predictable across themes.

### 2.2 Spacing scale

`4, 8, 12, 16, 24, 32, 48, 64` logical pixels. No arbitrary values.

### 2.3 Radius and elevation

Radius: `8` (controls), `12` (cards), `20` (sheets), `999` (pills).
Elevation: three levels only; a shadow never substitutes for a border.

### 2.4 Typography

- Arabic: "Noto Sans Arabic" first, then "Segoe UI", then system fallback. Numerals follow
  the user's locale formatting, never hardcoded Latin digits.
- Latin: "Segoe UI Variable", then "Segoe UI".
- Scale: Display 34/40, Title 24/32, Subtitle 18/26, Body 15/24, Caption 13/18.
- Line height never below 1.4 for Arabic.

### 2.5 Iconography

One line-icon set, 1.5px stroke, 20px default, 24px in navigation. No emoji as UI icons.

## 3. Component inventory

`Card` (game, console, core), `ShelfRow`, `NavRail`, `PageHeader`, `SearchBar`, `FilterChip`,
`SegmentedControl`, `ProgressCard`, `StatusPill`, `Dialog`, `Toast`, `EmptyState`,
`ErrorPanel` (code + Arabic/English corrective action), `DataTable`, `SettingsRow`,
`PathPicker`, `ThemeSwatch`, `ControllerDiagram`, `SaveList`, `CoreHealthBadge`.

Rules: every interactive element has hover, focus, pressed and disabled states; focus is
visible for keyboard use; every list virtualises; no animation longer than 200 ms except
the launch screen progress.

## 4. The 18 screens

| # | Screen | Purpose | Key elements |
|---|---|---|---|
| 1 | Splash | Brand, version, first paint | Logo, version, single progress line |
| 2 | First-Run Setup | Language, theme, storage roots, controller check | 4 steps, skippable, never blocks the library |
| 3 | Home Dashboard | Continue playing, recently played, per-console shelves | Real DB data only |
| 4 | Game Library | All games with search/filter/sort | Grid and list, virtualised |
| 5 | Console Explorer | Browse by system, statuses shown honestly | System cards with Supported/In Development |
| 6 | Arcade Center | Arcade-focused entry | Real arcade library only |
| 7 | Retro Gaming | Classic computers and older systems | Real library only |
| 8 | Favorites | User-curated | Empty state explains how to add |
| 9 | Recently Played | Play history | Session length, last played |
| 10 | Game Details | Artwork, metadata, launch, per-game settings | Launch button with real state |
| 11 | Emulator Manager | Engines installed, versions, updates | License and source per engine |
| 12 | Core Manager | Cores, versions, systems, health, per-game mapping | Health badge, dependency view |
| 13 | Controller Center | Devices, mapping, dead zones, test | Live input test |
| 14 | Save Manager | In-game saves and states, backup/restore | Clear separation of the two kinds |
| 15 | Downloads and Components | Queued downloads, progress, cancel | Never silent |
| 16 | Diagnostics | Problems with codes and fixes | Arabic and English actions |
| 17 | Settings | Storage, themes, language, launch behaviour | Path pickers per data type |
| 18 | About | Version, license, credits, third-party notices | Links to notices |

## 5. Launch experience

One click on a game card opens a single full-screen "preparing" surface showing the real
pipeline stage, a progress bar and remaining time. It never flickers, never minimises and
never shows a second window. It closes by itself when the engine reports running, and the
game takes the screen.

## 6. Accessibility and correctness

- Keyboard reachable everywhere; visible focus ring in every theme.
- Contrast: body text at least 4.5:1 against its surface in all six themes.
- Arabic shaping and bidi verified on real screenshots before a screen is accepted.
- No string literals in views; all text comes from `ZamanGames.Localization`.
