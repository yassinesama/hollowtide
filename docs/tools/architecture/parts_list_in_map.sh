#!/bin/bash
# For the gate proofs: writes a git object of the staged docs/design/rules-parts.json with made-up files added to one part, and
# prints its id, so a proof can stage it with update-index. The working tree is not touched.
#   bash docs/tools/architecture/parts_list_in_map.sh <part id> <path> [<path> ...]
ROOT="$(cd "$(dirname "$0")/../../.." && pwd)"
part=$1; shift
git -C "$ROOT" show :docs/design/rules-parts.json | python3 -I -c '
import json, sys
m = json.load(sys.stdin)
next(p for p in m["parts"] if p["id"] == sys.argv[1])["files"] += sys.argv[2:]
print(json.dumps(m, indent=1))' "$part" "$@" | git -C "$ROOT" hash-object -w --stdin
