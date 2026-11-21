# Brief: the stocky hero (session feed-the-towers-art)

From shift-game-design, 21 Nov 2026. Board card: hero (`board hollowtide start hero '<what>' --by feed-the-towers-art`). Read /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/CLAUDE.md first, then the hollowtide-add-to-game skill.

## What he wants

The real hero replaces the placeholder (KayKit H2 Barbarian on the shared rig). He approved the stocky concept on 20 Nov:

- /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/hero-concept/hero_turnaround.png (front, side, back)
- /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/hero-concept/hero_action.png and hero_weapons.png
- notes.md beside them

Style: Warcraft 3 feel, chunky low poly, big head and hands, KayKit palette (docs/DESIGN.md, the art section).

## What the hero does in the game (each needs a move)

Idle, walk and run (he is fast), bow shot, axe or sword swing (he shifts between bow and sword: show which is in hand), chop a tree and mine a rock by hand, carry a visible stack of up to 10 items on his back, unload, die and come back at the fire. DESIGN.md line 17 has the list.

## How

1. Reuse first: keep the shared KayKit rig so every existing clip (walk, attack, carry) still plays on the new body. Build the body in Blender (launcher `blender-for-claude`, the blender MCP tools) to the concept, rigged to that skeleton. Each part moves only the way its real joint allows.
2. It arrives through the look table (unity/Assets/Hollowtide/World/Resources/World/Looks.json, the hero row), never a kind name in code. `make thing ID=<hero id>` lists what it must have.
3. Before he sees it: pictures of the hero walking across several frames, the bow shot and the swing at full effect, the carried stack, from four sides (Parade.cs PhotoAround). Put them on the card.
4. You never build Unity yourself: ask shift-audit for a side build with the proof scene that shows the hero, and it swaps into his game when green.
5. Files you write: art sources under docs/art/hero/, the model and clips under the hero's own folder in unity/Assets (say which before writing), the hero row in Looks.json. Anything else, ask its owner (world for drawing code).
6. Finish: card to review with check look and a line saying what right looks like ("the hero matches the turnaround from four sides; the stack sits on his back while he runs"). Message shift-game-design. Commit your files by path; shift-game-design pushes.

Report start, a ping every 15 minutes and stop on the card. Plain words, no em dashes.
