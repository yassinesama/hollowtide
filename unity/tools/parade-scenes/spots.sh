# Read by unity/tools/parade.sh for the scene spots (sourced in its loop: scene, map, win, look, extra, ROOT, APP are set). spots (22 Nov, map's grey-floor and level1-slope): PARADE_SPOTS is "name@x,y,distance;..." pictured from four sides on PARADE_MAP (abbey). PARADE_MAP picks another map.
[ -n "${PARADE_MAP:-}" ] && map="$PARADE_MAP"
extra+=(-spots "${PARADE_SPOTS:-}")
