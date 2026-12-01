#!/bin/bash
# FTT-533: the downloadable games for the itch page, beside the browser one.
#   stage: copies the Mac app and the Windows folder into tmp/itch/mac and tmp/itch/windows, ready for butler,
#          with the player facing name (FeedTheTowers) and a short "how to open" note. Leaves out Unity's debug folders.
#   push:  sends each staged folder with butler to its own file on the page (channels "mac" and "windows"; itch reads
#          the platform from the channel name). A later push replaces the same file. Never touches visibility or the jam.
# Usage: itch_desktop.sh stage <mac app or -> <windows build folder or -> <out dir>
#        itch_desktop.sh push <out dir> <butler> <user/game>
set -euo pipefail

say() { echo "$(date +%H:%M:%S) $*"; }

stage_mac() {
  local app="$1" out="$2/mac"
  if [ "$app" = "-" ] || [ ! -d "$app" ]; then say "mac: no app at $app, skipped"; return; fi
  find "$out" -mindepth 0 -delete 2>/dev/null || true
  mkdir -p "$out"
  # ditto keeps the app's links, run flags and signature as they are; cp -R can break them.
  ditto "$app" "$out/FeedTheTowers.app"
  xattr -cr "$out/FeedTheTowers.app"
  # Our build tools write built-from.txt into the app after Unity signed it, which breaks the seal ("app is damaged" on
  # Apple chip Macs). Sign the copy again locally (ad hoc: no Apple account) and check it.
  codesign --force --deep --sign - "$out/FeedTheTowers.app"
  codesign --verify --deep --strict "$out/FeedTheTowers.app"
  say "mac: signed again (ad hoc), seal checked"
  lipo -archs "$out"/FeedTheTowers.app/Contents/MacOS/* | sed 's/^/mac: chips: /'
  cat > "$out/how-to-open.txt" <<'EOF'
Feed the Towers for Mac

The app is not signed by Apple, so the first time macOS refuses to open it.
1. Double click FeedTheTowers.app, then press Done on the warning.
2. Open System Settings, Privacy & Security, scroll down and press "Open Anyway" next to FeedTheTowers.
3. Open the app again and press "Open Anyway". After that it opens normally.
EOF
  say "mac: staged $(du -sh "$out" | cut -f1) in $out"
}

stage_windows() {
  local dir="$1" out="$2/windows"
  if [ "$dir" = "-" ] || [ ! -d "$dir" ]; then say "windows: no build at $dir, skipped"; return; fi
  find "$out" -mindepth 0 -delete 2>/dev/null || true
  mkdir -p "$out"
  rsync -a --exclude '*_DoNotShip' --exclude '*_ButDontShipItWithYourGame' "$dir"/ "$out"/
  local exe
  exe=$(find "$out" -maxdepth 1 -name '*.exe' ! -name 'UnityCrashHandler*' | head -1)
  if [ -z "$exe" ]; then say "windows: no game .exe in $dir"; exit 1; fi
  if [ "$(basename "$exe")" != "FeedTheTowers.exe" ]; then
    # Unity names the data folder after the exe; both must change together.
    local base; base=$(basename "$exe" .exe)
    mv "$exe" "$out/FeedTheTowers.exe"
    mv "$out/${base}_Data" "$out/FeedTheTowers_Data"
  fi
  cat > "$out/how-to-open.txt" <<'EOF'
Feed the Towers for Windows

Unzip the whole folder first, then double click FeedTheTowers.exe.
If Windows shows "Windows protected your PC", press "More info", then "Run anyway".
EOF
  say "windows: staged $(du -sh "$out" | cut -f1) in $out"
}

push() {
  local out="$1" butler="$2" target="$3" here
  here="$(cd "$(dirname "$0")" && pwd)"
  for channel in mac windows; do
    if [ -d "$out/$channel" ]; then
      # The build's commit labels the upload on itch: built-from.txt in the build, or ITCH_MAC_VERSION / ITCH_WIN_VERSION by hand.
      local stamp version
      if [ "$channel" = mac ]; then stamp="$out/mac/FeedTheTowers.app/Contents/built-from.txt"; version="${ITCH_MAC_VERSION:-}"
      else stamp="$out/windows/built-from.txt"; version="${ITCH_WIN_VERSION:-}"; fi
      [ -n "$version" ] || version=$(bash "$here/build_commit.sh" "$stamp" || true)
      if [ -z "$version" ]; then say "$channel: no commit for this build (no $stamp); pass ITCH_MAC_VERSION or ITCH_WIN_VERSION. Not pushed"; continue; fi
      say "$channel: pushing $out/$channel to $target:$channel as version $version"
      "$butler" push "$out/$channel" "$target:$channel" --userversion "$version"
    else
      say "$channel: nothing staged, skipped"
    fi
  done
  "$butler" status "$target"
}

case "${1:-}" in
  stage) stage_mac "$2" "$4"; stage_windows "$3" "$4" ;;
  push) push "$2" "$3" "$4" ;;
  *) echo "usage: itch_desktop.sh stage <mac app|-> <windows folder|-> <out dir> | push <out dir> <butler> <user/game>"; exit 2 ;;
esac
