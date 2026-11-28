# Read by unity/tools/parade.sh for the scene magestep (sourced in its loop: scene, map, win, look, extra, ROOT, APP are set). magestep (16 Nov): ui's bench run of the guided wood game, MAGE_RUN, replayed on screen (-replay sets its own map, seed and game).
extra=(-replay "${MAGE_RUN:-$ROOT/unity/build/newcomer/guided-run-guided-wood-seed7.jsonl}");
