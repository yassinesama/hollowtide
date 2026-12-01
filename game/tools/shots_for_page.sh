#!/bin/bash
# FTT-533: makes screenshots ready for a store page (itch): converts any picture (HEIC, PNG) to JPG, cuts the black strip a macOS
# window capture leaves at the top, scales to 1920 wide, and names it. Usage: shots_for_page.sh <out dir> <top px to cut> <name>=<picture> ...
set -euo pipefail
out="$1"; cut="$2"; shift 2
mkdir -p "$out"
for pair in "$@"; do
  name="${pair%%=*}"; src="${pair#*=}"
  ffmpeg -v error -y -i "$src" -vf "crop=iw:ih-$cut:0:$cut,scale=1920:-2" -q:v 3 "$out/$name.jpg"
  echo "$name.jpg  $(sips -g pixelWidth -g pixelHeight "$out/$name.jpg" | tail -2 | awk '{print $2}' | paste -sd x -)  $(du -h "$out/$name.jpg" | cut -f1)"
done
