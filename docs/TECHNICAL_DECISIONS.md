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

## TD-013 - OpenCode measured on a real task (2026-12-11)
Owner instruction: OpenCode is the working tool for code teams, so it must be measured, not
assumed. Two attempts were made on the same bounded task (write `FirstRunWindow.xaml`, no
repository exploration, exact element names supplied in the prompt), using
`opencode run --model opencode/deepseek-v4.1-flash-free`.

| Attempt | Prompt shape | Wall time | Output |
|---|---|---|---|
| 1 | "read these files first, then create two files" | 105 s, killed by the session limit | 0 files; it spent the whole window grepping the repository and never wrote |
| 2 | "do not read any files, write exactly this file from the contract in this prompt" | 120 s, killed | 1 file, 110 lines, written at the very end of the window: all 15 required `x:Name` elements present, 21 `DynamicResource` uses, no hardcoded colour, 4 click handlers named exactly as specified |

Conclusion: the model can produce a contract-following WPF file, but it needs about two
minutes per file and it overshoots any shorter window, which does not fit a 35-minute work
session that also builds, tests and verifies visually. The screen was therefore written
directly and OpenCode's file kept as evidence. Next attempt, when there is a longer window:
a stronger free model, one file per invocation, and a 6-minute budget.

## TD-015 - Cores only: libretro is the only loading path (2026-12-11, owner instruction)
Owner instruction, delivered twice on 2026-12-11 at 16:09 and 16:10 EET:
"انت هتشتغل على الكورز، مالكش دعوة بالإيموليتورز. اشتغل على الكورز مش محتاجين إيموليتورز."
(Work on the cores. You have nothing to do with emulators. Work on the cores, we do not need
emulators.)

What this fixes for the project:

1. **libretro cores only.** Zaman Core loads a core library (`.dll`) through the libretro API.
   There is no standalone-emulator launch path and no `ProcessAdapter`: the app never starts
   another emulator program and never drives it through a command line.
2. **Every V1 engine must exist as a libretro core.** An engine that has no usable libretro
   core is marked "not available" for that system, or the system gets a different core. A
   standalone emulator is never the fallback.
3. **The development test adapter stays.** It is clearly labelled as development-only and is
   the proof of the launch pipeline until the first real core is integrated.
4. **Licensing decides which core, not which emulator.** When a core's licence is
   non-commercial (DuckStation is the known case) the system gets an alternative core that is
   redistributable, not a standalone emulator with the same engine.
   *Superseded on 2026-12-11 18:27 by TD-019: the owner made the product free, open source and
   non-commercial, so the licence is recorded and no longer selects the core.*
5. **Phases 5 and 6 are planned on this basis.** Core discovery, download, verification and
   the launch pipeline are libretro-core operations; no engine-specific process management is
   designed.

The owner's words are the authority for this decision. Earlier documents that described a
`ProcessAdapter` per engine are superseded from this date.

## TD-016 - The GitHub mirror is public for good (2026-12-11, owner decision)
Owner decision on 2026-12-11 15:59 EET: "خلي عام علي طول" (keep it public permanently). This
supersedes the temporary public-during-a-run plan in TD-011.

- `github.com/ZamanGame/ZamanGames` is public permanently and is never returned to private.
- Public repositories do not consume the free Actions allowance, so the Windows lane is free
  and no longer competes with the previous project's usage.
- The workflow runs on pushes to `main` and on pull requests. Manual dispatch stays available.
- GitLab (`zamangames1/zamangames`) remains the private source of truth.
- Every push passes `scripts/security-scan.sh` in both CI systems, and a finding fails the
  build. There are no exceptions: anything that must stay secret cannot go in the repository.
- The commit identity `Zaman Games <zamangames.eg@gmail.com>` is the project address published
  on the website, so it stays.

## TD-017 - The library lives on roots, and a missing drive is not an empty library (2026-12-11)
Phase 4 asks for configurable storage and external drives. The shape chosen:

1. **A root is a row in `StorageLocations`.** Kind, path, priority, primary flag, availability
   flag and the time it was last checked. Adding a root validates that the folder exists and
   refuses a path that is already tracked (case-insensitive, trailing separator ignored).
2. **Exactly one root per kind is primary.** The first root added becomes primary; removing the
   primary promotes the lowest-priority remaining root, so the app never ends up without one.
