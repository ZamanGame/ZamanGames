# Test Results

> ملخص بالعربي: نتائج حقيقية بأرقام من تشغيل فعلي، والتاريخ والبيئة مكتوبين. أي حاجة مش متجربة مكتوب عنها "مش متجربة".

## 2026-12-11 - Phase 0 gate (Linux build agent, 1 vCPU, 1.9 GiB RAM)

Environment: Ubuntu 22.04.5, .NET SDK 10.0.405, .NET runtime 10.0.16.

| Check | Command | Result |
|---|---|---|
| Full solution build (Release) | `dotnet build ZamanGames.slnx -c Release` | Passed, 0 warnings, 0 errors, 8-11 s |
| WPF shell compiles on Linux | included in the build (`EnableWindowsTargeting`) | Passed |
| Automated tests | `dotnet test ZamanGames.slnx -c Release` | 9 tests, 9 passed, 0 failed, 2 s |
| Clean clone build | `git clone` then build in a new directory | Passed, 0 warnings, 0 errors, 10 s |
| Clean clone tests | same clone, `dotnet test` | 9 tests, 9 passed |

### GitLab CI (real shared runners, verified in the browser)

| Pipeline | Commit | Jobs | Duration | Result |
|---|---|---|---|---|
| #3185826287 | `cad739a` | build, test | 1 min 25 s | **Passed** (both jobs) |
| #3185902007 | `697aab0` | build, test | 1 min 30 s | **Passed** (both jobs) |

Each pipeline restores packages, builds the whole solution (including the WPF shell) and
runs the test suite on the `mcr.microsoft.com/dotnet/sdk:10.0` image.

### What the tests cover

- Core contract version is pinned and matches the runtime API version.
- Registry resolves adapters by system, and returns nothing for an unknown system.
- Launch pipeline: missing game file -> `InvalidGameFile`; unknown system ->
  `NoCompatibleCore`; unhealthy core -> `CoreUnhealthy`; healthy core -> running session.
- Database: real migrations applied to a real SQLite file create 24 tables; a game with a
  core mapping, favorite and play history round-trips; a second core mapping for the same
  game is rejected by the unique index.

## 2026-12-11 - Phase 1 runtime proof (Linux agent, Wine 11.23 + Xvfb)

Not a Windows acceptance test. It proves the process starts, composes its services, creates
the database and logs, and that the WPF shell renders.

| Check | Result |
|---|---|
| `dotnet publish -r win-x64 --self-contained` | 149 MB output, `ZamanGames.App.exe`, 9 s |
| App launched under Wine | Window rendered; Arabic RTL correct; real counts shown (0 games, 1 registered core) |
| Database created on first run | `data/zamangames.db` created; no backup written |
| Second run | Exactly one backup written; outcome `AlreadyCurrent` |
| Structured log | `logs/zamangames-YYYYMMDD.log` with `event=DATABASE_READY` and the EF query for the games count |
| Unit tests after the change | 14 tests, 14 passed |

## 2026-12-11 - Phase 2 theme and localization checks (Linux agent, Wine + Xvfb)

| Check | Result |
|---|---|
| Theme applied from persisted setting | Cyber Gaming + Arabic on one run; Retro Arcade + English on the next run, both rendered correctly |
| Live theme switch without restart | Clicked the theme combo in the running app: Cyber Gaming -> Neon Purple, applied immediately |
| Direction switch | Arabic run is RTL (rail on the right), English run is LTR (rail on the left) |
| Bidi in mixed lines | Windows paths and Latin identifiers render in the correct order inside Arabic sentences |
| Theme/token consistency | Test asserts all six generated dictionaries carry the exact token colours |
| Tests after the change | 18 tests, 18 passed |

## 2026-12-11 - Windows lane attempts (both failed before any code ran)

