#!/usr/bin/env bash
# Makes the website's pictures small: cut-outs from art/site.py, scenes from tools/play.sh site, the icon.
set -euo pipefail
cd "$(dirname "$0")/.."; to=site/pictures; mkdir -p "$to"
small() { magick "$1" -resize "$3" -quality "${4:-82}" -define webp:method=6 "$to/$2.webp"; }
for f in build/site-art/staff-*.png build/site-art/goods-*.png; do small "$f" "$(basename "$f" .png)" 420x420 84; done; small build/site-art/hank.png hank 700x900 84
for f in build/shots/site_*.png; do [[ -e $f ]] || continue; n=$(basename "$f" .png); n=${n#site_}; case $n in cut) # 10 m from the middle to the edge of the picture; only the ball stays
    s=$(magick identify -format "%[fx:min(w,h)]" "$f"); side=${s}x$s half=$((s / 2)) rim=$((s * 3 / 100)) # nothing farther out than the straps
    magick "$f" -gravity center -extent 1:1 -alpha set -bordercolor black -border 1 -fuzz 4% -fill none -draw 'alpha 0,0 floodfill' -shave 1x1 \( -size "$side" xc:black -fill white -draw "circle $half,$half $half,$rim" \) -compose DstIn -composite -compose Over -channel A -morphology Erode Disk:1.2 -blur 0x0.7 +channel -resize 1400x1400 -quality 86 "$to/cut.webp" ;; hero | trailer) small "$f" "$n" 1920x1080 82 ;; *) small "$f" "$n" 1600x900 80 ;; esac; done
[[ -e build/shots/site_share.png ]] && magick build/shots/site_share.png -resize 1200x630^ -gravity center -extent 1200x630 -quality 86 "$to/share.jpg"
cp game/Assets/WebGLTemplates/Tangle/icons/{favicon,touch}.png "$to/"; du -sh "$to"