3. **An unreachable root is kept, never deleted.** A USB drive that is not plugged in is marked
   `IsAvailable = false` with a check timestamp. Its games keep their records and their status;
   the library never reports them as zero games, and nothing is removed from disk or database.
4. **Removing a root removes the root only.** Game rows, play history and favorites are never
   deleted because a location stopped being tracked. Losing a root must not lose the library.
5. **One scan covers every reachable root.** `ScanAllAsync` walks the roots in primary-first
   order, imports what it finds (the same importer the library uses, so de-duplication is
   shared), and returns the list of roots it could not reach so the UI can name them.

The screen is reached from the library header rather than the navigation rail, because the
owner's navigation list is fixed and storage belongs to the library, not to a new top-level
section.

## TD-018 - A missing file is re-attached only on one unambiguous match (2026-12-11)
An external drive often comes back under a different letter, so a game that was fine yesterday
reads as missing today. The file check now looks for the game's file name inside the other
tracked roots:

1. **A candidate must match the file name and, when the size is known, the exact size.** A
   same-named different game is never offered.
2. **Only a single candidate is re-attached automatically.** The app changes the library pointer
   and nothing else: no file is moved, copied or deleted.
3. **Two or more candidates are never guessed.** They are counted and reported so the user can
   pick; the status line says how many need a manual choice.
4. **The result is always stated.** The check reports "checked, missing, re-attached" so a
   re-attach is visible the moment it happens, and the card stops showing the missing label.
5. **Untracked locations are not searched.** The search covers only roots the user registered,
   so the app never wanders the disk on its own.

## TD-019 - The licence is not how a core is chosen (2026-12-11, owner decision)
Owner decision on 2026-12-11 18:27 EET, relayed from three voice messages: the product is not
commercial, it is free, open source, and the code is public on GitHub, with no monopoly and no
selling. Licensing therefore stops being a selection criterion.

- **A core is chosen by what works, not by its licence.** The best-working libretro core for a
  system wins; a permissive licence is not a tie-breaker and a restrictive one is not a reason to
  pick a worse core.
- **This supersedes point 4 of TD-015** (the rule that a non-commercial core forced an
  alternative). Points 1, 2, 3 and 5 of TD-015 stand unchanged: libretro cores only, every V1
  engine must be a libretro core or the system is marked unavailable, the development adapter
  stays, and Phases 5-6 are planned on libretro operations.
- **DuckStation is back as a PS1 candidate.** It was dropped only for its reported non-commercial
  terms; with licensing out of the criteria its libretro core is a normal candidate again, and the
  PS1 core is decided by which one works better.
- **Licences are still recorded, never used to filter.** `THIRD_PARTY_LICENSES.md` keeps the
  licence of every core the product ships or loads, because a public repository and a published
  binary must state what they contain. Recording is a fact-keeping duty, not a gate.
- **The product stays free.** MIT for this repository, no paid tier, no selling, and the code
  stays public on GitHub. The Windows mirror being public is permanent (TD-016).

## TD-020 - A core is probed, never assumed (2026-12-11)
Phase 5 needs to know whether a file in the cores folder is really a libretro core. The probe:

1. **Loads the library, calls `retro_api_version` and `retro_get_system_info`, then unloads it.**
   No callback is registered, no game is loaded, no frame is run. The probe answers "is this a
   libretro core, and what does it call itself" and nothing else.
2. **A verified core is still not a playable core.** Verification means the file answered the API
   calls with version 1. It does not mean a game runs; that only comes from a real launch.
3. **Every failure has a name.** File missing, failed to load, not a libretro core, unsupported
   API version - each is reported with the reason instead of being counted as fine.
4. **Loading a core runs code from that file.** That is inherent to a libretro frontend, so the
   probe runs only when the user opens the control center and asks for the checks; it never runs
   in the background, and it only touches files named `*_libretro.{dll,so,dylib}`.
5. **The success path is proven by a two-function fake core built from source in the test suite**
   (`tests/ZamanGames.Tests/fixtures/fake_libretro_core.c`), so no emulator is shipped or
   downloaded to test the probe.

## TD-021 - A libretro launch is headless first (2026-12-11)
The session and adapter that turn a verified core into a running one:

1. **Start, then run.** `LibretroSession.Start(gamePath)` initialises the core and loads the game
   once; `Run(frames)` only pumps frames. A core that refuses the game leaves the session
   unstarted and the reason is returned, never swallowed.
