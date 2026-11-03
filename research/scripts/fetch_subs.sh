#!/bin/bash
# Download English auto subtitles for a list of YouTube video ids into one folder.
# Usage: fetch_subs.sh <out_dir> <id> [<id> ...]
# Each video lands as <out_dir>/<id>.en.vtt (yt-dlp names it <title> [<id>].en.vtt, we keep the title).
set -u
OUT="$1"; shift
for ID in "$@"; do
  /opt/homebrew/bin/yt-dlp --skip-download --write-auto-subs --sub-langs en --sub-format vtt \
    --no-warnings -o "$OUT/%(upload_date)s-%(title)s [%(id)s].%(ext)s" "https://www.youtube.com/watch?v=$ID" 2>&1 | grep -E "Writing|ERROR|no subtitles" || true
done
