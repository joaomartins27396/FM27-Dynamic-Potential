#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
BEPINEX_SRC="$PROJECT_ROOT/tools/bepinex"
FM27_DIR="${FM27_DIR:-$HOME/.local/share/Steam/steamapps/common/Football Manager 27}"

if [ ! -d "$BEPINEX_SRC" ]; then
  echo "Erro: BepInEx não encontrado em $BEPINEX_SRC" >&2
  exit 1
fi

if [ ! -d "$FM27_DIR" ]; then
  echo "Erro: Pasta do Football Manager 27 não encontrada em $FM27_DIR" >&2
  exit 1
fi

echo "A copiar BepInEx 6 IL2CPP de:"
echo "  $BEPINEX_SRC"
echo "para:"
echo "  $FM27_DIR"

cp -rf "$BEPINEX_SRC/"* "$FM27_DIR/"
cp -f "$BEPINEX_SRC/.doorstop_version" "$FM27_DIR/"

echo "Deploy concluído com sucesso."
echo "Lembra-te de definir na Steam (Opções de Arranque do FM 27):"
echo '  WINEDLLOVERRIDES="winhttp=n,b" %command%'
