#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
FM27_PLUGINS_DIR="${FM27_PLUGINS_DIR:-$HOME/.local/share/Steam/steamapps/common/Football Manager 27/BepInEx/plugins}"

export TMPDIR="$PROJECT_ROOT/.dotnet/tmp"
export DOTNET_CLI_HOME="$PROJECT_ROOT/.dotnet"
export NUGET_PACKAGES="$PROJECT_ROOT/.dotnet/packages"
export DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
export DOTNET_NOLOGO=1
export DOTNET_CLI_TELEMETRY_OPTOUT=1

mkdir -p "$TMPDIR" "$NUGET_PACKAGES"

RESTORE_FLAG=""
if [ -f "$PROJECT_ROOT/src/FM27DynamicPotential/obj/project.assets.json" ]; then
  RESTORE_FLAG="--no-restore"
fi

"$PROJECT_ROOT/.dotnet/dotnet" build "$PROJECT_ROOT/src/FM27DynamicPotential/FM27DynamicPotential.csproj" -c Release $RESTORE_FLAG

DLL_PATH="$PROJECT_ROOT/src/FM27DynamicPotential/bin/Release/net6.0/FM27DynamicPotential.dll"
if [ ! -f "$DLL_PATH" ]; then
  echo "Erro: DLL não encontrada em $DLL_PATH" >&2
  exit 1
fi

mkdir -p "$FM27_PLUGINS_DIR"
cp -f "$DLL_PATH" "$FM27_PLUGINS_DIR/FM27DynamicPotential.dll"
echo "Plugin compilado e copiado para: $FM27_PLUGINS_DIR/FM27DynamicPotential.dll"
