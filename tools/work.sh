#!/usr/bin/env bash
# A private copy of the Unity project for one builder, so that several can compile and play at the same time.
#   tools/work.sh <name> pull            refresh the copy from the main project (files listed in owned.txt are left alone)
#   tools/work.sh <name> push            send the owned files (and their .meta) back to the main project
#   tools/work.sh <name> setup           compile and rebuild library and scene in the copy
#   tools/work.sh <name> play a,b        run pilot scenarios in the copy; pictures go to <copy>/shots
set -euo pipefail
main="$(cd "$(dirname "$0")/.." && pwd)"; name=$1; what=$2; home="${BT_WORK:-$HOME/.cache/big-tangle-work}/$name"; mkdir -p "$home/game" "$home/shots"; touch "$home/owned.txt"
export GAME_PROJECT="$home/game" BT_SHOTS="$home/shots"
case $what in
  pull) [[ -d "$home/game/Library" ]] || cp -r --reflink=auto "$main/game/Library" "$home/game/"; rm -rf "$home/game/Library/../Temp"
        args=(); while read -r f; do [[ -n $f ]] && args+=(--exclude="/Assets/$f" --exclude="/Assets/$f.meta"); done < "$home/owned.txt"
        rsync -a --delete "${args[@]}" --exclude=/Library --exclude=/Temp --exclude=/Logs --exclude=/obj --exclude=/UserSettings --exclude='/*.csproj' --exclude='/*.slnx' "$main/game/" "$home/game/" ;;
  push) cd "$home/game/Assets"; while read -r f; do [[ -n $f ]] || continue; for p in $f $f.meta; do [[ -e $p ]] && rsync -aR "$p" "$main/game/Assets/"; done; done < "$home/owned.txt"; echo pushed ;;
  setup) GAME_LOG="$home/setup.log" "$main/tools/unity.sh" BigTangle.EditorTools.Setup.Run ;;
  play) GAME_LOG="$home/play.log" "$main/tools/play.sh" "$3" ;;
esac
