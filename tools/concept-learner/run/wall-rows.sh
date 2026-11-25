#!/bin/bash
# his wall pieces question (24 Nov): one row per game and night, the 8 test seeds and 40 fresh ones, both settings, 12 nights, for
# Iterative 12 and each Blank brain at 10 rounds, on the NEWEST scripts (fight's wall numbers exist only there). Measured, nothing changed.
cd "$(dirname "$0")/.." || exit 1
C=$(git -C ../.. rev-parse HEAD); echo "$C" > out/wall-rows-commit
COMMIT=$C bash pinned.sh wallrows learn-test > out/wallrows-build.log 2>&1
bad=$(grep -c '^FAILS\|^build failed\|^the pinned commit did not build' out/wallrows-build.log)
echo "pin $(cat out/proof-src/wallrows/PINNED): learn-test passes $(grep -c '^passes' out/wallrows-build.log), FAILS $bad"
if [ "$bad" -ne 0 ] || [ "$(grep -c '^passes' out/wallrows-build.log)" -eq 0 ]; then grep "error CS" out/build-proof.log | sort -u | head -5 | cut -c1-240; echo "NOT GOOD: no rows"; exit 1; fi
rm -f out/wall-rows.jsonl
SEEDS="1,3,4,8,9,14,15,17,101-140"
# the brain names carry no parentheses: they break the make command
cp guard/brain-night8-passed.json out/wr-iterative.json
bash pinned.sh wallrows night-rows --seeds "$SEEDS" --nights 12 --state wr-iterative --file wall-rows --brain "Iterative_12,_91_rounds" --stage 4 --camp-cap 0 --hidden 12 2>&1 | grep "^night-rows" | cut -c1-200
for shape in none 12 24,12 reduced; do
  t="$(echo "$shape" | tr ',' '-')"; case "$shape" in none) hidden=0; label="Blank_none";; reduced) hidden=12; label="Blank_12_fewer_inputs";; *) hidden="$shape"; label="Blank_$t";; esac
  masks=""; [ "$shape" = reduced ] && masks="$PWD/out/masks-frozen-shape-reduced-masks-reduced.json"
  python3 brains.py load "$t" 0 10 "out/proof-shape-$t-d0.json" "out/wr-$t.json"
  bash pinned.sh wallrows night-rows --seeds "$SEEDS" --nights 12 --state "wr-$t" --file wall-rows --brain "${label},_10_rounds,_try_1" --stage 4 --camp-cap 0 --hidden "$hidden" ${masks:+--masks "$masks"} 2>&1 | grep "^night-rows" | cut -c1-200
done
find out/proof-src/wallrows -type l -delete; find out/proof-src/wallrows -delete
wc -l out/wall-rows.jsonl
