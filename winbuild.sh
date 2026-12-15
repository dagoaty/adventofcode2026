#!/usr/bin/env bash
# Builds a day's solution.cs as a Windows window app: dayN/publish/dayN.exe, self-contained (no
# .NET needed on Windows), with the day's input files copied beside it.
#
# Usage: ./winbuild.sh N        (or a folder name, such as ./winbuild.sh template)
#
# The same solution.cs runs as a console app with `dotnet run`. This build switches it to a
# Windows Forms target, which defines WINDOWS for its `#if WINDOWS` blocks. PublishAot=false is
# needed because file-based apps default to Native AOT, which can't build for Windows on Linux.
set -euo pipefail

root="$(cd "$(dirname "$0")" && pwd)"
arg="${1:?usage: $0 DAY_NUMBER_OR_FOLDER}"
if [[ -d "$root/$arg" ]]; then dir="$root/$arg"; else dir="$root/day$arg"; fi
if [[ ! -f "$dir/solution.cs" ]]; then
    echo "No solution.cs in $dir" >&2
    exit 1
fi
name="$(basename "$dir")"

cd "$dir"
rm -rf publish
dotnet publish solution.cs \
    --runtime win-x64 --self-contained --output publish \
    -p:TargetFramework=net11.0-windows \
    -p:UseWindowsForms=true \
    -p:OutputType=WinExe \
    -p:EnableWindowsTargeting=true \
    -p:PublishAot=false \
    -p:PublishSingleFile=true \
    -p:IncludeNativeLibrariesForSelfExtract=true \
    -p:EnableCompressionInSingleFile=true \
    -p:DebugType=none \
    -p:AssemblyName="$name"

for input in input input.test*; do
    if [[ -f "$input" ]]; then
        cp "$input" publish/
    fi
done

echo "Built $dir/publish/$name.exe"
