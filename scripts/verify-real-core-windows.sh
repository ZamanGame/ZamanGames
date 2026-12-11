#!/usr/bin/env bash
# Runs the WINDOWS build of mGBA, with a real Game Boy ROM, through the product's own session.
#
# On Windows: run it in Git Bash with a Windows .NET SDK.
# On Linux:   it needs Wine, and it proves the Windows binary of the core loads and runs through
#             our code - it is NOT a substitute for running on a real Windows machine.
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
work="${TMPDIR:-/tmp}/zaman-real-core-win"
mkdir -p "$work"

if [ ! -f "$work/mgba_libretro.dll" ]; then
    curl -sSL -o "$work/mgba.zip" https://buildbot.libretro.com/nightly/windows/x86_64/latest/mgba_libretro.dll.zip
    unzip -o -q "$work/mgba.zip" -d "$work"
fi

if [ ! -f "$work/libbet.gb" ]; then
    curl -sSL -o "$work/libbet.gb" https://github.com/pinobatch/libbet/releases/download/v0.08/libbet.gb
fi

dotnet publish "$root/tools/real-core-check-win/RealCoreCheckWin.csproj" -c Release -o "$work/app"

if [ "${OS:-}" = "Windows_NT" ]; then
    "$work/app/RealCoreCheckWin.exe" "$work/mgba_libretro.dll" "$work/libbet.gb" 600 "$work/frame.bmp"
else
    echo "not Windows: running the Windows build under Wine" >&2
    ( cd "$work/app" && wine RealCoreCheckWin.exe \
        "Z:$(echo "$work/mgba_libretro.dll" | tr '/' '\\')" \
        "Z:$(echo "$work/libbet.gb" | tr '/' '\\')" 600 \
        "Z:$(echo "$work/frame.bmp" | tr '/' '\\')" )
fi

echo "last frame: $work/frame.bmp"
