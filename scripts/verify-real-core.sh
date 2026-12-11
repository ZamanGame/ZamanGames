#!/usr/bin/env bash
# Runs a real libretro core with a real, freely licensed homebrew game through the product's own
# session, on this machine, and writes the last frame as a BMP.
#
# The core is mGBA from the libretro nightly build for Linux x86_64 and the game is Libbet and the
# Magic Floor (pinobatch/libbet, freely redistributable). Neither is committed: both are downloaded
# here, into a temp folder, because the repository ships no binaries.
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
work="${TMPDIR:-/tmp}/zaman-real-core"
mkdir -p "$work"

if [ ! -f "$work/mgba_libretro.so" ]; then
    curl -sSL -o "$work/mgba.zip" https://buildbot.libretro.com/nightly/linux/x86_64/latest/mgba_libretro.so.zip
    unzip -o -q "$work/mgba.zip" -d "$work"
fi

if [ ! -f "$work/libbet.gb" ]; then
    curl -sSL -o "$work/libbet.gb" https://github.com/pinobatch/libbet/releases/download/v0.08/libbet.gb
fi

dotnet run --project "$root/tools/real-core-check/RealCoreCheck.csproj" -c Release -- \
    "$work/mgba_libretro.so" "$work/libbet.gb" 600 "$work/frame.bmp"

echo "last frame: $work/frame.bmp"