| Run | Result | Cause |
|---|---|---|
| GitHub run 48791689874 | Failed in 0 s | Invalid workflow YAML: unquoted `: ` inside a step name (line 41). Fixed in `30950a3`; the file now validates with a YAML parser before pushing |
| GitHub run 48791820581 | Failed in 2 s | "The job was not started because recent account payments have failed or your spending limit needs to be increased." The account's included Actions usage for December 2026 is already consumed by the previous project's private workflows (gross 32.72 USD vs 32.73 USD included discount) |

**No Windows verification has happened yet.** The Windows workflow has never executed a step.

Owner decision after these two failures (2026-12-11): the mirror stays private by default and is
made public only while an approved run is active; the workflow is `workflow_dispatch` only (no
push, no pull_request triggers); the owner is told before and after each run, and the run is
recorded here with date, duration, what was verified and the result. Until a run is recorded in
this file, nothing in this project is claimed to be verified on Windows.

## Not tested (and therefore not claimed)

| Area | Why | Where it will be tested |
|---|---|---|
| The WPF app running on Windows | needs Windows (fonts, DPI, GPU, window behaviour) | Windows runner lane |
| Any real emulator engine | none integrated yet | Phase 6, on Windows |
| Controller input, vibration | needs Windows device APIs | Phase 7, on Windows |
| Installer behaviour (UAC, shortcuts, upgrade, uninstall) | needs Windows | Phase 11, on Windows |
| Arabic/RTL rendering on real Windows | Wine spot checks are not an acceptance gate | Windows runner lane + owner test |

## 2026-12-11 - First real Windows runs (GitHub Actions, windows-latest, public mirror)

The mirror `github.com/ZamanGame/ZamanGames` became public at 16:07 EET on the owner's
instruction, which unblocked the Windows lane (public-repository minutes are free). Every run
below is a real `windows-latest` job, not Wine.

| Run | Commit | Duration | Result | What it proved |
|---|---|---|---|---|
| #4 | `97e686f` | 1 min 42 s | Failed | Security scan passed, build passed, **12 of 32 tests failed on Windows** in `Dispose`: a pooled SQLite connection kept the temp `.db` locked, so deleting the temp folder threw `IOException`. A Linux-only blind spot. |
| #5 | `f195a3d` | 2 min 0 s | Failed | Same failure (the run was already queued before the fix). |
| #6 | `2ad8062` | 1 min 51 s | Failed | Same failure. |
| #7 | `6eaaf1c` | 2 min 11 s | Failed | **Tests green on Windows (9 s)**: the `TempFiles` fix (clear the SQLite pool, retry the delete) worked. The failure moved to the self-test step: the published app is a GUI subsystem binary, so `& exe --self-test` returned immediately and `$LASTEXITCODE` was empty even though the app logged `self-test finished usable=True outcome=Created`. |
| #8 | `8cafe5b` | 1 min 45 s | **Success** | First fully green Windows run: security scan (3 s), restore (45 s), build (20 s), **39/39 tests**, publish `win-x64`, and the self-test creating the real database at `C:\Users\runneradmin\AppData\Local\ZamanGames\data\zamangames.db`. Artifacts: `test-results` (7.07 KB) and `win-x64-publish` (65.4 MB). Only annotation: the Node 20 deprecation warning from `actions/checkout@v4`, `setup-dotnet@v4`, `upload-artifact@v4`. |

Run #8: https://github.com/ZamanGame/ZamanGames/actions/runs/48800509617

### What the green Windows run proves, and what it does not

Proves: the solution restores, builds and publishes on real Windows with the .NET 10 SDK; all
39 automated tests pass on Windows (file system, SQLite, logging, DI, EF Core migrations); the
published executable composes its services, creates and migrates the database and writes a log.

Does not prove: window rendering, Arabic shaping and fonts, DPI scaling, GPU behaviour,
controller input, installer behaviour, or that a game launches. Those still need a person in
front of a Windows machine, and the app still has no real emulator core.

## 2026-12-11 - Input, audio and the native boundary

