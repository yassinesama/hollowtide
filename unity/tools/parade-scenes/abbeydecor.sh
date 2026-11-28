# Read by unity/tools/parade.sh for the scene abbeydecor (sourced in its loop: scene, map, win, look, extra, ROOT, APP are set). abbeydecor (16 Nov): the same kind of copy, its abbey.json replaced by ABBEY_DECOR (unity/tools/abbey_decor.py's output).
copy="$ROOT/unity/Logs/abbeydecor/repo"
[ -d "$copy" ] && find "$copy" -delete
mkdir -p "$copy/content/maps"
cp "$ROOT"/content/maps/*.json "$copy/content/maps/"
[ -n "${ABBEY_DECOR:-}" ] && cp "$ABBEY_DECOR" "$copy/content/maps/abbey.json"
extra=(-repomaps "$copy/content/maps")