2. **State follows the core, not the request.** `LibretroLaunchSession.State` becomes `Running`
   only after the core accepted the game, and `Exited` only after the session is disposed.
3. **Headless means headless.** Frames and audio are counted, the last frame is kept in memory,
   and nothing is drawn or played. No screen, no sound, no input yet, so nothing may claim a game
   is visible or playable.
4. **An unhealthy core is refused, not tried.** The adapter probes the core before every launch
   and refuses with the probe's reason instead of failing later inside the core.
5. **Every callback delegate is kept alive by the session.** A collected thunk would let native
   code jump into freed memory; the delegates are fields of the session, which outlives the core.
6. **The success path is proven with the fake core from the test fixtures**, on Linux. The same
   code path on Windows is not yet proven, because the fixtures are built with the Linux C
   compiler; the Windows lane still only builds, tests and self-tests the app.

## TD-022 - The environment answers explicitly and records what it declines (2026-12-11)
A libretro core asks the frontend about pixel format, folders, language, core options and more
through one environment callback. Ours is a class of its own, so every answer is testable:

1. **Answered commands have real answers.** System and save directories are the app's own folders;
   the language is Arabic or English, told to the core as the libretro language enum; can-dupe is
   true; the core-options API version is 1; shutdown is honoured by a flag.
2. **The pixel format is negotiated, not assumed.** A core asks for 0RGB1555, XRGB8888 or RGB565;
   an unknown value is refused and the previous format stays, and the accepted format is readable
   by whatever renders the frames.
3. **Declined commands are recorded.** A command this frontend does not implement returns false
   *and* is remembered, so "the core wanted something we do not do" is a fact that can be shown,
   not a silent gap.
4. **Core options keep the core's own default.** On SET_VARIABLES each option takes the first value
   the core lists until the user sets another one, and GET_VARIABLE overwrites the pointer it is
   given - the core's contract, which the test now follows by writing the key back.

## TD-023 - Frames are converted in one tested place, and the drawing path has a self-check (2026-12-11)
1. **One converter, pure functions.** `LibretroFrameConverter` turns 0RGB1555, RGB565 and XRGB8888
   frames into BGRA32, reading rows with the core's own pitch so padding is skipped rather than
   drawn. It is plain maths with no window, no core and no graphics device, so it is unit-tested
   with known pixel values.
2. **The session raises every frame.** `FrameReady` hands over the raw bytes, the size, the pitch
   and the negotiated pixel format; a renderer decides what to do with them.
3. **One bitmap per size.** `FrameSurface` keeps a `WriteableBitmap` and only recreates it when the
   frame size changes, so a running core does not allocate a bitmap per frame.
4. **The drawing path is proven by a labelled test pattern.** The control center draws eight colour
   bars plus a grey ramp through the same conversion a real core's frame takes. It is labelled a
   display self-check, not a game, because no real core has produced a frame in this product yet.

## TD-024 - Input is a snapshot per frame, and the keyboard is one source among future ones (2026-12-11)
1. **The pad is a 16-bit value, not a dictionary.** `RetroPadState` holds exactly the bits libretro
   defines for a joypad, so a snapshot taken on the UI thread is copied to the emulation thread
   without a lock and without tearing.
2. **One snapshot per frame.** The core's poll callback takes the snapshot; every `input_state`
   answer in that frame reads it. A key released mid-frame cannot make the same frame see two
   different pads.
3. **Answers are explicit.** A joypad button is 1 or 0, the whole pad mask is answered because the
   frontend now tells cores it supports bitmasks, an analog axis is 0 (the keyboard is not a stick
   and a half-pressed direction would be a lie a game acts on), and an unknown port, device or
   button id is 0 rather than a guess.
4. **The keyboard is a source, not the source.** `IInputSource` is what the session reads, so a
   controller, a scripted source for tests, and the null source share one path. The default key map
   is data (`RetroPadKeyMap`), case-insensitive, and carries no UI framework dependency.
5. **A held button cannot survive losing focus.** The window releases every button when it is
   deactivated, because a key-up delivered to another window would otherwise leave the pad held.
6. **The mapping is visible while it is tested.** The control center feeds real key presses through
   the same source a core would poll and shows the button names, so "input works" is something a
   person can see rather than something the code claims.

## TD-025 - Audio never blocks the emulation thread, and a missing device is reported (2026-12-11)
1. **Two threads, one ring.** The core pushes interleaved stereo frames into a lock-free ring; a
   drain thread resamples and hands them to the device. A slow device costs sound, never frames:
   overflow is dropped and counted instead of stalling the core.
