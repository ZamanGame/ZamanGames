# Development Status

Updated: 2026-12-11 22:25 EET. Source of truth for code: GitLab. GitHub is a private mirror
used only to run Windows jobs (nothing has run there yet).

## What works today, and how it was verified

| Area | State | Evidence |
|---|---|---|
| Solution | 16 projects, only the WPF shell is Windows-bound | `dotnet build ZamanGames.slnx -c Release`: 0 warnings, 0 errors, 8-12 s on a 1 vCPU Linux agent |
| Automated tests | 125 tests | `dotnet test`: 125 passed, 0 failed, 6 s |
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
| Scan progress and cancel | The library shows an indeterminate progress bar, a live file counter and a cancel button while a folder is scanned; scan, import and the missing-file check run off the UI thread | 47 tests at the time; both states captured in the running app: the counter advanced 597 -> 9533 on a 12,000-file folder, and cancelling reported "nothing was added" |
| Arcade and eras sections | Two new screens built from real library rows: «ألعاب الأركيد» lists arcade games (honest empty state at 0) and «زمن الألعاب» is the library as a timeline of consoles in catalog order with counts and the first four titles | 6 tests (173 total); both screens opened in the running app: eras showed `6 ألعاب على 4 أجهزة` with PlayStation, PlayStation 3, Game Boy and Game Boy Advance, arcade showed `0 لعبة` and its empty state |
| Counted phrases | Arabic counts follow the language's own grammar (one, dual, 3-10, 11+) instead of a number beside a plural noun | 13 tests; the screens read `6 ألعاب على 4 أجهزة`, `لعبة واحدة`, `3 ألعاب` |
| Third system: Genesis | Genesis Plus GX runs the SGDK demo from the library: 482 frames at 59.9 fps, and the console moved to supported on that evidence | Verified in the app; the consoles screen shows ميجا درايف «مدعوم» |
| Audio failure, said precisely | The sink counts waveOut devices before opening: zero devices reads «مفيش جهاز صوت على الجهاز ده», a device that refuses still reads its code | 2 tests (188 total); the app showed the new line on this machine |
| Second and third systems | SNES (Snes9x) and NES (FCEUmm) each load a real game and deliver frames through the product's session; the core table now recognises 41 core ids across the catalog | 179 tests; Windows DLLs run under Wine, frames kept as images. Mesen crashes in its own setup and is not offered for NES |
| Evidence-backed support status | A real run writes a verification row (game, core, frames, rate, time) and that row is what moves a console to Supported; a run under 60 frames is refused | 6 tests (186 total); in the app a NES run recorded 725 frames and the consoles screen showed نينتندو «مدعوم» while the rest stayed «مخطط» |
| State slots | The game screen offers four state slots with the selected slot's date and size, and a delete that leaves the battery save alone | 9 store tests (153 total); in the running app the slot line read `12/11/2026 9:36 · 202,816 بايت` after a save |
| Controllers | `ControllerProfileService` resolves the mapping for a game at three levels (this game, then its console, then global), reads it as key-to-button pairs and refuses to half-apply a profile whose JSON cannot be read; the game screen names the level in force | 8 tests (153 total); in the running app with a console profile in the database the panel read `التحكم: خريطة الجهاز` instead of the default |
| Open sessions | A play session left open by a killed app is closed on the next start with its real duration and the reason recorded | 2 tests; in the running app the log said `closed 4 play sessions left open` and the history changed from "still open" to 16, 41 and 44 minutes |
| Saves | `SaveDataStore` keeps one battery save and per-slot state snapshots per game, copying the previous file to `.bak` before every write and never deleting a battery save from a cleanup path; the session reads the battery save out of the core and puts it back before the first frame, and makes/restores state snapshots through `retro_serialize` | 9 tests (143 total); in the running app (Wine) «حفظ الحالة» wrote **202,816 bytes** and the panel said so, and «تحميل الحالة» reported the state was loaded while the game kept running (467 then 588 frames at 59.7-59.8 fps) |
| **Real Windows: the app's own pieces play a game** | Run #36: the published app's `--play-test` mode played Libbet for three seconds through the keyboard source, the waveOut sink, the session and the paced run loop, wrote its numbers to the log and exited 0 | Run #36, 2 min 58 s, green, step 11 "App play-test". Under Wine the same mode reports frames=180, rate=59.7 against the core's 59.73, audio refused with `waveOut 2` and a clean exit |
| **Real Windows: a real game through the pipeline** | GitHub Actions `windows-latest` run #34: the Windows mGBA core loaded **Libbet v0.08**, delivered **600 frames at 160x144**, produced **1,318,400 audio frames**, polled input **600 times**, wrote the last frame as an image, and the step fails the job unless every one of those is true | Run #34, 2 min 32 s, green: https://github.com/ZamanGame/ZamanGames/actions/runs/48851831834 - step 10 "Real core on Windows". This is the Phase 6 acceptance gate: real Windows machine, real core, real ROM, our own code |
| **A real game running in the app window** | A Play button on the game details page picks the core for the game's system from the cores folder, loads the game and runs it on a paced loop; the page shows the picture, the real frame count, the real rate against the core's own rate, the audio counts and a stop button. In the running app (Wine) Libbet ran at **59.8-59.9 fps against the core's 59.73**, 348 then 408 frames, and pressing X moved it from the copyright screen to the title screen | Screenshots `zaman-play-running.png` (copyright screen, 348 frames) and `zaman-play-key.png` (title screen after a key press, 408 frames). Still Wine, and the sound device is absent there (`waveOut 2`) |
| **First real core (Linux)** | mGBA from the libretro nightly build ran **Libbet and the Magic Floor v0.08** (a freely redistributable homebrew Game Boy game) through `LibretroSession` on this machine: 600 frames delivered at 160x144, 84 of them different from each other, 1,318,400 audio frames produced, 600 input polls, and the last frame converted by our own converter and saved as an image showing the game's title screen | `scripts/verify-real-core.sh`; the picture is `zaman-real-core-libbet.png`. This is a **Linux build of the core on Linux**, not the Windows core on Windows: the Windows run is the acceptance gate and has not happened yet |
| **Windows build of the first real core** | The **Windows** mGBA DLL (libretro nightly, win x86_64) ran the same ROM through the same session under Wine: 600 frames at 160x144, 84 distinct, 1,318,400 audio frames, 600 input polls, identical to the Linux run, and the saved last frame shows the same title screen | `scripts/verify-real-core-windows.sh`; picture `zaman-real-core-libbet-windows.png`. Still **Wine, not a real Windows machine** |
| Input | `RetroPadState` (16-bit pad), `RetroPadKeyMap` (default bindings), `KeyboardInputSource`, `LibretroInputRouter` answering both `retro_input_poll` and `retro_input_state`, including the whole-pad bitmask | 15 tests; a compiled fake core confirms the frontend answers the buttons it was given (272 = A+Up, then 0 after release); the control center shows `A` when X is held and `Up + A` when Up is also held (zaman-cc3-keyx.png, zaman-cc3-both.png) |
| Audio | `AudioRingBuffer`, `StreamingResampler`, `AudioOutput` with its own drain thread, `IAudioSink` with a waveOut implementation, and a device probe for the control center | 13 tests; the native check drives 4 frames of 735 batch frames plus 4 single samples through the real callbacks and the frontend received exactly 2944 frames; **no sound has been heard**: this machine has no audio device, and the app reports `مخرج الصوت مش متاح` with the system's own message |
| Core timing | `retro_get_system_av_info` read after loading: base size, fps and sample rate | native check reads 240x160, 59.7275 fps, 32768 Hz from the fake core |
| Frame conversion and surface | `LibretroFrameConverter` converts 0RGB1555, RGB565 and XRGB8888 to BGRA32 with the core's pitch respected; the session raises `FrameReady` for every frame; `FrameSurface` draws it into one `WriteableBitmap` per frame size | 10 tests (97 total) for the colour maths and the test pattern; the control center draws the pattern in the running app (zaman-frame-surface3.png), labelled as a display self-check, not a game |
| libretro environment | `LibretroEnvironment` answers the directory, can-dupe, language, pixel-format, core-options and shutdown calls with real values, records every command it declines, and keeps each core option at the core's own default until it is set | 2 tests (87 total), plus the session test asserting the fake core's RGB565 request is accepted and its non-zero frame arrives; the variable test caught the real in/out pointer semantics of GET_VARIABLE |
| libretro session and adapter | `LibretroSession` registers the six callbacks a frontend must provide, inits, loads a game, runs frames and tears down; `LibretroCoreAdapter` reports health from the probe and refuses a launch it cannot start, and `LibretroLaunchSession` reports Running only after the core accepted the game | 4 tests (85 total) with the fake core: 3 frames delivered, 48 audio frames, a 320x240 frame of the declared pitch, and the adapter refusing a missing game and an unhealthy core |
| libretro probe | `LibretroCoreProbe` loads a core, calls `retro_api_version` and `retro_get_system_info`, reads the name, version, valid extensions and the two flags, then unloads it; every failure has a named reason | 5 tests (81 total), including a fake two-function core compiled from C in the test run that comes back `Verified` with the identity it declares; the assertion was proven able to fail by breaking the expected name once |
| Control center (diagnostics) | `DiagnosticsService` checks the data folder, the database, the storage roots, the cores folder, free disk space and missing library files, and reports ok / warning / failed instead of throwing; `CoreDiscoveryService` finds libretro cores, hashes them and names the known ones | 12 tests (76 total) + the screen opened in the running app: "7 checks: 4 ok, 3 warnings, 0 failed" naming the missing cores folder and 3 missing files |
| Re-attach after a move | The file check searches the other tracked roots by name and exact size and re-attaches a game only when there is exactly one match; the status line reports checked / missing / re-attached | 3 tests (64 total) + the running app: `alpha.gba` moved to a second root, registered that root, pressed Check files -> "Checked 5, missing 4, re-attached 1 from another location", and the card lost its missing label |
| Console screen | Every system in the owner's order with its manufacturer, its library game count and its honest catalog status (supported / in development / experimental / planned), plus a summary line | 3 tests (61 total) + the screen opened in the running app: 40 systems, 3 of them holding games, PS1 first |
| Storage locations | `StorageLocationService`: add (validated, de-duplicated, first root primary), remove (never touches game rows), set primary, reachability check, and one scan across every reachable root; unreachable roots are kept and named | 9 tests (56 total) + the screen opened in the running app, a folder added through the dialog, and "Scan all" reporting `1 location: 2 new, 0 duplicates, 0 unknown` |
| Play history | `PlayHistoryService` records start and end of a session; the details panel lists recent plays, newest first, with an honest empty state | 4 tests + both states verified in the running app |
| Favorites | Star on each card, toggled in place, plus a favorites-only filter; stored in `GameFavorites` so the game row is never rewritten | 4 tests + toggled in the running app and verified to survive a restart |
| Missing files | `Check files` sets `MissingFile` on games whose file is gone, never deletes rows; relocation re-points a record to a moved file | 4 tests + the button clicked in the running app: 3 seeded games reported missing, each card showed the red `الملف ناقص` label |
| Linux CI | Restore, build, test on .NET 10 | Two pipelines passed (1 min 25 s, 1 min 30 s) |
| Windows CI | Real `windows-latest` job: scan, build, 39/39 tests, publish, self-test | Run #8 green in 1 min 45 s, https://github.com/ZamanGame/ZamanGames/actions/runs/48800509617 |

