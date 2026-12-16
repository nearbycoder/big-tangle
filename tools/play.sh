#!/usr/bin/env bash
# Lets the test pilot play without a window: tools/play.sh look,holes     Pictures: build/shots (or $BT_SHOTS)
set -uo pipefail
cd "$(dirname "$0")/.."
version=$(sed -n 's/^m_EditorVersion: //p' game/ProjectSettings/ProjectVersion.txt)
unity="${UNITY:-$HOME/Unity/Hub/Editor/$version/Editor/Unity}"; project="${GAME_PROJECT:-$PWD/game}"; log="${GAME_LOG:-$PWD/build/play.log}"; mkdir -p "$(dirname "$log")"
export BT_SCENARIO="${1:-look}"; export BT_SHOTS="${BT_SHOTS:-$PWD/build/shots}"
"$unity" -batchmode -projectPath "$project" -buildTarget Linux64 -executeMethod BigTangle.EditorTools.PlayTest.Run -logFile "$log"; ok=$?
grep -a -E 'error CS[0-9]+|Shader error|\[Pilot\]|Exception|Aborting batchmode' -A1 "$log" | grep -v '^--' | grep -v '^UnityEngine.Debug' | cut -c1-300 | head -${GAME_LINES:-80}
exit $ok
