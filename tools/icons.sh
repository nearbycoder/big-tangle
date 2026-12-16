#!/usr/bin/env bash
# Cuts every icon from build/icon/front.png (made by art/icon.py). Needs ImageMagick.
set -euo pipefail
cd "$(dirname "$0")/.."
from=build/icon/front.png to=game/Assets/Icons web=game/Assets/WebGLTemplates/Tangle/icons t=build/icon; mkdir -p "$to" "$web"
[[ -f $from ]] || blender -b --factory-startup --python art/icon.py
# a pink evening with a low sun and long rays behind the ball
rays=""; for i in $(seq 0 11); do rays+=$(awk -v i="$i" 'BEGIN { a = i * 30 * 3.14159 / 180; b = a + 0.24; printf "polygon 512,560 %d,%d %d,%d ", 512 + 1400 * cos(a), 560 + 1400 * sin(a), 512 + 1400 * cos(b), 560 + 1400 * sin(b) }'); done
magick -size 1024x1024 radial-gradient:'#FFC46B'-'#D2467C' \( -size 1024x1024 xc:none -fill '#FFE2A033' -draw "$rays" -blur 0x3 \) -composite -depth 8 "$t/back.png"
magick "$from" \( +clone -background '#4A1440' -shadow 55x26+0+30 \) +swap -background none -layers merge +repage -gravity center -extent 1024x1024 "$t/ball.png"
magick "$t/back.png" "$t/ball.png" -composite -alpha off "$to/icon.png"
magick "$t/back.png" -alpha off "$to/icon_back.png"
magick -size 1024x1024 xc:none \( "$t/ball.png" -resize 68% \) -gravity center -composite "$to/icon_front.png"
# one colour, for themed home screens: the light parts stay, the dark hole and the eyes are cut out
magick "$from" -resize 68% -gravity center -background none -extent 1024x1024 \( +clone -alpha extract \) \( -clone 0 -background black -alpha remove -alpha off -colorspace gray -blur 0x3 -threshold 27% \) -delete 0 -compose multiply -composite "$t/mask.png"
magick -size 1024x1024 xc:white "$t/mask.png" -alpha off -compose CopyOpacity -composite "$to/icon_mono.png"
magick "$to/icon.png" \( -size 1024x1024 xc:black -fill white -draw 'circle 512,512 512,2' \) -alpha off -compose CopyOpacity -composite "$to/icon_round.png"
magick -size 1024x1024 xc:none \( "$to/icon.png" -resize 824x824 \( -size 824x824 xc:black -fill white -draw 'roundrectangle 0,0 823,823 185,185' \) -alpha off -compose CopyOpacity -composite \) -gravity center -compose over -composite "$to/icon_mac.png"
for s in 64:favicon 180:touch 192:icon-192 512:icon-512; do magick "$to/icon.png" -resize "${s%%:*}x${s%%:*}" -strip "$web/${s##*:}.png"; done
magick "$to/icon.png" -resize 512x512 -strip assets/icon.png
