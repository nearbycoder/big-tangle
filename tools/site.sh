#!/usr/bin/env bash
# Puts the website together: site/ with the browser version of the game under play/.
#
#   tools/site.sh               build/site
#   tools/site.sh publish       build/site -> branch gh-pages, which GitHub Pages serves
set -euo pipefail
cd "$(dirname "$0")/.."
to="$PWD/build/site" game="${GAME_BUILD_DIR:-$PWD/build/players}/web"; rm -rf "$to"; mkdir -p "$to/play"
rsync -a site/ "$to/"; rsync -a "$game/" "$to/play/"; touch "$to/.nojekyll"; du -sh "$to" | cut -f1
find "$to" -size +99M -print | grep . && { echo "GitHub does not take files over 100 MB." >&2; exit 1; }
[[ "${1:-}" == publish ]] || exit 0
origin=$(git remote get-url origin) from=$(git rev-parse --short HEAD)
git -C "$to" init -q -b gh-pages; git -C "$to" add -A
git -C "$to" -c user.name="$(git log -1 --format=%an)" -c user.email="$(git log -1 --format=%ae)" commit -q -m "Site from $from" -m "$(git log -1 --format='%(trailers:only,unfold)')"
git -C "$to" push -q --force "$origin" gh-pages; rm -rf "$to/.git"
