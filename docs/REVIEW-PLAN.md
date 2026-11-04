# Review plan, asked 4 Nov

Once the current build lands (mountains, smaller towers, gate, map list, ins and outs), three kinds of review run, split across the sessions and Codex, before the next round of fixes.

## 1. Player journeys: every outcome must be possible and make sense

Owner: shift-game-collect-info (reads code, runs the hidden web build with the admin and playtest flags, never guesses). One file: docs/JOURNEYS-<date>.md, one section per journey, each step with: what the player does, what should happen, what happens, verdict (works, broken, illogical, missing), who owns the fix.

Journeys:
1. First minute at ring 0: gather by hand, carry to the fire, pile up, place a lumber camp, a belt to the fire, a fletcher, a belt to a tower, a palisade, the first night.
2. Belts in every shape: hand drawn, auto-connect, a corner, a merge into a side, a fork dropped on a belt, a fork with three outputs, belts into every input side of a refiner, two items on one belt, a belt ending in the open, take down a piece, a run, a fork, repair a cut.
3. Walls: a ring round a tower, across a belt (gate), across a building, in the fog, on rock, on the frozen lake; what enemies do to each; repair by hand.
4. Towers and ammo: each tower with each feed, the ammo pick per target, a frozen tower, an empty hopper at night, the hero's hand feeding both columns.
5. Night: dusk preview and banner, each enemy's behaviour against walls, towers and the fire, the boss, dawn.
6. Winter: the frozen lake lane, the belts slowing, the woods not regrowing, the light.
7. Ring 2: barracks and units, target rules, outposts and the wave preview, an expedition to a rift, the warden, closing a rift.
8. The equilibrium world and the admin panel: every button and slider does what it says.
9. Losing and winning: the fire going out, the end screens, Play again, restart on another map.
10. The phone: every journey above with a finger, in landscape, from the home screen icon.

## 2. Codex second opinions, three runs

Owner: shift-game-design runs the codex-review skill, one run per area, each on the files of that area with the design and the contract attached as context:
- Run A: sim/ against docs/DESIGN.md sections 1 to 8 and 11b: rules that disagree with the design, states the player can reach that the code does not handle, determinism risks.
- Run B: unity/Assets/Hollowtide/UI/ and Bridge/: flows that can dead end, commands sent with wrong ids, feedback missing after an action, touch versus mouse differences.
- Run C: unity/Assets/Hollowtide/World/ and content/: things drawn that lie about the state, missing feedback for an event, performance traps (allocation per frame, one object per enemy).
Findings go to the owning worker through shift-game-design.

## 3. Look of every shot and every move, with references

Owner: shift-game-collect-info writes docs/art/VFX-BRIEF.md with web references (Warcraft 3, Mindustry, Tower Factory, Kingdom, and whatever looks right) for: the fireball (a real flame with a tail, smoke, a burst on landing, scorched ground), the frost shot and its frost area on the ground (a spreading rime circle, ice crystals, slowed enemies tinted and trailing mist), the lightning arc (a jagged bright line that jumps, a flash on each target), the holy pulse (an expanding ring of light), the catapult rock (an arc, dust and a crack on landing), arrows (an arc, a stick), and each hero and unit move with each weapon (bow draw and release, sword swing with a trail, axe chop, pick swing), each enemy's walk, attack and death, each tower's firing motion. One reference picture or link per item plus three plain lines on what makes it read. shift-world builds the shots and towers from it, shift-feel the hero, units and enemies.

## Order

Journeys and the VFX brief start as soon as the build lands; the Codex runs follow the same day; fixes are routed by shift-game-design; a new build; a second journeys pass on the fixes.