- `dotnet test`: **125 passed, 0 failed** in 6 s (28 new tests for input and audio).
- `scripts/verify-native-abi.sh`: **19 of 19 checks passed** against a fake libretro core compiled
  from `tests/fixtures/fake-libretro-core.c`: the game loads, the core reports 240x160 at
  59.7275 fps and 32768 Hz, three frames are delivered at 4x2, the core's own reads of the pad
  return exactly the buttons the frontend was given (272 = A + Up, and 0 after release), the
  frontend offered bitmask input, and the audio callbacks delivered 4 x 735 + 4 = 2944 frames.
- The control center in the running app (Wine) shows 11 checks: 7 ok, 4 warnings, 0 failed, and the
  input box reads `A` with X held and `Up + A` with Up held too, then back to "nothing pressed".
- The audio device is refused on this machine and the app says so with the system's own message.
  That is the honest state: the pipeline is proven, the speaker is not.

## 2026-12-11 - First real core and first real game frame

`scripts/verify-real-core.sh` (mGBA nightly for Linux x86_64 + Libbet and the Magic Floor v0.08):

| Measure | Value |
|---|---|
| Core reported | 160x144, max 256x224, 59.7275 fps, 131072 Hz, RGB565 |
| Frames delivered | 600 of 600 requested |
| Distinct frames | 84 of 600 (the screen animates; a static picture would be 1) |
| Audio frames produced by the core | 1,318,400 |
| Input polls | 600 |
| Wall time for 600 frames | 164 ms, i.e. 3658 fps with no pacing |
| Declined environment commands | 11 distinct (was hundreds of entries before TD-026) |

The last frame was converted by `LibretroFrameConverter` and saved: it shows the game's title
screen and instructions. What this proves: a real libretro core loads, runs a real ROM, produces
real frames and real audio through our own code. What it does not prove: the Windows core on
Windows, frame pacing, or playing with a keyboard.

## 2026-12-11 - The Windows build of mGBA, same ROM, same numbers

`scripts/verify-real-core-windows.sh` published `tools/real-core-check-win` for `win-x64` and ran it
under Wine against `mgba_libretro.dll` (Windows x86_64, libretro nightly) and Libbet v0.08:

| Measure | Linux core | Windows core (under Wine) |
|---|---|---|
| Core reported | 160x144, 59.7275 fps, 131072 Hz | identical |
| Frames delivered | 600 | 600 |
| Distinct frames | 84 | 84 |
| Audio frames produced | 1,318,400 | 1,318,400 |
| Input polls | 600 | 600 |
| Wall time | 164 ms | 158 ms |

Same numbers from the Windows binary. This is the Windows **code path** proven; it is still Wine on
Linux, so the Windows acceptance run on a real Windows machine remains outstanding.

## 2026-12-11 - A real game running inside the application window

Wine, `mgba_libretro.dll` in the app's own cores folder, Libbet v0.08 imported into the library,
Play pressed on the game's details page:

| Measure | Value |
|---|---|
| Frames shown in the panel | 348, then 408 after a key press |
| Rate shown | 59.9, then 59.8 fps, against the core's own 59.73 |
| Picture | the game's copyright screen, then its title screen after X was held |
| Audio | `waveOut 2` - the machine has no audio device; the panel says so and the game keeps running |
| Stop | the stop button returns to the library and records the end of the play session |

The run loop is paced by `LibretroRunner`, which is covered by 5 tests (rate held near the target,
a slow core reported as a slow rate, a throwing frame stopping the loop with its reason). Core
selection is covered by 4 tests. 134 tests in total.

## 2026-12-11 - Real Windows: a real game ran through the pipeline (run #34)

The Windows job now does what the acceptance gate asks for, on a real `windows-latest` machine:

1. publishes `tools/real-core-check-win` for win-x64,
2. downloads the Windows mGBA core and the Libbet v0.08 ROM (both public, neither in the repo),
3. runs 600 frames through `LibretroSession`,
4. fails the job unless the core loads the game, delivers 600 frames, produces audio frames, polls
   input, reports a distinct-frame count of at least 60 and writes the last frame as an image.

