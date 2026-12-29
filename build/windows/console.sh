#!/usr/bin/env bash
# Crée RetroDeepInventory.com, la même application pour le terminal.
# Windows sépare les programmes avec fenêtre, qui n'écrivent rien dans un terminal, et les programmes de terminal.
# Quand on tape « RetroDeepInventory », le terminal choisit le fichier .com avant le .exe.
# Usage : build/windows/console.sh <dossier de l'application>
set -euo pipefail

source=$1/RetroDeepInventory.exe
target=$1/RetroDeepInventory.com
read_number() { od -An -v -t u1 -j "$1" -N "$2" "$source" | awk '{ for (i = NF; i > 0; i--) n = n * 256 + $i; print n }'; }

header=$(read_number 60 4)
if [[ $(read_number "$header" 4) != 17744 ]]; then
  echo "Ce fichier n'est pas un programme Windows : $source" >&2
  exit 1
fi

# Type de programme : 2 avec fenêtre, 3 pour le terminal.
position=$((header + 92))
if [[ $(read_number "$position" 2) != 2 ]]; then
  echo "Type de programme inattendu : $source" >&2
  exit 1
fi

cp "$source" "$target"
printf '\003' | dd of="$target" bs=1 seek="$position" conv=notrunc status=none
