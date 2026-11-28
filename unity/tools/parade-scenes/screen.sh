# Read by unity/tools/parade.sh for the scene screen (sourced in its loop: scene, map, win, look, extra, ROOT, APP are set). FULLTEST=1 (nobody at the Mac): the screen scene also goes fullscreen and back out (it covers the whole screen for seconds).
[ "${FULLTEST:-0}" = 1 ] && look+=(-fulltest)
