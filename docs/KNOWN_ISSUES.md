# Known Issues and Limitations

> ملخص بالعربي: كل حاجة ناقصة أو فيها خطر معروف، مكتوبة هنا صراحة، ومفيش حاجة مخفية.

## Current limitations (Phase 0)

1. **No emulator is integrated.** Nothing can launch a real game yet. The launch pipeline is
   proven against the development test adapter only.
2. **The app cannot be run on this build agent.** WPF builds here but needs Windows to run.
   Layout and Arabic RTL were spot-checked under Wine, which is not an acceptance gate.
3. **Only the Phase 1 shell exists.** One screen, one theme resource dictionary, inert
   navigation entries. The other 17 screens and five themes are specified, not built.
3b. **Search box has no placeholder text yet.** It is themed correctly now, but an empty search
   field gives no hint. A watermark is planned with the library polish.
3a. **Bidi is handled by a helper, not enforced yet.** `Bidi.Isolate` exists and the shell
   uses it, but nothing stops a future view from concatenating Latin text into an Arabic
   sentence. Every new screen must be checked on a screenshot before it is accepted.
4. **The database has no seed data.** Console systems, genres and engine definitions will be
   seeded in Phase 1-3; nothing is hardcoded in the UI.
5. **Windows CI is blocked by GitHub billing, not by code.** The private mirror
   `ZamanGame/ZamanGames` and its workflow exist, but private-repository jobs cannot start:
   the account's included Actions usage for December 2026 is already consumed by the
   previous project's workflows (gross metered usage 32.72 USD against 32.73 USD of included
   discount, with `zamangames-windows` alone accounting for 13.75 USD). Public repositories
   get standard runners free, which is why the earlier "public only during a test run" rule
   existed. Decision pending with the owner: make the mirror public only while a Windows run
   is active, or run no Windows CI until the allowance resets and the older project stops
   consuming it.
6. **Engine licenses are unverified.** See `THIRD_PARTY_LICENSES.md`; no engine may be
   packaged before that changes.
7. **1 vCPU / 1.9 GiB build agent.** Full builds are fast today (about 10 s) because the
   solution is small; this will grow. Builds are measured and reported, and a full build over
   3 minutes is reported as a problem.
8. **The repository credential is a deploy key with no automatic rotation.** It expires
   2027-01-10 and must be replaced before then.

