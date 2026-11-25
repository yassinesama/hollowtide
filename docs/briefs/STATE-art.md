# STATE-art (feed-the-towers-art), 25 Nov 2026

Job: card heavy-check, BRIEF-heavy-monsters-check.md. Reading only, nothing built, nothing imported into the game.

## Done
- Answer: docs/briefs/RESULT-heavy-monsters.md (copies per monster and what the checklist still asks, the look at lowest cost, forms versus one row per heavy kind, what happens after night 12, the armour rule).
- Copies tried on a throwaway copy of the data with pack.py's own export, import and check (script in this session's scratchpad, not kept): every non boss monster as heavy_<id>.

## Found on the way
- The after night 12 numbers are in content/maps/abbey.json "afterLastNight", not typed in code (the brief said code).
- A crowd look row's top level "prop" means "this is the exploder" (WorldGame.Exploder.cs:17), so it cannot be reused for a shield and a second exploder kind would clash.
- An unused shield model is in the project: unity/Assets/Hollowtide/Resources/Props/Skeleton_Shield_Large_A.fbx

## Next (not started, nobody asked yet)
- If he picks heavy_runner: map adds the row and the waves, world adds the look row (and the shield entry if wanted), shift-audit runs the build and the icons.
