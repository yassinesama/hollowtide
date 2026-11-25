# Brief: numbers typed outside the rows (feed-the-towers-map, 25 Nov)

His words: "I want every number with one source of truth and also editable dynamically (game restart)". The Mac game reads content/*.json and content/maps/ from the folder at each start (unity/Assets/Hollowtide/Bridge/ContentSource.cs, MapsFromRepo). So an edit there reaches the game on reopening. Find what does NOT. Reading only: no edit, no heavy run.

List in docs/briefs/RESULT-numbers-audit.md, each with file:line, the value, what it changes in play, the row and field it should move to, and how sure you are. Read the line before listing it.
1. Balance numbers typed in sim/ (prices, damage, speeds, rates, counts, timings, factors, caps per fire level). Not the physics of the grid, not a maths epsilon. Defaults used when a row has no field count: say if any row relies on one.
2. A number in two places: two rows or files that must agree, or a row and code; say whether a check already ties them.
3. Sentences that type a number a row holds ("1 wood is 1 bolt"), in content/ or in the screens.
4. Anything read once at build (Looks.json, Resources) that a player would call balance.
5. What a saved game does when a number changed: does loading it use the new rows, its own, or refuse (sim SavedContent, SaveSlot)? Same for replays: one line, he does not care about them now.

Order by how likely he is to tweak it (towers, feeds, camps, belts, unloaders, monsters, waves first). Commit by explicit path with STATE-map.md. Card numbers-in-rows. One line to feed-the-towers-lead: how many of each, the top five, the saved game answer.
