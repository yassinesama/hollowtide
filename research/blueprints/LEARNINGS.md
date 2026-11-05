# Blueprints and copy-paste: what Mindustry, Factorio and Satisfactory do, and the three rules Hollowtide should copy

Written 2026-11-05 by shift-game-collect-info for shift-ui, who is building the blueprint stamp. A blueprint (Mindustry says schematic, Satisfactory says blueprint, this doc says stamp) is a saved group of built tiles that the player can put down again in one go, like a rubber stamp. Every claim below names its source: the official wikis, or the Mindustry source code on GitHub (file and method). Pictures are in /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/research/blueprints/img and the three drawn diagrams are made by /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/research/scripts/blueprint_diagrams.py so they can be redrawn.

The short version: Mindustry is the one to copy. It ships on phones, it places whatever fits and skips the rest without asking, and on a phone the stamp is pinned to the middle of the screen while the map slides under it. Factorio has the best selection and rotation feel for a mouse. Satisfactory shows what NOT to do for us: a whole stamp refused because one corner touches something.

## 1. The eight pictures, with the rule under each

### Picture 1. Factorio: selecting what goes in the stamp

![Factorio selection](img/factorio-Blueprint-example-02.png)

Source: https://wiki.factorio.com/Blueprint section "Create a blueprint".

- You hold the blueprint tool, press and drag a box. Every player-built thing inside the box gets a green corner mark while you drag, so you see what you are about to copy before you let go. Ground, trees and rocks never get a mark: only built things count.
- Letting go opens the setup window (picture 2). Pressing Q while dragging cancels.
- The little strip at the bottom shows the count of each thing inside the box (16 walls, 4 turrets, 1 pole) live while you drag. That strip is the cost preview for free.

### Picture 2. Factorio: the setup window after you let go

![Factorio setup](img/factorio-Blueprint-example-03.png)

Source: https://wiki.factorio.com/Blueprint sections "Blueprint icon setup" and "Placing the blueprint".

- Right-click a thing in the preview to drop it from the stamp, left-click to put it back. So a sloppy box is fine, you tidy it here.
- The game picks up to four icons for the stamp from what is inside (turret, wall). You can change them. The stamp is named later or never.
- "Snap to grid" is optional: a stamp can be told "I am 4 wide, line me up on a 4 grid" so repeated stamps tile edge to edge without gaps. Off by default.
- The Components list is the bill: 16 walls, 4 turrets, 1 pole.

### Picture 3. Factorio: the ghost on the ground before you click

![Factorio ghost](img/factorio-Blueprint-example-04.png)

Source: https://wiki.factorio.com/Blueprint "Placing the blueprint" and "Additional information"; https://wiki.factorio.com/Ghost.

- The whole stamp hangs on the mouse as a green see-through ghost. R turns it a quarter turn clockwise, Shift R the other way, H and V flip it. Each stamp remembers its own last rotation (wiki, History 0.15.0), so picking it again gives it back the way you left it.
- A normal click puts down ghosts (plans) for every tile, and robots or the player build them later. For us there are no robots, so a click builds at once; keep the ghost colour though.
- Refusal rule: if ANY tile of the stamp lands on something that is in the way, the normal click is refused and nothing is placed ("The blueprinted building cannot be placed if there are any buildings in the way"). Holding Shift places the tiles that fit and skips the blocked ones, and also marks trees and rocks under the stamp to be cleared. Ctrl Shift goes further and marks the buildings in the way for removal too.
- A tile that already holds the exact same thing is not "in the way": it is counted as done and skipped silently. That is what makes stamping a row next to an old row painless.
- Stamps can be placed from the map view too, as long as the area was explored (wiki). The game refuses anything in the black unexplored part; same as our out_of_fog.

### Picture 4. Satisfactory: the box you design in

![Satisfactory designer box](img/satisfactory-Blueprint_mk1_content.png)