2. **The device rate is the device's answer.** The core's own rate comes from
   `retro_get_system_av_info`; the sink reports the rate it accepted; `StreamingResampler` bridges
   the two with linear interpolation that carries the last frame across batch boundaries. The
   waveOut sink falls back 44.1 kHz then 48 kHz rather than failing outright.
3. **No device is a warning, not a crash.** A refused device is recorded with the system's own
   message, the pipeline keeps running with a null sink, and the control center shows the refusal.
   Nothing in the app says sound works without a device having opened.
4. **Everything is counted.** Frames received, frames played, frames dropped and underruns are in
   `AudioOutputStats`, and the native check asserts the count the core produced equals the count
   the frontend received.

## TD-026 - A real core changed two things, and both were real defects (2026-12-11)
Running mGBA with a real Game Boy ROM through the session found two things the fake core could not:
1. **Declined commands were a list of every occurrence.** A real core asks `GET_VARIABLE_UPDATE`
   every frame, so the list grew to hundreds of entries and one question filled the screen. It is
   now a sorted set of distinct commands.
2. **`GET_VARIABLE_UPDATE` was treated as unimplemented.** Returning false there is the correct
   answer ("no option changed"), not a gap, so it is answered explicitly and not recorded.

## TD-027 - Saves are read from the core and kept with a backup (2026-12-11)
1. **The core owns the save; we copy it.** Battery save data is read through
   `retro_get_memory_data`/`retro_get_memory_size` as a copy, so a core that keeps writing cannot
   change what was read, and a save of the wrong size is refused rather than partly written.
2. **A state is whatever the core can serialise.** The size comes from `retro_serialize_size`; a
   core that cannot make one reports 0 and the button says so instead of writing an empty file.
3. **The previous file is kept as a backup.** Every write copies the existing file to `.bak` first,
   because a save lost to a crash is a lost playthrough.
4. **Deleting a state never touches the battery save.** Cleanup paths can remove snapshots; they
   cannot remove progress.
5. **A cartridge without a battery reports 0 bytes, and that is the truth.** Libbet has none, so
   the app saves nothing for it rather than writing an empty file that looks like a save.

## TD-028 - Counted phrases come from the language's grammar, not from a number glued to a noun (2026-12-11)
Arabic does not put a number next to a plural noun: one takes the singular, two takes the dual,
three to ten takes the broken plural, and eleven and above goes back to the singular. A screen that
prints "6 لعبة" is wrong Arabic, and the owner reads every word. `Localizer.Count(noun, count)`
holds the four forms per noun and picks one; an unknown noun throws instead of printing something
plausible. The section screens carry numbers, never sentences, so the wording stays in one place.

## TD-029 - The environment answers what a core asks, in the shape that core sent it (2026-12-11)
`RETRO_ENVIRONMENT_SET_CONTENT_INFO_OVERRIDE` declares the extensions as an array of strings ending
in null. Mesen sends one pipe-separated string instead, and reading that as an array follows the
letters "nes|fds|" as an address: an access violation in the frontend, which looks like a core
crash. The handler now detects the shape before it reads it, caps the array at 32 entries, and
refuses anything that looks like neither. The same pass answers `SET_CONTROLLER_INFO` (the input
router does handle controllers) and writes the value for `GET_INPUT_BITMASKS`, which used to be
answered with a yes and no number.
`GET_CORE_OPTIONS_VERSION` stays at 1: answering 0 sends a core to the older `SET_VARIABLES` path,
and Snes9x segfaults when it takes that path.

## TD-030 - A console is supported because a game ran on it, not because a table says so (2026-12-11)
`ConsoleSystems.SupportStatus` used to be a value in a source table, which meant "supported" was an
opinion someone typed. A `CoreVerifications` row now records the game, the core, the frames the core
delivered, the rate it reached and when, and that row is what moves a console to Supported. A run
shorter than sixty frames is refused with the reason, because a core that dies after two frames has
not shown it can run a game. `SystemVerificationService.ApplyAsync` re-derives the status from the
evidence, so deleting the proof takes the claim away with it.

