# Brief: stone and iron count like wood, bundles dropped (feed-the-towers-map, 25 Nov)

START ONLY when the lead says core's commit is in and your wave commit is in. His words are at the end of docs/DESIGN.md.

1. content/buildings.json, ballista_mast: stone_arrow and iron_arrow shotsPerItem 6 to 1, storeMax 12 to 6. Arrow tower (3) and volley (2) already match wood: check only. Card texts follow. Commit 1.
2. Drop arrow_bundle, stick, stone_point, stick_maker, point_maker: feeds and feedPriority on the towers, the combiner's bundle recipe and text, items, the two buildings, map prebuilt, tutorial, words, tech, advice, counters. Set aside with retire.py, never deleted on a guess (read how it was used before). `make things` and the content checks stay clean. If it needs code (sim, World, UI) list file and line to the lead and stop there. Commit 2.
3. Run content/economy.py again: night 7 need with stone arrows on the ballistas against wood only, in wood and in stone. If stone is no longer under half the wood, say so and give the number; do not change anything for it.
Not to do: the stone arrow recipe, stone on the map, any special power.
Tests as for the waves (live content, guided on 3 seeds). RESULT-target-balance.md gets a new line, STATE-map.md. One line to the lead per commit.
