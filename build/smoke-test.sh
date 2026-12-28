#!/usr/bin/env bash
# Lance l'application construite par package.sh et vérifie qu'elle crée sa base sans se fermer.
# Usage : build/smoke-test.sh <linux-x64|osx-arm64|win-x64>
set -euo pipefail

cd "$(dirname "$0")/.."
case $1 in
  osx-arm64) command=("artifacts/staging/$1/RetroDeepInventory.app/Contents/MacOS/RetroDeepInventory") ;;
  win-x64) command=("artifacts/staging/$1/RetroDeepInventory/RetroDeepInventory.exe") ;;
  *) command=(xvfb-run -a "artifacts/staging/$1/RetroDeepInventory/RetroDeepInventory") ;;
esac

export RETRODEEPINVENTORY_DATA="$PWD/artifacts/smoke/$1"
rm -rf "$RETRODEEPINVENTORY_DATA"
"${command[@]}" &
app=$!
trap 'kill "$app" 2>/dev/null || true' EXIT

for _ in $(seq 30); do
  sleep 1
  kill -0 "$app" 2>/dev/null || { echo "L'application s'est fermée au démarrage." >&2; exit 1; }
  if [[ -s "$RETRODEEPINVENTORY_DATA/collection.db" ]]; then
    sleep 3
    kill -0 "$app" 2>/dev/null || { echo "L'application s'est fermée après l'ouverture." >&2; exit 1; }
    echo "L'application démarre et ouvre sa base."
    exit 0
  fi
done
echo "La base n'a pas été créée en 30 secondes." >&2
exit 1
