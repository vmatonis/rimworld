#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
if ! command -v dotnet >/dev/null && [[ -x "$HOME/.dotnet/dotnet" ]]; then
    export DOTNET_ROOT="$HOME/.dotnet"
    export PATH="$DOTNET_ROOT:$PATH"
fi
if ! command -v dotnet >/dev/null; then
    echo "Install the .NET 10 SDK or add dotnet to PATH." >&2
    exit 1
fi
exec dotnet run --project Scripts/Release.csproj -c Release -p:UseSharedCompilation=false -- "$@"