## Native ABI check (not part of the suite)

`scripts/verify-native-abi.sh` compiles `tests/fixtures/fake-libretro-core.c` with `gcc` and drives
it through the real `LibretroSession`: input answers, audio counts, video size, timing. 19 checks,
all passing on 2026-12-11. It needs a C compiler and runs on Linux; the automated suite does not
depend on it, and it says nothing about any real emulator.

## Where each claim was verified

**On real Windows** (GitHub `windows-latest`, run #8): restore, build, publish, all 39 tests,
the database creation and the self-test.

**Never from CI, for the machine.** A build agent is Windows, but it is not the machine the app
ships to. Since `e0b412a` such a run records `VerificationEnvironment.Ci`, which can never set a
console to `Supported`; the rule is permanent (owner decision, 2026-12-12): «مدعوم» means a real
session on the user's own machine, which is what the core self-check does when the app runs there.
**A green CI step is evidence about the path, never about the machine.** This was KI-03: before the
fix, a runner answered "Windows" to the environment check and could write the same proof row the
owner's machine writes.

**Only on Linux under Wine** (screenshots): everything visual - the shell, themes, RTL/LTR,
the first-run wizard, the library grid, the header layout, the details panel. Wine proves the
process starts, reads its data and renders Arabic and English; it does **not** prove Windows
font rendering, DPI, GPU behaviour, controller input or installer behaviour, and no audio device exists on the build machine. No visual claim in
this file is Windows-verified, and the app still has no real emulator core.

## Blocked

- **Windows verification lane.** Unblocked: the mirror is public permanently (owner decision
  2026-12-11 15:59) and the workflow runs on push to `main` and on pull requests. First green
  run: #8, 1 min 45 s, 39/39 tests.

## Open risks

- Engine licenses are unverified; DuckStation's reported non-commercial terms may force a change
  of the PS1 candidate. See `EMULATOR_INTEGRATION.md`.
- No real emulator is integrated; the launch pipeline is proven against a development adapter.

## Next actionable tasks

1. Phase 6: a renderer and audio output on top of the headless session, so a real core's frames
   reach the screen; then the first real core through the launch pipeline.
2. Phase 4 leftover: a launch-time re-check of the root a game lives on (needs the launch
   button, which does not exist yet).
3. Phase 6: the first real core through the launch pipeline.

## Core manager screen (verified in Wine)

The sidebar's «مدير الكورات» has a handler and a screen that lists the core files actually in
`<data>/cores`, each with its file name, core id, size in MB, and the consoles a real session has
proved it on (counted from `CoreVerifications`). A core nothing has run says «لسه ما اتأكدش على أي
نظام» instead of looking ready.

Seen in the running app (Wine, 01:39): title «الكورات المثبتة على الجهاز», «عدد الكورات: 5», and one
card per core file with its real size from disk: `fceumm_libretro.dll` 4.0 MB «اتأكدت منه على نظام
واحد», `flycast_libretro.dll` 21.7 MB «اتأكدت منه على 4 أنظمة», `genesis_plus_gx_libretro.dll` 8.5 MB
«اتأكدت منه على نظام واحد», `mgba_libretro.dll` 2.9 MB «لسه ما اتأكدش على أي نظام». The counts match the
`CoreVerifications` rows in the same database, and the RTL layout is correct.

What this does not prove: it was Wine, not a Windows machine, so it proves the data, the wording and
the layout, not native WPF rendering. The list scrolls; only the first four cards were on screen.

## The native proof gate (2026-12-12)

`CoreVerifications` rows carry an environment, and only a `WindowsNative` row can make a console
`Supported`. A row from Wine, from Linux, or from a build agent (`Ci`) cannot, and
`ApplyAsync` demotes a console whose only rows are from those environments - it runs on
`MainWindow.OnLoaded`, so an older database corrects itself instead of keeping a claim it never
earned. The migration `20261211234130_VerificationEnvironment` marked every pre-existing row `Wine`
and demoted with it.

The self-check is how a machine earns that row: `CoreSelfCheckService` runs one core at a time in a
child process (`--verify-core`), five seconds after the window goes idle, once per core, with a ten
minute timeout that counts as "retry later", not as failure. It is gated to native Windows;
`ZAMAN_SELF_CHECK=force` exists for diagnostics only. Under Wine with the force switch it logged
`core proved itself on this machine: core=fceumm console=nes` and the row showed
«بيفحص نفسه على جهازك…» while it ran.

## The core manager screen, measured rather than eyeballed (2026-12-12)

The screen reports its own layout next to the picture it draws, and the CI job prints those numbers
as an annotation, so a layout claim can be checked from text:

    core list: elements=8 cards=5 cardHeight=134.7 slot=746 viewport=680.4 total=815 fittedElements=7 clipped=False

`--screenshot-cores <png> [WxH]` draws the screen with Windows' own WPF and writes that line to
`<png>.txt`. The optional `WxH` exists so the case where the cards do not all fit can be reproduced
on demand. The list is sized to the cards that actually fit, counted one by one because a card whose
text wraps is taller than its neighbours, and the available height is read from the page host so
writing the height cannot feed back into the measurement that produced it. Verified under Wine at
three window heights with content (815) taller than the space - 1400x560 (viewport 411), 1400x700
(545.7), 1400x820 (680.4) - `clipped=False` at all three; before the change it was `True` and the
last card was sliced.

What this does not prove: `RenderTargetBitmap` under Wine mirrors Arabic text, so those PNGs are not
visual evidence of anything. The pixels that count are the ones CI draws on Windows
(`core manager screenshot on Windows`, 24324 bytes on the run for a3b5867).

## Whole rows on every list (2026-12-12)

The same fault appeared on three screens - a row sliced at the bottom edge, which reads as a drawing
fault rather than as "there is more below" - and each is now sized to a whole number of rows and
reports its own numbers:

    library grid:  cards=11 rowHeight=308 viewport=616 wholeRows=2 remainder=0 clipped=False
    console list:  rows=40  rowHeight=58  viewport=580 wholeRows=10 remainder=0 clipped=False
    core list:     elements=8 cards=5 cardHeight=134.7 slot=746 viewport=680.4 fittedElements=7 clipped=False

Verified under Wine at 1400x560, 1400x700 and 1400x820 with more content than fits: `remainder=0`
(and `clipped=False`) on all three at all three heights. The console list had been snapping to a
constant of 40 while each row really occupies 58 - the row's own margins were outside the constant -
so it still cut a row by 28 pixels; it measures the row it actually has now. The core list counts its
cards one at a time because a card whose text wraps is taller than its neighbours.

Screenshots of these numbers can be produced on demand: `--screenshot-library`, `--screenshot-consoles`
and `--screenshot-cores`, each writing a PNG plus a `<png>.txt` with the line above. The PNGs drawn by
`RenderTargetBitmap` under Wine mirror Arabic text, so they are geometry evidence, not visual proof;
the pixels that count come from the same modes on the Windows runner.

## Test count

236 tests, all passing on Linux (2026-12-12). The suite covers the session pipeline, the declined
command list under concurrent access (KI-01), the verification environment gate, the self-check
plan and run, the counted Arabic phrases, and the storage and library rules.

## PS1 firmware: OpenBIOS, built from source (owner decision 2026-12-12)

The PlayStation cannot boot without a firmware image, and the project never downloads or bundles
Sony's. The owner chose OpenBIOS - the free reimplementation in `grumpycoders/pcsx-redux` - over the
alternatives (a 32-bit HLE core with known compatibility gaps, or asking the user for their own BIOS
file), because PS1 has to work on first run with no action from the user.

The build runs in the workflow's own `openbios` job on `ubuntu-latest`, which has docker, so nothing
has to be installed on the build machine: `dockermake.sh` pulls the project's build image and runs
`make` in `src/mips/openbios`. The source is pinned to commit
`55442e5707721480b10f43ce7d8b6b4c649657b4` so the binary is reproducible, and `openbios.bin`
travels as a workflow artifact (`openbios`, 30 days) rather than living in the repository. The
Windows job downloads it and publishes its size and SHA-256 as an annotation, and says so plainly
when the artifact is missing.

**A PlayStation core boots on that image (verified under Wine, 2026-12-12).** The app copies the
bundled image into its own system directory as `OPENBIOS.BIN` - the name the PlayStation cores look
for, read out of their own binaries - and the out-of-process core host reads the same directory.
The log says `playstation firmware: installed path=...\system\OPENBIOS.BIN bytes=524288`, and
Beetle PSX (`mednafen_psx`, x64) then ran a session on it:

    verify-core finished frames=61 rate=59.9 target=59.94 audioOpen=False litBytes=691447
    pictureBytes=1344000 console=ps1 recorded=True refused=- becameSupported=False

No BIOS error, and 691447 bytes of lit pixels means the firmware's own screen was drawn, not a black
frame. `becameSupported=False` is correct and intended: that run was Wine, not the user's machine.

What this does not prove: the content was a 2352-byte placeholder, not a game. It proves the core
boots on OpenBIOS and delivers frames; it does not prove a PlayStation game runs. That needs a real
homebrew PS-EXE and a native Windows session through the same proof gate. Both are now wired: the
workflow's `ps1-content` job installs `gcc-mipsel-linux-gnu`, builds the MIT `spicyjpeg/ps1-bare-metal`
examples at pinned commit `8acb8d09e98b216e9a2e8d78d390f5c2da16b9a9`, and uploads `hello.ps-exe`; the
Windows job runs it on `mednafen_psx` over the OpenBIOS image and publishes the firmware line and the
session numbers as annotations. The step is advisory on purpose: a PS1 pass there says the firmware
boots and a program runs on it, never that the console is supported.

**A PlayStation program ran on Windows on that firmware (2026-12-12).** The workflow builds the
firmware, builds a homebrew PS-EXE from MIT source (`spicyjpeg/ps1-bare-metal`, converted by the
project's own `convertExecutable.py` into the `.psexe` format a PlayStation loads), ships both, and
runs the program through the same gate as every other core. The Windows runner's own numbers:

    ps1 firmware: playstation firmware: already installed path=...\system\OPENBIOS.BIN bytes=524288
    ps1 content: example01_basicGraphics.psexe 4096 bytes
    ps1 verify-core finished frames=305 rate=59.9 target=59.94 audioOpen=False litBytes=702407
        pictureBytes=1344000 console=ps1 recorded=True refused=- becameSupported=False

So: the app places the firmware itself, the core finds it, and a real program runs at full speed with
no Sony file anywhere and no action from the user. The program is named in the report next to the
numbers, and the step is repeated across runs: three consecutive runs ran a PlayStation program to
completion (305, 306 and 305 frames at 59.9 per second).

One caution about the numbers: `litBytes` is dominated by the firmware's own boot screen, so it does
not by itself prove the loaded program drew anything. What it proves is that the core accepted the
PS-EXE, booted the firmware and delivered a full session at the console's frame rate. `becameSupported=False` is correct - a build agent
never proves the user's machine.

What this does not prove: the program is a homebrew example, not a commercial game, and the run is a
build agent. PlayStation still reaches «مدعوم» only from a session on the owner's own machine.

Status: the build job exists and is the next thing to watch. The application does not consume the
image yet - that needs the PS1 core integration (a PS1 core that reads its firmware from the session
system directory, the image placed under the name that core looks for, and the same proof gate as
every other core: a real session plus a `CoreVerifications` row on the user's own machine).
