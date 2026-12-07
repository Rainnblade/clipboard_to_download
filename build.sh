#!/usr/bin/env bash
# Build from WSL by calling the Windows C# compiler.
set -euo pipefail
cd "$(dirname "$0")"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$(wslpath -w "$PWD/build.ps1")"
