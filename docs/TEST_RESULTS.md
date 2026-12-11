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

## Not tested (and therefore not claimed)

| Area | Why | Where it will be tested |
|---|---|---|
| The WPF app running on Windows | needs Windows (fonts, DPI, GPU, window behaviour) | Windows runner lane |
| Any real emulator engine | none integrated yet | Phase 6, on Windows |
| Controller input, vibration | needs Windows device APIs | Phase 7, on Windows |
| Installer behaviour (UAC, shortcuts, upgrade, uninstall) | needs Windows | Phase 11, on Windows |
| Arabic/RTL rendering on real Windows | Wine spot checks are not an acceptance gate | Windows runner lane + owner test |
