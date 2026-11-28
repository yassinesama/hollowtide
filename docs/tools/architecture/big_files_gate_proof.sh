#!/bin/bash
# The commit gate red then green on the small files rule (FTT-415), with nothing staged in the shared index.
#   bash docs/tools/architecture/big_files_gate_proof.sh
# A private copy of the index gets HEAD plus a made-up rules file of 700 lines (red: B18a rises), then the same lines as two files of
# 350 (green). The files exist only as git objects; the working tree and the shared index are not touched.
ROOT="$(cd "$(dirname "$0")/../../.." && pwd)"
IDX="$(mktemp)"
trap 'rm -f "$IDX"' EXIT
export GIT_INDEX_FILE="$IDX"
git -C "$ROOT" read-tree HEAD
line() { for i in $(seq 1 "$1"); do echo "        // a line of a made-up rules file, $i"; done; }
blob() { { echo "#nullable enable"; echo "namespace Hollowtide.Sim { public sealed partial class World {"; line "$1"; echo "} }"; } | git -C "$ROOT" hash-object -w --stdin; }
gate() { python3 -I "$ROOT/docs/tools/architecture/health.py" --quick; }
# 28 Nov (FTT-458): a new rules file must be in the part map, so the made-up files are listed there; only the size is on trial here.
map=$(bash "$ROOT/docs/tools/architecture/parts_list_in_map.sh" towers sim/Core/World.SizeProof.cs sim/Core/World.SizeProof.Part.cs)
git -C "$ROOT" update-index --add --cacheinfo 100644,"$map",docs/design/rules-parts.json

git -C "$ROOT" update-index --add --cacheinfo 100644,"$(blob 697)",sim/Core/World.SizeProof.cs
echo "== one file of 700 lines (expect refused, B18a rises):"
gate; red=$?
git -C "$ROOT" update-index --force-remove sim/Core/World.SizeProof.cs
git -C "$ROOT" update-index --add --cacheinfo 100644,"$(blob 347)",sim/Core/World.SizeProof.cs
git -C "$ROOT" update-index --add --cacheinfo 100644,"$(blob 347)",sim/Core/World.SizeProof.Part.cs
echo "== split in two files of 350 (expect passed):"
gate; green=$?
echo "proof: one big file exit $red, split exit $green"
[ "$red" != 0 ] && [ "$green" = 0 ]
