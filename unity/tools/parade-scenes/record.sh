# Read by unity/tools/parade.sh for the scene record (sourced in its loop: scene, map, win, look, extra, ROOT, APP are set). record shares the replay word of replay.sh (24 Nov, shift-audit).
[ -n "${PARADE_REPLAY:-}" ] && extra+=(-replaypick "$PARADE_REPLAY")
