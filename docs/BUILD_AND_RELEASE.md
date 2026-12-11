# Build and Release

> ملخص بالعربي: إزاي نبني، وإزاي نطلع نسخة، وإيه اللي بيتأكد قبل ما أي نسخة تتنشر.

## 1. Local build (Linux build agent, verified)

```bash
export DOTNET_ROOT="$HOME/.dotnet"
export PATH="$HOME/.dotnet:$HOME/.dotnet/tools:$PATH"
dotnet build ZamanGames.slnx -c Release
dotnet test  ZamanGames.slnx -c Release
```

Notes learned the hard way and recorded here so nobody repeats it:

- The .NET SDK is installed per-user (`~/.dotnet`); `DOTNET_ROOT` must be exported or the
  EF Core tools fail with a missing-runtime error even though the runtime is present.
- `EnableWindowsTargeting` is set in `Directory.Build.props` so the WPF project compiles on
  Linux. Building it is not the same as running it: running needs Windows.
- EF Core 11 targets `net11.0`; this solution pins EF Core `10.0.16` to match `net10.0`.

## 2. Windows publish

```bash
dotnet publish src/ZamanGames.App -c Release -r win-x64 --self-contained true -o publish/win-x64
```

Measured on the Linux agent with a WPF smoke app: 141 MB output, real PE32+ GUI executable,
about 10 s. The final app will be larger.

## 3. Installer

- Tooling: NSIS 3.08, which builds a Windows installer from Linux.
- Output: `ZamanGames-Setup.exe`.
- Required behaviour: install path selection, desktop and start-menu shortcuts, application
  icon, uninstaller, upgrade in place, and **user data is never deleted** by an uninstall
  without an explicit confirmation.
- Installer behaviour is only accepted after it is tested on real Windows.

## 4. CI

- GitLab CI (`.gitlab-ci.yml`): restore, build and test on the .NET 10 SDK image. Free tier
  provides 400 Linux compute minutes per month, so pipelines are kept lean.
- Windows verification runs on GitHub Actions `windows-latest` for the ZamanGame account
  (TD-007). The GitHub repository is public only while a Windows run is active and is
  returned to private the same day, with the owner told each time.

## 5. Release gate

A release is published only when all of these hold:

1. Clean build with zero warnings and zero errors from a fresh clone.
2. All automated tests pass; no test is skipped or disabled to make a build pass.
3. `TEST_RESULTS.md` updated with the actual run, including what was not tested.
4. `KNOWN_ISSUES.md` updated.
5. `DEVELOPMENT_STATUS.md` updated with completed work, changed files and the next task.
6. Version tagged, release notes written, checksums published.
7. Installer tested on real Windows, including upgrade over the previous version and
   uninstall with user data preserved.
