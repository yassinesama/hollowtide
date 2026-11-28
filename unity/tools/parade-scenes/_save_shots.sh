# Shared by the scenes that source it, read by unity/tools/parade.sh through them. closeshots (14 Nov): close pictures of a save, so a bigger window; PARADE_SAVE is the save copy it loads (never his own slot).
extra=(-savefile "${PARADE_SAVE:-}" -shotdir "${PARADE_SHOTDIR:-$ROOT/unity/Logs/$scene}")
