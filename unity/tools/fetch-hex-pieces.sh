#!/usr/bin/env bash
# Pull a few pieces of the KayKit Medieval Hexagon pack (CC0) from GitHub into one folder of the
# Unity project: each glTF file, its .bin, and the shared texture. Only the pieces named below.
#
# Usage: unity/tools/fetch-hex-pieces.sh <output folder>
set -euo pipefail

OUT="${1:?output folder, e.g. unity/Assets/Hollowtide/Resources/HexFull}"
RAW="https://raw.githubusercontent.com/KayKit-Game-Assets/KayKit-Medieval-Hexagon-Pack-1.0/main/addons/kaykit_medieval_hexagon_pack/Assets/gltf"
UA="Mozilla/5.0"

PIECES=(
  buildings/blue/building_mine_blue
  buildings/blue/building_blacksmith_blue
  buildings/blue/building_tower_A_blue
  buildings/blue/building_market_blue
  decoration/props/resource_lumber
  decoration/props/resource_stone
  decoration/props/crate_A_big
  decoration/props/crate_A_small
  decoration/props/barrel
  decoration/props/sack
  decoration/props/target
  decoration/nature/rock_single_C
  decoration/nature/rock_single_E
)

mkdir -p "$OUT"
echo "$(date +%H:%M:%S) fetching ${#PIECES[@]} pieces into $OUT"
for p in "${PIECES[@]}"; do
  name="$(basename "$p")"
  curl -fsS -A "$UA" -o "$OUT/$name.gltf" "$RAW/$p.gltf"
  curl -fsS -A "$UA" -o "$OUT/$name.bin" "$RAW/$p.bin"
  echo "$(date +%H:%M:%S) got $name"
done
# The texture every piece points at.
tex="$(grep -o '"uri"[^,}]*png"' "$OUT/building_mine_blue.gltf" | head -1 | cut -d'"' -f4)"
echo "$(date +%H:%M:%S) texture named in the files: $tex"
if [ ! -s "$OUT/$(basename "$tex")" ]; then
  curl -fsS -A "$UA" -o "$OUT/$(basename "$tex")" "$RAW/buildings/blue/$tex" || echo "texture not beside the files, fetch it by hand"
fi
echo "$(date +%H:%M:%S) done"
