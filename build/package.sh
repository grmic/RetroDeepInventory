#!/usr/bin/env bash
# Construit l'application autonome pour un système et la place dans artifacts/.
# Usage : build/package.sh <linux-x64|osx-arm64|win-x64> <version, par exemple 0.1.0>
set -euo pipefail

rid=$1
version=$2
if [[ ! $version =~ ^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.]+)?$ ]]; then
  echo "Version invalide : utilise une étiquette comme v0.1.0" >&2
  exit 1
fi

cd "$(dirname "$0")/.."
name="RetroDeepInventory-$version-$rid"
staging="artifacts/staging/$rid"
rm -rf "$staging"
mkdir -p "$staging"

publish() {
  dotnet publish src/RetroDeepInventory.Desktop --configuration Release --runtime "$rid" --self-contained \
    --output "$1" -p:Version="$version" -p:DebugType=none -p:RestoreLockedMode=true
}

case $rid in
  linux-x64)
    publish "$staging/RetroDeepInventory"
    tar -czf "artifacts/$name.tar.gz" -C "$staging" RetroDeepInventory
    build/linux/deb.sh "$staging" "$version" "artifacts/$name.deb"
    ;;
  osx-arm64)
    app="$staging/RetroDeepInventory.app"
    publish "$app/Contents/MacOS"
    # macOS n'accepte que des chiffres dans la version du paquet.
    sed "s/@VERSION@/${version%%-*}/" build/macos/Info.plist > "$app/Contents/Info.plist"
    mkdir -p "$app/Contents/Resources"
    cp build/icon/RetroDeepInventory.icns "$app/Contents/Resources/"
    # Signature locale, sans compte Apple : exigée par les Mac Silicon, mais pas reconnue par Gatekeeper.
    codesign --force --deep --sign - "$app"
    codesign --verify --deep --strict "$app"
    # Image disque : on y glisse l'application dans le dossier Applications.
    disk="$staging/disk"
    mkdir -p "$disk"
    ditto "$app" "$disk/RetroDeepInventory.app"
    ln -s /Applications "$disk/Applications"
    # hdiutil échoue parfois avec « Resource busy » sur les machines de GitHub.
    for attempt in 1 2 3; do
      hdiutil create -volname RetroDeepInventory -srcfolder "$disk" -format UDZO -ov "artifacts/$name.dmg" && break
      [[ $attempt -lt 3 ]] || exit 1
      sleep 5
    done
    # L'application doit sortir intacte de l'image.
    mounted=$(mktemp -d)
    hdiutil attach "artifacts/$name.dmg" -nobrowse -readonly -mountpoint "$mounted"
    codesign --verify --deep --strict "$mounted/RetroDeepInventory.app"
    hdiutil detach "$mounted"
    ;;
  win-x64)
    publish "$staging/RetroDeepInventory"
    build/windows/console.sh "$staging/RetroDeepInventory"
    (cd "$staging" && 7z a -tzip -bso0 "../../$name.zip" RetroDeepInventory)
    MSYS2_ARG_CONV_EXCL='*' "/c/Program Files (x86)/Inno Setup 6/ISCC.exe" /Q "/DAppVersion=$version" "/DAppName=$name" build/windows/installer.iss
    ;;
  *)
    echo "Système inconnu : $rid" >&2
    exit 1
    ;;
esac
