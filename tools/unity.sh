#!/usr/bin/env bash
# Runs the right Unity on this project (or on the copy in $GAME_PROJECT) without a window: tools/unity.sh <Class.Method> [build target] [more arguments]
set -euo pipefail
cd "$(dirname "$0")/.."
version=$(sed -n 's/^m_EditorVersion: //p' game/ProjectSettings/ProjectVersion.txt)
unity="${UNITY:-$HOME/Unity/Hub/Editor/$version/Editor/Unity}"; project="${GAME_PROJECT:-$PWD/game}"; log="${GAME_LOG:-$PWD/build/unity-$1.log}"; mkdir -p "$(dirname "$log")"
method=$1; target=${2:-Linux64}; shift; shift || true
if "$unity" -batchmode -quit -projectPath "$project" -buildTarget "$target" -executeMethod "$method" -logFile "$log" "$@"; then ok=0; else ok=$?; fi
grep -a -E 'error CS[0-9]+|Shader error|\[Setup\]|\[Build\]|\[Shot\]|\[Pilot\]|^Exception|NullReference|Aborting batchmode' "$log" | sort -u | cut -c1-330 | head -${GAME_LINES:-60} || true
exit $ok
