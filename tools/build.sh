#!/usr/bin/env bash
# Builds Big Tangle without a window.
#
#   tools/build.sh                    web linux windows mac android ios
#   tools/build.sh web android        only these (also: ios-simulator)
#
# Every platform is built in its own copy of the Unity project (~/.cache/big-tangle-build/<platform>), so the project can stay open in the
# editor and switching platforms costs nothing. Players go to build/players ($GAME_BUILD_DIR). iOS gives an Xcode project: a Mac has to
# compile it, see .github/workflows/ios.yml.
set -euo pipefail
cd "$(dirname "$0")/.."
export GAME_BUILD_DIR="${GAME_BUILD_DIR:-$PWD/build/players}"; mkdir -p "$GAME_BUILD_DIR"

copy() { # <platform>: refreshes the copy and prints where it is
  local to="${BT_BUILD_COPIES:-$HOME/.cache/big-tangle-build}/$1"; mkdir -p "$to"
  [[ -d "$to/Library" || ! -d game/Library ]] || cp -r --reflink=auto game/Library "$to/"
  rsync -a --delete --exclude=/Library --exclude=/Temp --exclude=/Logs --exclude=/obj --exclude=/UserSettings --exclude='/*.csproj' --exclude='/*.slnx' game/ "$to/"
  echo "$to"
}
run() { # <platform> <Unity build target> <method>
  local project; project=$(copy "$1")
  GAME_PROJECT="$project" GAME_LOG="$GAME_BUILD_DIR/$1.log" tools/unity.sh "BigTangle.EditorTools.Build.$3" "$2"
}
android() { # the key lives outside the repository; updates have to be signed with the same one, so keep a copy of it
  local keys="${BT_SIGNING:-$HOME/.config/big-tangle/signing}" version java
  version=$(sed -n 's/^m_EditorVersion: //p' game/ProjectSettings/ProjectVersion.txt); java="${JAVA_HOME:-$HOME/Unity/Hub/Editor/$version/Editor/Data/PlaybackEngines/AndroidPlayer/OpenJDK}"; (umask 077; mkdir -p "$keys")
  if [[ ! -f "$keys/tangle.keystore" && ! -f "$keys/passphrase" ]]; then
    (umask 077; openssl rand -hex 32 > "$keys/passphrase"
     "$java/bin/keytool" -genkeypair -noprompt -alias tangle -keyalg RSA -keysize 3072 -sigalg SHA256withRSA -validity 14600 -storetype PKCS12 -keystore "$keys/tangle.keystore" \
       -storepass:file "$keys/passphrase" -keypass:file "$keys/passphrase" -dname "CN=Big Tangle, O=Nearbycoder")
  fi
  [[ -s "$keys/tangle.keystore" && -s "$keys/passphrase" ]] || { echo "The signing folder $keys is incomplete." >&2; exit 1; }
  ANDROID_KEYSTORE="$keys/tangle.keystore" ANDROID_KEY_ALIAS=tangle ANDROID_KEYSTORE_PASS="$(cat "$keys/passphrase")" run android Android Android
}
pack() { # web hosts compress the program on the way, but not the data file
  local web="$GAME_BUILD_DIR/web" data size; data=$(ls "$web"/Build/*.data); size=$(stat -c %s "$data"); gzip -9 -n -c "$data" > "$data.pack"; rm "$data"; sed -i "s/packed: 0/packed: $size/" "$web/index.html"; du -h "$web"/Build/*
}

for platform in "${@:-all}"; do
  case "$platform" in
    all) "$0" web linux windows mac android ios ;;
    web) run web WebGL Web; pack ;;
    linux) run linux Linux64 Linux ;;
    windows) run windows Win64 Windows ;;
    mac) run mac OSXUniversal Mac ;;
    android) android ;;
    ios) run ios iOS iOS ;;
    ios-simulator) run ios-simulator iOS iOSSimulator ;;
    *) echo "There is no platform called $platform." >&2; exit 2 ;;
  esac
done
