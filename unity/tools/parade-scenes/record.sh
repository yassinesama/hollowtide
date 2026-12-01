# Read by unity/tools/parade.sh for the scene record (sourced in its loop: scene, map, win, look, extra, ROOT, APP are set). record shares the replay word of replay.sh (24 Nov, shift-audit).
[ -n "${PARADE_REPLAY:-}" ] && extra+=(-replaypick "$PARADE_REPLAY")
# PARADE_TICKHASH=<from>-<to> (1 Dec, FTT-521): the record scene prints "tick N: hash H" for each tick in that window, to find where a build parts from a record.
[ -n "${PARADE_TICKHASH:-}" ] && extra+=(-tickhash "$PARADE_TICKHASH")
# 1 Dec (FTT-521): with the beside-his-game switch on, parade.sh gives every scene its own data folder, which held no records, so
# make exact RECORD=<id> always failed "0 records installed". The record scene reads a copy of his records/ there (read only, his folder untouched).
if [ -n "${PARADE_DATADIR:-}" ] && [ "${PARADE_DRY:-0}" != 1 ]; then
  his_records="$HOME/Library/Application Support/hollowtide/Hollowtide/records"
  if [ -d "$his_records" ]; then mkdir -p "$PARADE_DATADIR"; rsync -a --delete "$his_records/" "$PARADE_DATADIR/records/"; fi
fi
