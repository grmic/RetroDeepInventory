#!/usr/bin/env bash
# Lance l'application construite par package.sh, installée si le système a un installeur, et vérifie qu'elle crée sa base sans se fermer.
# Usage : build/smoke-test.sh <linux-x64|osx-arm64|win-x64>
set -euo pipefail

cd "$(dirname "$0")/.."
case $1 in
  osx-arm64) command=("artifacts/staging/$1/RetroDeepInventory.app/Contents/MacOS/RetroDeepInventory"); terminal=("${command[@]}") ;;
  win-x64)
    installed="$PWD/artifacts/installe"

    # Une ancienne installation, même de numéro supérieur, doit être remplacée.
    mkdir -p "$installed"
    cp /c/Windows/System32/notepad.exe "$installed/RetroDeepInventory.UI.dll"
    MSYS2_ARG_CONV_EXCL='*' artifacts/*-installeur.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART "/DIR=$(cygpath -w "$installed")"
    cmp "$installed/RetroDeepInventory.UI.dll" artifacts/staging/win-x64/RetroDeepInventory/RetroDeepInventory.UI.dll
    command=("$installed/RetroDeepInventory.exe")
    terminal=("$installed/RetroDeepInventory.com")
    ;;
  *)
    sudo apt-get install -y ./artifacts/*.deb
    command=(xvfb-run -a retrodeepinventory)
    terminal=(retrodeepinventory)
    ;;
esac

export RETRODEEPINVENTORY_DATA="$PWD/artifacts/smoke/$1"
rm -rf "$RETRODEEPINVENTORY_DATA"
"${command[@]}" &
app=$!
server=
trap 'kill "$app" $server 2>/dev/null || true' EXIT

# Le mode serveur doit écrire dans le terminal, créer un compte et répondre en HTTPS.
check_server() {
  printf 'cassette-bleue-42\ncassette-bleue-42\n' | "${terminal[@]}" user add Essai --role administration
  "${terminal[@]}" user list | grep Essai
  "${terminal[@]}" server --port 8455 --local &
  server=$!
  for _ in $(seq 30); do
    sleep 1
    if [[ $(curl --silent --insecure --noproxy localhost --output /dev/null --write-out '%{http_code}' https://localhost:8455/connexion || true) == 200 ]]; then
      echo "Le serveur web répond."
      return
    fi
  done
  echo "Le serveur web n'a pas répondu en 30 secondes." >&2
  exit 1
}

for _ in $(seq 30); do
  sleep 1
  kill -0 "$app" 2>/dev/null || { echo "L'application s'est fermée au démarrage." >&2; exit 1; }
  if [[ -s "$RETRODEEPINVENTORY_DATA/collection.db" ]]; then
    sleep 3
    kill -0 "$app" 2>/dev/null || { echo "L'application s'est fermée après l'ouverture." >&2; exit 1; }
    echo "L'application démarre et ouvre sa base."
    check_server
    exit 0
  fi
done
echo "La base n'a pas été créée en 30 secondes." >&2
exit 1
