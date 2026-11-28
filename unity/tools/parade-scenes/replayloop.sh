# Read by unity/tools/parade.sh for the scene replayloop (sourced in its loop: scene, map, win, look, extra, ROOT, APP are set). replayloop (16 Nov): a copy of content/maps and a live/ beside it under unity/Logs, so the check writes its changed wave there, never in the repo.
copy="$ROOT/unity/Logs/replayloop/repo"
[ -d "$copy" ] && find "$copy" -delete
mkdir -p "$copy/content/maps" "$copy/live"
cp "$ROOT"/content/maps/*.json "$copy/content/maps/"
extra=(-repomaps "$copy/content/maps")
