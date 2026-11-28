#!/bin/bash
# The one switch for "tests and proof runs go on while he plays" (28 Nov evening, his order: "Unblock by letting doing things in
# parallel to my game"). Exit 0 when the switch is on: the file below exists. One file outside every copy of the repository, so the
# shared tree, a release copy and every waiting run read the same answer.
#   on:  mkdir -p ~/.hollowtide; touch ~/.hollowtide/beside-his-game      off: rm ~/.hollowtide/beside-his-game
# Read by tools/wait_game_closed.sh and while_game_closed.sh (tests no longer wait or stop for his game), unity/tools/pass_side.sh
# (the build, the smoke and the scenes run beside it) and unity/tools/parade.sh (a proof copy then gets a data folder of its own,
# so it never writes his saves, replays or run logs). Never read by swap_side.sh: nothing is ever swapped while his game is open.
[ -f "$HOME/.hollowtide/beside-his-game" ]