Run #34 (`41e63d3`): **success in 2 min 32 s**, step 10 green, artifact `real-core-frame` uploaded.
https://github.com/ZamanGame/ZamanGames/actions/runs/48851831834

What it proves: a real libretro core runs a real game through our pipeline on real Windows.
What it does not prove: the app's own window, keyboard and sound on Windows - those were verified
under Wine only, and the runner has no audio device either.

## 2026-12-11 - Real Windows: the app itself plays a game (run #36)

`ZamanGames.App.exe --play-test <core> <rom>` plays a game for three seconds through the same
pieces the window uses and exits 0 only when frames were produced. Run #36 (`9bd96ee`) ran it on
`windows-latest`: **success in 2 min 58 s**, step 11 green.

Under Wine on this machine the same mode reports: `frames=180 rate=59.7 target=59.73 audioOpen=False
audioPlayed=0 audioDropped=386560 audioError=waveOut 2`, exit code 0.

What it proves: the app's own composition (keyboard source, waveOut sink, session, paced loop)
plays a real game on real Windows. What it does not prove: the window's drawing and the panel on
Windows, which only a person in front of a Windows desktop can confirm.

## 2026-12-11 - Saves: state snapshots and the battery save

- `SaveDataStore`: 9 tests for round-trip, backup on rewrite, separate slots, delete-state leaving
  the battery save alone, two games kept apart, and an empty root refused. 143 tests in total.
- `ZamanGames.App.exe --play-test` under Wine with mGBA and Libbet:
  `frames=180 rate=59.7 target=59.73 ... stateBytes=202816 saveRamBytes=0`, exit 0. The state came
  from the core; the battery save is 0 because that cartridge has none.
- In the running app: «حفظ الحالة» wrote 202,816 bytes and the panel said `اتحفظت الحالة: 202,816`,
  then «تحميل الحالة» said `اتحمّلت الحالة` with the game still running.

## 2026-12-11 - Controllers and open sessions

- `ControllerProfileService`: 8 tests - no mapping, global, console beats global, game beats both,
  another console's mapping ignored, another game's mapping ignored, mapping read as pairs, broken
  JSON reporting nothing. 153 tests in total.
- `CloseOpenSessionsAsync`: 2 tests - an open session is closed with its real duration and reason,
  a properly closed one is left alone.
- In the running app (Wine): the log line `closed 4 play sessions left open`, the details screen
  showing durations (16, 41, 44 minutes) where it had said "still open", and the game panel reading
  `التحكم: خريطة الجهاز` with a console profile in the database, `التحكم: الخريطة الافتراضية` without.

## 2026-12-11 - Phase 8: the arcade and eras sections

- `LibrarySectionService`: 6 tests - empty arcade, arcade only, timeline order and counts, consoles
  with no games left out, four titles plus a remainder, empty library. The tests caught a real
  defect: grouping by the console entity gave one group per game, because two tracked instances of
  the same console are not the same object.
- `Localizer.Count`: 13 tests for the four Arabic forms, the English plural and an unknown noun.
- In the running app (Wine): «زمن الألعاب» read `6 ألعاب على 4 أجهزة` with four consoles in catalog
  order; «ألعاب الأركيد» read `0 لعبة` with its empty state. 173 tests in total.

## 2026-12-11 - Second and third systems: SNES and NES at the core level

Real cores, real games, through the product's own session:

| Core | System | Game | Frames | Pixel format | Where |
| --- | --- | --- | --- | --- | --- |
| Snes9x | SNES | StarWars (Mode 7 demo, PeterLemon) | 181 delivered, 31 distinct | RGB565 | Windows DLL under Wine |
| FCEUmm | NES | 240p Test Suite 0.15 | 180 delivered, 18 distinct | XRGB8888 | Windows DLL under Wine |

The first frame of each is kept: `zaman-snes-frame.png`, `zaman-nes-frame.png`.

6 new tests (179 total) cover the environment calls that crashed Mesen: content info as an array,
as one pipe-separated string, with no extensions, with a null pointer, controller info, and the
input-bitmask answer.

## 2026-12-11 - A console becomes supported because a game ran on it

