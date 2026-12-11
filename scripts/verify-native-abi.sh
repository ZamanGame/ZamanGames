#!/usr/bin/env bash
# Builds the fake libretro core and drives it through the real frontend callbacks.
#
# This is the only check that exercises the native boundary of the input, audio and timing paths
# with a real loaded library. It needs a C compiler and runs on Linux; it is not part of the
# automated test suite, and it says nothing about any real emulator.
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
out="${TMPDIR:-/tmp}/zaman-fake-core"
mkdir -p "$out"

cc="${CC:-gcc}"
if ! command -v "$cc" >/dev/null 2>&1; then
    echo "no C compiler ($cc) on this machine; the native ABI check cannot run here" >&2
    exit 3
fi

"$cc" -shared -fPIC -O1 -o "$out/fake_libretro.so" "$root/tests/fixtures/fake-libretro-core.c"
echo "built $out/fake_libretro.so"

dotnet run --project "$root/tools/native-abi-check/NativeAbiCheck.csproj" -c Release -- "$out/fake_libretro.so"