## TD-031 - The product sets the core options that make a core run without firmware (2026-12-11)
Flycast's HLE BIOS switch (`flycast_hle_bios`) ships **disabled** and the core expects the frontend to
decide; the owner's rule is that a core runs with no external BIOS file. `CoreOptionDefaults` sets it
to enabled before the core initialises, because the option is marked "restart required". Dreamcast
therefore asks the user for nothing, and `BiosCatalog` no longer lists it.
Firmware stays the user's file where a core genuinely needs it: Beetle PSX wants one region BIOS, so
`BiosService` looks in `<data>/bios/ps1/`, names the files it is waiting for, and never downloads
anything. Source for the Flycast option and its default: the core's own `libretro_core_options.h`.

## TD-032 - Cores run out of process, because a core that faults must not end the session (2026-12-11)
A libretro core is native code from someone else. When it faults, the fault is in this process, and
the whole app goes with it: Flycast did exactly that here, and the user's window vanished with no
message. Managed code cannot catch that.

The fix, in order of work:
1. A `ZamanGames.CoreHost` console process that loads one core, runs it, and speaks a small line
   protocol over stdin/stdout: `load <core> <rom>`, `run <frames>`, `stop`. Frames and audio travel
   over a shared memory ring the host writes and the app reads; input travels the other way as a
   button bitmask per frame.
2. The app's session view talks to that host instead of loading the core. When the host exits with a
   non-zero code, the app shows one Arabic line naming the core and saying the game stopped, plus a
   button back to the library. The app itself never dies.
3. The headless check tools keep loading cores in process: they are diagnostics, and a crash there is
   a result, not a lost session.

**Status:** implemented (2026-12-11). The host ships inside the app as a hidden `--core-host` mode,
so there is one protocol implementation and no second program to locate. `CorePreflight` runs the
core once in that host before the session view opens, and the session view itself runs in the host.

What was proven on this machine (Wine, not Windows): a working core still plays through the host -
Snes9x rendered Star Wars Mode 7 at 60.1 fps with 454 frames and the app kept its own process - and a
faulting core ends only the host, leaving the app alive with one Arabic sentence and the reason.
Wine also puts up its own crash dialog for the child, which the app cannot suppress; on Windows the
child is a plain process and there is no such dialog.

One defect found and fixed while testing: a core writes its own messages on stdout (Snes9x prints
`Map_LoROMMap`), and the first version treated that line as a bad protocol answer and refused a core
that works. The client now reads until it sees a `ready` or `error` line.

## TD-033 - A core that draws with OpenGL needs a context from the frontend (2026-12-11)
Flycast does not draw into a memory buffer the way Snes9x and mGBA do. It asks the frontend for a
hardware render context (`RETRO_ENVIRONMENT_SET_HW_RENDER`) and draws through OpenGL, which is why
RetroArch on this same machine created a GL 4.5 context before it loaded Polyko.cdi and logged
`Did not load BIOS, using reios` from the core's own HLE BIOS.

**Root cause found (2026-12-11).** The crash was not the graphics context. The core asks
`RETRO_ENVIRONMENT_GET_DISK_CONTROL_INTERFACE_VERSION` (57) and this frontend refused without
writing the answer, so Flycast read whatever was on its own stack and copied it into a fixed buffer:
`*** stack smashing detected ***` before a game ever loaded. Answering the question with version 0
ends the crash, on Linux and under Wine, with a real disc and with a missing file. After that fix
Flycast gets as far as asking `GET_PREFERRED_HW_RENDER` (56) and `SET_HW_RENDER` (14) five times, and
refuses the game because there is no context to give it. That is the remaining work below.

What is proven today:
- The same Flycast core and the same game run 45 seconds in RetroArch on this machine with a real GL
  context and no fault.
- The same core under our own host dies with `*** stack smashing detected ***` on Linux as well as
  under Wine, with a missing ROM as well as a real one, so the fault is in how we answer the core,
  not in Wine, not in the game and not in the graphics driver.
- Our host never answers `SET_HW_RENDER`; it is not even reached, because the core dies during
  `retro_init`, while it is reading its options.

The plan, in order:
1. Give the host a hidden OpenGL context (WGL on Windows, GLX on Linux) and answer `SET_HW_RENDER`
   with the callbacks the core needs, including `get_current_framebuffer` and `get_proc_address`.
2. Read the frame back with `glReadPixels` into the same buffer the software cores fill, so the
   session view does not learn a second way to draw.
3. If the context cannot be created, say so in Arabic on the details screen and leave the core
   planned instead of crashing.