- `SystemVerificationService`: 6 tests - a real run records game, core and frames; a run under the
  sixty-frame floor is refused with the reason and records nothing; a run with no core is refused;
  the first run promotes the console and says it did; a console with no evidence never becomes
  supported; `ApplyAsync` brings a console in line with evidence already recorded.
- In the running app: the 240p Test Suite was started from the library, ran, and stopped. The row
  written was `fceumm / 240p Test Suite / 725 frames / 60.1 fps`, and the consoles screen then showed
  Nintendo as "مدعوم" while the other systems stayed "مخطط". 186 tests in total.

### The two proof rows the app wrote

| Core | Game | Frames | Rate | Console after |
| --- | --- | --- | --- | --- |
| fceumm | 240p Test Suite | 725 | 60.1 fps | NES -> مدعوم |
| snes9x | StarWars Mode 7 | 481 | 60.1 fps | SNES -> مدعوم |

Both games were started from the library screen and stopped with the session's own stop button, so
the row came from the product's own session and not from a script.

## 2026-12-11 - Sound, written down where it can be checked

The machine that runs these tests has no audio device (`/dev/snd` and `/proc/asound` do not exist),
so nothing here can play a game. What it can do is write down exactly what the core produced.

- `tools/real-core-check` now takes an optional WAV path and captures the core's audio callback
  directly, before any device pacing.
- mGBA + Libbet, 3600 frames: 7,902,208 frames at 131072 Hz, 60.3 seconds of audio, peak 6345 of
  32767 and RMS 250. Not silence: real samples with the game's sounds and silence between them.
- The clip kept for the owner is the first 12 seconds at 44.1 kHz, amplified 4x so a phone speaker
  can play it: peak 25381, RMS 1111.

This proves the emulator produces sound and the pipeline carries it. It does not prove a Windows
machine plays it, because this one has nothing to play it on.

## 2026-12-11 - Genesis, and a sound failure that says which failure it is

- Genesis Plus GX, SGDK demo, started from the library: 482 frames at 59.9 fps. The proof row was
  written and ميجا درايف moved to «مدعوم» on it. Three systems now carry evidence: NES, SNES, Genesis.
- The Windows sink asks `waveOutGetNumDevs` before opening. This machine answers zero, so the
  session line reads «الصوت: مفيش جهاز صوت على الجهاز ده» instead of a driver code; a device that
  exists but refuses still shows its code. 2 tests cover the distinction (188 total).

## 2026-12-11 - Dreamcast needs no BIOS, and the product makes sure of it

- `CoreOptionDefaults` sets `flycast_hle_bios=enabled` before the core initialises; the core's own
  header lists that option with the default `disabled`, which is why setting it is the product's job.
- `BiosCatalog` no longer lists Dreamcast. A test pins that, so a later change cannot quietly bring
  back a firmware requirement the owner refused.
- `BiosService` still handles the one system that genuinely needs files (PlayStation: any one of the
  three region BIOS files in `<data>/bios/ps1/`), names the missing files and downloads nothing.
- 10 tests for this (208 in total).

## 2026-12-11 - Dreamcast: the BIOS requirement is gone, the core still crashes

- Flycast + Polyko's Super Jelly Bean Quest (free homebrew, Senile Team), 120 frames requested:
  `*** stack smashing detected ***: terminated` on Linux; under Wine the app process died.
- With `ZAMAN_TRACE_ENV=1` the last environment calls before the abort were 55 (core-options display)
  and 15 (get variable). That trace is where the next attempt starts.
- No proof row, so Dreamcast stays Planned. The HLE BIOS option is set by the product and tested.


## Core host isolation (2026-12-11, Wine on Linux)

| Case | Result | Evidence |
| --- | --- | --- |
| Snes9x through the host | plays | Star Wars Mode 7, 454 frames, 60.1 fps, app process alive |
| Host protocol, standalone | works | `ready 256 224 60.099 32040`, `frames 1 842`, `bye` |
| Flycast through the host | host dies, app survives | Arabic crash line naming the core, library still reachable |
| Unit tests | 211 passed | `dotnet test -c Release` |

