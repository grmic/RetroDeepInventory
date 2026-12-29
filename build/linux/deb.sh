#!/usr/bin/env bash
# Crée le paquet .deb à partir de l'application construite par package.sh.
# Usage : build/linux/deb.sh <dossier de l'application> <version> <fichier .deb>
set -euo pipefail

source=$1/RetroDeepInventory
# Pour Debian, « ~ » place un essai avant la version finale.
version=${2/-/\~}
root=$1/deb
rm -rf "$root"
mkdir -p "$root/DEBIAN" "$root/usr/lib" "$root/usr/bin" "$root/usr/share/applications" "$root/usr/share/icons/hicolor/512x512/apps" \
  "$root/usr/share/doc/retrodeepinventory"
cp -r "$source" "$root/usr/lib/retrodeepinventory"
find "$root/usr/lib/retrodeepinventory" -type f -exec chmod 644 {} +
chmod 755 "$root/usr/lib/retrodeepinventory/RetroDeepInventory"
ln -s ../lib/retrodeepinventory/RetroDeepInventory "$root/usr/bin/retrodeepinventory"
cp build/linux/retrodeepinventory.desktop "$root/usr/share/applications/"
cp build/icon/RetroDeepInventory.png "$root/usr/share/icons/hicolor/512x512/apps/retrodeepinventory.png"
cp LICENSE "$root/usr/share/doc/retrodeepinventory/copyright"
cat > "$root/DEBIAN/control" <<CONTROL
Package: retrodeepinventory
Version: $version
Architecture: amd64
Maintainer: Micg <grmic@protonmail.com>
Homepage: https://github.com/grmic/RetroDeepInventory
Installed-Size: $(du -sk "$root/usr" | cut -f1)
Section: utils
Priority: optional
Depends: libc6, libgcc-s1, libstdc++6, libssl3t64 | libssl3, libicu78 | libicu77 | libicu76 | libicu75 | libicu74 | libicu72 | libicu70, libfontconfig1, libx11-6, libice6, libsm6
Description: Inventaire d'une collection d'ordinateurs rétro
 Machines, périphériques, logiciels, photos, documents, prix et entretien.
CONTROL
dpkg-deb --root-owner-group --build "$root" "$3"
