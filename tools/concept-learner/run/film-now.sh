#!/bin/bash
# film AND record of one kept brain of the all nights comparison (average brain, seed 1, full game, --nights 20), into his Replays and records
# usage: bash out/film-now.sh <shape: none|12|24,12|reduced|48|24,24,24> <draw> <round>      FILMS=yes: the film too (default: the record only, his word of 24 Nov)
cd "$(dirname "$0")/.." || exit 1
shape="$1"; draw="$2"; round="$3"; t="$(echo "$shape" | tr ',' '-')"
case "$shape" in none) hidden=0; label="Blank none";; reduced) hidden=12; label="Blank 12 fewer inputs";; *) hidden="$shape"; label="Blank $t";; esac
masks=""; [ "$shape" = reduced ] && masks="$PWD/out/masks-frozen-shape-reduced-masks-reduced.json"
name="${label}, ${round} rounds, try $((draw + 1)): full game"
python3 brains.py load "$t" "$draw" "$round" "out/proof-shape-$t-d$draw.json" "out/film-shape-$t.json" || exit 1
# the working folders are emptied by the program itself, inside its lock turn (Report.cs): never from here, two recordings could cross
log="out/film-shape-$t-$round.log"; [ "$draw" -ne 0 ] && log="out/film-shape-$t-$round-d$draw.log"
COMMIT="$(cat out/shapes-n12-pin)" bash pinned.sh "film-$t" films --seeds 1 --nights 20 --hero fight --name "$(echo "$name" | tr ' ' '_')" --state "film-shape-$t" --stage 4 --camp-cap 0 --hidden "$hidden" ${masks:+--masks "$masks"} --films "${FILMS:-no}" > "$log" 2>&1
grep -hE "^film pin|^films: 1 films|^records: 1 records|NOT written|xception" "$log" | cut -c1-330
# the same brain on the run's OWN game (seed 1, full game): does the web game end on another night or hash? (design: say it; the night test stays the run's own game)
COMMIT="$(cat out/shapes-n12-pin)" bash pinned.sh "owngame-$t" seed-classes --seeds 1 --nights 20 --state "film-shape-$t" --stage 4 --camp-cap 0 --hidden "$hidden" ${masks:+--masks "$masks"} > "out/owngame-$t-$round.log" 2>&1
own="$(sed -n '/seed classes, together/,$p' "out/owngame-$t-$round.log" | grep -m1 "seeds 1: falls on" | sed 's/^ *//')"
web="$(grep -m1 "^records: 1 records added" "$log" | sed 's/.*records: //')"
echo "own game: $own | web game: $web" | cut -c1-400 | tee -a "$log"
find "out/proof-src/owngame-$t" -type l -delete 2>/dev/null; find "out/proof-src/owngame-$t" -delete 2>/dev/null
find "out/proof-src/film-$t" -type l -delete 2>/dev/null; find "out/proof-src/film-$t" -delete 2>/dev/null