Not proven here: Windows itself. Wine is a layout and behaviour spot check; the Windows CI run and a
real Windows session remain the acceptance gate.

### Dreamcast proof row from a real session, and the same run in CI

- `--verify-core <core> <rom> <frames> <console-slug> <title>` runs a real game on a real core through
  the session the window uses, then writes the `CoreVerifications` row from that run and exits
  non-zero if the run was too short, the frame was blank or the row was refused.
- Local check on the Windows build (Wine): Flycast + `chroma-circuit.elf` (65 KB, MIT, SH-4 assembly
  demo), 300 frames requested, 302 delivered at 59.8 of 59.83 fps, 1,205,356 of 1,228,800 frame bytes
  non-zero, `recorded=True`, row `(console 24 dreamcast, Chroma Circuit, flycast, 302, 59.8)`.
- Windows CI now runs the same command on `windows-latest` with Mesa's llvmpipe next to the
  executable, because a runner has no graphics driver and Windows' built-in OpenGL is 1.1. The step
  fails unless the log line says `recorded=True` and the frame had non-zero bytes.
- **That step does not pass yet.** Runs 69, 70, 71, 72 and 73 all fail in it with `verify exit=3`:
  the app opens the session, logs the graphics context, and Flycast refuses the game with no reason
  of its own recorded. The next step is to log the core's own messages in this mode (the retro_log
  callback already exists and is silent unless tracing) and to confirm which OpenGL the process
  actually loaded, since a runner may be resolving `opengl32.dll` from the system rather than the
  Mesa copy beside the executable.

## 2026-12-12 — the Windows lane, measured

Environment: GitHub Actions, `windows-latest` (Windows Server 2025, build 26100) and
`windows-2022` (Server 2022, build 20348); Ubuntu runners for the two build jobs. Mesa 24.3.4
(llvmpipe) beside the executable on both Windows runners.

| Check | Result |
|---|---|
| Build (Release) | succeeded, ~5 s |
| Automated tests | 236 tests, 236 passed, 0 failed, 7-11 s |
| Four cores on native Windows | nes 301 frames / 60.0 fps, snes 303 / 60.1, gb 301 / 59.7, genesis 302 / 59.9 — all `recorded=True`, all `becameSupported=False` |
| PlayStation on native Windows | `example01_basicGraphics.psexe` (4096 bytes) ran 305 frames at 59.9 fps, `litBytes=702407`, `pictureBytes=1344000`, `console=ps1`, `recorded=True`; firmware `OPENBIOS.BIN` 524288 bytes installed by the app; three consecutive runs |
| OpenBIOS build (Ubuntu runner) | `openbios.bin` 524288 bytes, sha256 `98F786D4…4143D2` |
| Dreamcast on native Windows | **flaky**: crashes with `0xC0000409` and sometimes completes (302 frames / 59.8 fps on Server 2022, `recorded=True`) |

`becameSupported=False` everywhere is correct: a build agent is recorded as
`VerificationEnvironment.Ci` and can never make a console supported (owner decision, KI-03).

The Dreamcast crash, when it happens: faulting module `ntdll.dll` (10.0.26100.33822), exception
`0xc0000409`, offset `0x120a56`, fail-fast subcode **48** = `FAST_FAIL_SET_CONTEXT_DENIED`. The core
calls `SetThreadContext` on code it generated itself; the kernel refuses. Relaxing that policy from
inside the process is refused with error 87. See `KNOWN_ISSUES.md` KI-02.

Layout, measured under Wine at 1400x560 / 1400x700 / 1400x820 with more content than fits: library
grid `remainder=0`, console list `remainder=0`, core list `clipped=False` — no row sliced at the
bottom edge on any of the three.

**Correction to the paragraph above:** the note that the Dreamcast step never passes is no longer
true. It passes and fails intermittently on both Windows versions, and the cause is recorded in
`KNOWN_ISSUES.md`.
