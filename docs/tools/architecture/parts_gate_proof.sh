#!/bin/bash
# The commit gate red then green on the part map rule (FTT-458), with nothing staged in the shared index.
#   bash docs/tools/architecture/parts_gate_proof.sh
# A private copy of the index gets HEAD plus a made-up rules file that docs/design/rules-parts.json does not list (red: PARTS names it),
# then the same file with the map listing it in the part towers (green). The files exist only as git objects; the working tree and the
# shared index are not touched.
ROOT="$(cd "$(dirname "$0")/../../.." && pwd)"
IDX="$(mktemp)"
trap 'rm -f "$IDX"' EXIT
export GIT_INDEX_FILE="$IDX"
git -C "$ROOT" read-tree HEAD
NEW=sim/Core/World.TowersPartProof.cs
gate() { python3 -I "$ROOT/docs/tools/architecture/health.py" --quick; }
blob=$(printf "#nullable enable\nnamespace Hollowtide.Sim { public sealed partial class World { } }\n" | git -C "$ROOT" hash-object -w --stdin)
git -C "$ROOT" update-index --add --cacheinfo 100644,"$blob",$NEW

echo "== a new rules file the part map does not list (expect refused, PARTS names it):"
out=$(gate); red=$?
echo "$out"
echo "$out" | grep -q "PARTS  $NEW" || red=0

listed=$(bash "$ROOT/docs/tools/architecture/parts_list_in_map.sh" towers $NEW)
git -C "$ROOT" update-index --add --cacheinfo 100644,"$listed",docs/design/rules-parts.json
echo "== the same file listed in the part towers (expect passed):"
gate; green=$?
echo "proof: unlisted exit $red, listed exit $green"
[ "$red" != 0 ] && [ "$green" = 0 ]
