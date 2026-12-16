#!/usr/bin/env bash
# Packs the finished players from tools/build.sh into the files of a release, with checksums.
#
#   tools/package.sh            build/players/* -> build/release/BigTangle-*
set -euo pipefail
cd "$(dirname "$0")/.."
name=BigTangle from="${GAME_BUILD_DIR:-$PWD/build/players}" out="$PWD/build/release"; work=$(mktemp -d "${TMPDIR:-/tmp}/tangle.XXXXXX"); trap 'rm -rf "$work"' EXIT; rm -rf "$out"; mkdir -p "$out"
copy() { mkdir -p "$2"; rsync -a --exclude '*.pdb' --exclude '*BackUpThisFolder*' --exclude '*DoNotShip*' --exclude '*_BurstDebugInformation*' "$1/" "$2/"; }

if [[ -d $from/linux ]]; then copy "$from/linux" "$work/linux/$name"; chmod +x "$work/linux/$name/$name.x86_64"; tar -C "$work/linux" --owner=0 --group=0 --numeric-owner --sort=name -czf "$out/$name-Linux.tar.gz" "$name"; fi
if [[ -d $from/windows ]]; then copy "$from/windows" "$work/windows/$name"; (cd "$work/windows" && zip -Xqr9 "$out/$name-Windows.zip" "$name"); fi
if [[ -d $from/mac ]]; then copy "$from/mac" "$work/mac"; chmod +x "$work/mac/Big Tangle.app/Contents/MacOS/"*; (cd "$work/mac" && zip -Xqry9 "$out/$name-macOS.zip" "Big Tangle.app"); fi # -y keeps the links inside the app
if [[ -f $from/android/$name.apk ]]; then install -m 644 "$from/android/$name.apk" "$out/$name-Android.apk"; fi
if [[ -d $from/ios ]]; then copy "$from/ios" "$work/ios/$name-iOS-Xcode"; tar -C "$work/ios" --owner=0 --group=0 --numeric-owner --sort=name -czf "$out/$name-iOS-Xcode.tar.gz" "$name-iOS-Xcode"; fi
if [[ -d $from/web ]]; then copy "$from/web" "$work/web/$name-Web"; cp docs/Web.txt "$work/web/$name-Web/README.txt"; (cd "$work/web" && zip -Xqr9 "$out/$name-Web.zip" "$name-Web"); fi

cd "$out"; for f in *.zip *.apk; do [[ -e $f ]] && unzip -tq "$f" > /dev/null; done; for f in *.tar.gz; do [[ -e $f ]] && tar -tzf "$f" > /dev/null; done
sha256sum "$name"-* > SHA256SUMS.txt; ls -lh | awk 'NR > 1 { print $5, $9 }'