Source: https://satisfactory.wiki.gg/wiki/Blueprint_Designer, section "Usage".

- Satisfactory does not copy from the live world. You build inside a special 32 by 32 by 32 metre frame (the Blueprint Designer) and save what is inside. Anything poking out of the frame cannot be placed inside it at all.
- Upside: a stamp is always a clean, finished design. Downside: making one is a chore, you walk to the frame, build, walk back. For a two-minute-day jam game this is the wrong trade: the player must be able to copy what they just built where they stand.
- Dismantling: a stamp placed in the world keeps a hidden id, so later a "blueprint dismantle mode" can pick up the whole stamp in one click, even after you removed part of it (https://satisfactory.wiki.gg/wiki/Blueprint, "Dismantle mode"). Worth stealing: a stamped group remembers it was a group, so undo or remove can take it all back.

### Picture 5. Satisfactory: the save screen

![Satisfactory save screen](img/satisfactory-Blueprint_Designer_UI.png)

Source: https://satisfactory.wiki.gg/wiki/Blueprint_Designer, "User Interface".

- Name, description, folder, icon, icon colour, and the cost on the right (1 plate, 2 beams here). Cost is shown at save time and again in the build menu.
- Everything here is optional for us except the cost and some picture of the stamp. Mindustry draws a tiny picture of the stamp itself as its icon (code: Schematics.getPreview renders the tiles into a texture); that beats asking a phone player to type a name.
- Placing in Satisfactory: a white arrow shows the stamp's "front"; the hologram snaps to the centres of earlier stamps and to floor tiles; pressing R during placement switches on auto-connect, which tries to join the stamp's belt ends to belt ends within two floor tiles and shows the join before you click. If any part clips something ("encroaches"), the whole hologram turns red and the click does nothing; the player nudges it with arrow keys in one metre steps (https://satisfactory.wiki.gg/wiki/Blueprint, "Construction", "Snapping", "Hologram lock and nudge mode"). All or nothing, every time.

### Picture 6. Mindustry: the drag box is cropped to what is inside it

![Mindustry crop rule](img/diagram-select-crop.png)

Source: Mindustry source, core/src/mindustry/game/Schematics.java, method create(): it walks the box, finds the smallest rectangle that holds every building, and keeps only those. A box with nothing built inside gives an empty stamp and nothing happens.

- So the player never has to be precise with the box. Drag too big, the empty margin is thrown away. The stamp's centre is the centre of that cropped rectangle (toPlans: x minus width over 2), and that centre is what hangs on the finger or mouse.
- Half-built things are copied as what they will become (a build in progress counts as its finished block). Things the player has not unlocked yet are dropped from the stamp silently when it is placed (toPlans removes blocks that are not unlockedNow). For us: a stamp holding a stone wall placed in a level 1 game would lose the wall, quietly. Better to grey it and say "needs level 2", see rule 3 below.
- Desktop keys (core/src/mindustry/input/Binding.java): hold F and drag to select, T opens the saved stamps, scroll wheel rotates the stamp in hand, Z flips left-right, X flips up-down, right-click drops the stamp. Guide confirming the keys: https://steamah.com/mindustry-schematic-usage-guide/

### Picture 7. The three refusal rules side by side

![Partial placement](img/diagram-partial-placement.png)

Sources: Factorio wiki "Additional information" (Shift places what fits); Satisfactory wiki "Construction" and "Blueprint snapping" (encroachment refuses the whole hologram); Mindustry code, core/src/mindustry/input/InputHandler.java flushPlans() and MobileInput.java confirm button: every plan is checked one by one with validPlace and only the valid ones are queued. Nothing is asked, nothing is refused as a whole.

- Mindustry's ghost shows each tile green or red on its own while you hover (InputHandler drawPlan, cachedValid per plan), so before the click you already see which tiles will be skipped.
- Mindustry also handles "a plan already there": if the player had queued the same block at that spot it is replaced, not doubled.
- This is the same rule Hollowtide already uses for a dragged row: "refused spots are skipped" (docs/DESIGN.md, 5 Nov, rows by dragging). The stamp should not invent a stricter rule than the row.

### Picture 8. Mindustry on a phone, step by step

![Phone flow](img/diagram-phone-flow.png)

Source: Mindustry source, core/src/mindustry/input/MobileInput.java: the rotate button turns into a copy button when no block is picked (lines around 205 to 225 in the current master), the stamp is created from the dragged box and placed at the camera centre (useSchematic uses Core.camera.position, not the finger), and a small panel bottom left offers save, cancel, flip X, flip Y and rotate while a stamp is in hand (lines around 328 to 345). The tick button places everything that is valid.

- The trick that makes one-finger placement work: the stamp is pinned to the middle of the screen and the player pans the map under it. The finger never holds the stamp. No long press, no two-finger rotate, no drag-and-hold.
- Rotate is a button, never a gesture. Flip is two buttons. Save asks for a name only when the player taps save; a stamp can be used and thrown away without ever naming it.
- Placing on the phone is explicit: tap the tick. On desktop it is the click. Both skip blocked tiles.

## 2. Save, rotate, stamp, cost: the small rules worth knowing

- Mindustry saving: tap save, type a name, saving under an existing name asks "replace?" and overwrites (InputHandler.showSchematicSave). The menu shows a rendered picture of each stamp. Stamps are also text: copy to clipboard gives a string anyone can paste back in (Schematics.writeBase64, readBase64). Factorio has the same export string. Not needed for the jam, but a stamp that is just a list of (tile offset, kind, rotation) is trivially a string, so the door stays open.
- Mindustry rotation: a quarter turn rotates each tile's offset around the stamp centre and adds one to each tile's own rotation (Schematics.rotated). Belt tiles turn with it, so a belt flowing east flows north after one turn. For our belt tiles with an in side and an out side: turn both sides by the same quarter. A fork (no fixed arrows) and a tower (takes on all four sides) are unchanged by rotation apart from their offset.
- Factorio rotation: R rotates around the stamp centre, and the stamp remembers its last rotation independently of the general build rotation. Flipping is refused for stamps that cannot mirror (rail signals); for us nothing is handed, so flips are always fine.
- Cost: Factorio shows the component counts during the drag and in the setup window; Satisfactory shows the cost at save time and in the build menu; Mindustry shows the cost next to the stamp in the menu and the core must hold the resources, the builder unit then builds the tiles one at a time in queue order. For Hollowtide the stamp cost is the sum of the tile prices (belt 0.5 wood, fork 1, merge 1, tower prices unchanged) and it must come out of the pile at once, like a drag row does; a stamp that costs more than the pile holds is where the Factorio "place what fits" idea bites: place in order until the wood runs out, and show the not_enough_x reason once, not once per tile.
- Snapping: Mindustry stamps are on a tile grid, centre on the cursor tile, no sub-tile. Factorio the same plus an optional snap-to-grid size. Satisfactory snaps to metre steps and to the centres of earlier stamps. Hollowtide is a tile game since 5 Nov, so the stamp snaps to tile centres and nothing else; a 2 by 2 stamp with an even width should pick a corner rule once and keep it (Mindustry uses integer division width over 2, so the "centre" of a 2 wide stamp is its right column; it is consistent, which is all that matters).
- Out of sight: Factorio refuses placement in unexplored map; Mindustry refuses tiles the team has not discovered (create() skips buildings not isDiscovered, validPlace refuses dark tiles). Our out_of_fog reason covers the same thing per tile, and under the skip rule it just skips.

## 3. The three rules Hollowtide should copy (phone and mouse, one tile per thing)

Rule 1, from Mindustry: place what fits, skip the rest, say nothing. The stamp ghost shows every tile green or red on its own as it hovers. The click or the tick places every green tile and skips every red one, in one command, with one sound. No "cannot place" box, no all-or-nothing. A tile that already holds the same thing counts as placed (Factorio's quiet skip). This is already the row rule in docs/DESIGN.md (5 Nov), so the stamp is the row rule extended to a rectangle. Worked example: a 3 by 3 stamp of eight arrow towers around one fork lands with its east column on a rock; six towers and the fork go down, two towers are skipped, the pile pays for seven tiles.

Rule 2, from Mindustry's phone input: the stamp is pinned to the screen centre on the phone, and the map moves under it; rotate and flip are buttons, placing is a tick. On the Mac the stamp follows the mouse and R rotates, same as Factorio, same key as every other build tool in the game (docs/CONTRACT.md section 7a says one key map for everyone). Never a long press, never a two-finger twist, never drag-and-hold on the stamp itself. Worked example: the player taps the copy button, drags a loose box over their tower row, the row appears green in the middle of the screen, they pan until it sits by the second lane, tap rotate once, tap the tick.

Rule 3, from Mindustry's crop plus Factorio's preview: the box the player drags is cropped to what is built inside it, and before the stamp is ever placed the player sees its picture and its bill. The picture is the stamp drawn small (Mindustry renders it; we can draw tile squares in the tile colours). The bill is the tile counts and the total wood, stone, iron. Locked tiles (a stone wall in a level 1 game) are shown greyed in the picture with "needs level 2" and skipped on placement, not silently dropped the way Mindustry does. Worked example: the player boxes half the map by accident; the stamp comes out as the 4 by 2 rectangle of the six belt tiles and two forks that were inside, the preview says "6 belt, 2 fork, 5 wood".

Things we should NOT copy: Satisfactory's design-in-a-frame (too slow for a jam day) and its all-or-nothing refusal; Factorio's Shift modifier (phones have no Shift, so the Shift behaviour has to be the default); Mindustry's silent drop of locked tiles; any naming step before first use.

## 4. Open questions for shift-game-design and shift-ui

- Undo of a stamp: Satisfactory keeps a group id so a stamp can be removed as a whole. Do we want "remove stamp" as one command, or is the existing Remove per tile enough for the jam? ???
- Does the stamp pay for belt tiles at 0.5 wood each with the running half wood (CONTRACT.md section 5t, price rounding), or should the stamp round its total once? ???
- Where does a saved stamp live between games: in the browser's local storage for the web build, in a file for the Mac app? Mindustry keeps them in the user folder across saves. ???

## Sources

- Factorio wiki, Blueprint: https://wiki.factorio.com/Blueprint
- Factorio wiki, Ghost: https://wiki.factorio.com/Ghost
- Factorio wiki, Keyboard bindings (R rotate, H and V flip, Shift click): https://wiki.factorio.com/Keyboard_bindings
- Satisfactory wiki, Blueprint Designer: https://satisfactory.wiki.gg/wiki/Blueprint_Designer
- Satisfactory wiki, Blueprint (placing, auto-connect, nudge, dismantle, snapping): https://satisfactory.wiki.gg/wiki/Blueprint
- Mindustry source, schematics logic: https://github.com/Anuken/Mindustry/blob/master/core/src/mindustry/game/Schematics.java
- Mindustry source, phone input: https://github.com/Anuken/Mindustry/blob/master/core/src/mindustry/input/MobileInput.java
- Mindustry source, desktop input: https://github.com/Anuken/Mindustry/blob/master/core/src/mindustry/input/DesktopInput.java
- Mindustry source, key bindings: https://github.com/Anuken/Mindustry/blob/master/core/src/mindustry/input/Binding.java
- Mindustry schematic usage guide (keys confirmed by a player): https://steamah.com/mindustry-schematic-usage-guide/
- Saved copies of the pages read, as they were on 2026-11-05: /private/tmp/claude-501/-Users-yassineboujida/28e26918-1cbb-42c8-b191-77ed76e55fdc/scratchpad/bp/pages (session scratch, not in the repo)
