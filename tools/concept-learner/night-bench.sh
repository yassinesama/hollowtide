#!/bin/bash
# Times candidate waves for a night on the bench: each wave against some counts of one tower kind (the map's own arrow tower kept),
# then the hero alone. Usage: bash tools/concept-learner/night-bench.sh <log name> "<wave>" ["<wave>" ...]
here="$(cd "$(dirname "$0")" && pwd)"; root="$(cd "$here/../.." && pwd)"; log="$here/out/$1.log"; shift
: > "$log"
for w in "$@"; do
  echo "== $w" >> "$log"
  for kc in "volley_tower 1,2,3,4" "arrow_tower 3,5,8,12"; do
    set -- $kc
    make -C "$root" concept-learner-chunk ARGS="bench-time --wave $w --towers $1 --counts $2 --keep-tower yes" 2>&1 | grep -E "^(runner|husk|bone|bat|exploder)" | awk -F'|' '{print $2"|"$3"|"$4"| last kill"$5"| left"$6"| wall"$8"| lost"$9"| fire"$10"| kills"$11}' >> "$log"
  done
  make -C "$root" concept-learner-chunk ARGS="bench-hero --stands scripted --waves $w" 2>&1 | grep -E "^scripted" | grep -v "night 1 as" | awk -F'|' '{print " hero alone | kills"$3"| dealt"$4"| fire"$10"|"$11"| life lost"$12"| deaths"$13}' >> "$log"
done
echo done >> "$log"