9. **No sound has been heard yet.** The audio path is proven to the device boundary: samples reach
   the ring, the resampler produces the expected frame counts, and the counts match what the core
   produced. The build machine has no audio device (Wine's ALSA has no default PCM), so the app
   reports "audio output is not available" there and nothing has been played out loud. A person
   with speakers on Windows is needed for the first real listening check.
10. **Analog sticks are not mapped.** The input router answers 0 for every analog axis. A game that
    requires a stick will not be playable until a controller source exists; the keyboard covers the
    digital pad only.
11. **Input is proven by a mapping test, not by a game.** The control center shows the buttons a key
    press produces, and a fake core confirms the same bits reach a core, but no real game has been
    played with them yet.

12. **Pacing exists in the run loop but not in the headless checks.** A headless run goes as fast as the CPU allows (3658 fps for mGBA), so
    a burst of emulation produces far more audio than a real device can play and the ring drops it
    (1,287,938 frames dropped in the 600-frame run). The drop is counted, not hidden. The app's run loop is paced to the core's rate
    (59.8-59.9 against 59.73 in the running app); the headless scripts still run flat out.
13. **A core is only found if it sits in the app's cores folder and the catalog knows it.** A core
    file the catalog does not recognise is listed as unknown and never chosen, which is deliberate,
    but it means dropping an arbitrary core into the folder does nothing yet.
14. **The Windows gate covers the pipeline and the play path, not the drawn window.** Runs #34 and
    #36 played a real game on real Windows, through the session and through the app's own play
    path. What has not been seen on Windows is the picture in the window and the panel next to it;
    that is Wine-verified only, and the CI runner has no audio device.
15. **Earlier note, now closed:** the first real core ran on Wine before it ran on Windows. Both mGBA's Linux build
    and its Windows DLL ran a real Game Boy ROM through the pipeline (identical numbers), but the
    Windows DLL ran under Wine. No system is `Supported` until a real Windows machine does it.

16. **A killed app left an open play session - fixed 2026-12-11.** Open sessions are now closed on
    the next start with their real duration and the reason recorded; the screen shows the durations.
    What remains is that the recorded duration runs to the next start, not to the moment the app
    died, which is the closest honest approximation available.
17. **Save states showed one slot and no dates - fixed 2026-12-11.** The game screen now offers four
    slots, shows the selected slot's date and size (or that it is empty), and can delete a slot
    without touching the battery save.

## Open: cores that do not run yet

- **Mesen (NES) crashes inside its own setup.** It asks the frontend for its content-info override,
  then faults in its own code before the first frame, on Linux and under Wine, whether the request
  is accepted or declined. FCEUmm runs the same ROM through the same code, so NES is covered by
  FCEUmm and Mesen is not offered for it. Re-test when Mesen publishes a new build; the trace is
  `ZAMAN_TRACE_ENV=1`.
- **Three systems are supported with evidence, the other thirty-seven are not.** NES (FCEUmm), SNES
  (Snes9x) and Genesis (Genesis Plus GX) each have a recorded run; every other system stays Planned or In Development until a game
  runs on it. A session that is killed rather than stopped writes no proof, which is correct but
  means an interrupted test proves nothing.

- **Flycast runs and draws the game, in the host and inside the app.** Three frontend bugs were in
  the way. The host refused environment question 57 without writing an answer, so the core read its
  own stack and died. It handed the core the window's default framebuffer, whose size the frontend
  does not control, so the readback was noise. And the Windows context stored its device context in
  one field while `MakeCurrent` looked in another, so making the context current silently did
  nothing: `wglMakeCurrent` was never called, the framebuffer object could not be created, and every
  frame was read from a context that was not current. With all three fixed, Polyko's Super Jelly Bean
  Quest boots through the HLE BIOS and the session shows its comic intro inside the app (840 frames
  at 55.3 of 59.83 fps), the frame dumped from the session itself is real game art, and stopping the
  session writes a `CoreVerifications` row (flycast, 1577 frames, 57.3 fps), which is what moved
  Dreamcast to Supported. The session that produced it ran the Windows build under Wine on this
  machine; a native Windows desktop session has not been run, so treat the row as proof the path
  works rather than as proof on Microsoft's runtime.
- **A crashing core takes the whole app with it.** A native fault inside a core kills the process,
  which is what happened with Flycast here. Running cores out of process is the fix and is not
  built yet; until then a bad core means the user's session disappears.

- **KI-01: the Dreamcast check on native Windows does not pass yet.** The `windows-ci` job has a step
  that runs a real Flycast session on `windows-latest` and expects a proof row. It is
  `continue-on-error: true` so this known failure cannot hide a different regression, it still throws
  and still exits non-zero on its own, and it becomes required again in the same commit that makes it
  pass. What the runs have established so far, each from a CI annotation rather than a guess:
  - The core, a 65 KB MIT-licensed SH-4 demo and Mesa 26.3.1 all download and unpack on the runner.
  - Windows did take the system's own OpenGL: `wglCreateContext` returned null with the built-in
    driver. Loading the `opengl32.dll` beside the executable by its full path first fixed that, and
    the session now reports `gl=4.6 (Compatibility Profile) Mesa 26.3.1`, `current=True`, from
    `publish\win-x64\opengl32.dll`.
  - Mesa then chose D3D12 over the Basic Render Driver and the core died with `0xC0000409`;
    `GALLIUM_DRIVER=llvmpipe` and `MESA_LOADER_DRIVER_OVERRIDE=llvmpipe` now pin the software
    rasterizer, and the session reports `renderer=llvmpipe (LLVM 23.1.6)`.
  - The core's own messages are readable now. A libretro core logs with printf-style arguments, and
    managed code cannot walk a C `va_list` - the third argument arrives as a bare register value, so
    `vsnprintf` from C# returns nothing. `native/corelog/corelog.c` is the callback itself: real C,
    built by `cl.exe` on the runner and loaded by the frontend when present. On the runner Flycast now
    prints its VMEM layout and `[REIOS] Booting up`, then dies with `0xC0000409`.
  - The refused environment questions are logged while the run goes, because a fail-fast leaves
    nothing to log them from afterwards.
  - Ruled out since: the window's process (the out-of-process host dies with the same
    `0xC0000409`), a refused environment question (`declined=` never prints), the thread stack (16 MB
    on the run loop, the standalone host and the hidden host mode changed nothing), and the Mesa
    version (24.3.4 and 26.3.1 behave identically).
  - A one-frame run dies the same way, so the fail-fast is inside the boot itself, not after the core
    has been running.
  - Also ruled out: the ROM (a second Dreamcast program dies identically), the BIOS setting (with the
    high-level BIOS turned off the core still dies instead of refusing for lack of firmware) and
    threaded rendering (drawing on the run thread instead of the core's own changed nothing).
  Five variables have been eliminated and every configuration dies with the same `0xC0000409` on the
  same first frame, while the same session code, core and ROM run on Linux and under Wine. What is
  left is the core's own Windows build in this environment. The realistic ways forward are a real
  Windows machine the owner controls, a different Flycast build, or accepting Wine as the verification
  environment with this limitation written down - a decision for the owner, not something to keep
  probing at.

## Risks being watched

- **DuckStation's license.** Reported to be a non-commercial Creative Commons variant, which
  would restrict distributing modified builds. Must be confirmed before PS1 work starts, and
  the PS1 candidate may have to change.
- **PS3 complexity.** Firmware handling, performance and the engine's own release cadence are
  the highest-risk part of V1; it stays `In Development` until a real game runs.
- **Storage on external drives.** Losing a drive must never lose library records; this is
  designed in (`StorageLocations`, `Games.Status`) but not yet implemented.
