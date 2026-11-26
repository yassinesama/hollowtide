# STATE-art (feed-the-towers-art), 25 Nov 2026

Job: card belt-looks, BRIEF-next-build.md section D (plank, stone, iron look for the belt and its pieces). Card is in review (look).

## Done
- First round, the cheapest look: today's belt models with other colours, no shape change. Plank: pale yellow sawn boards (four a tile), orange beams. Stone: mid grey flagstones (two staggered rows a tile, darker than snow and than a stone block), dark grey beams. Iron: dark plates with a bright rib and four rivets each, iron beams, light straps.
- Two sheets, each four rows (wood for comparison, plank, stone, iron): belt_steps (straight, junction, corner) and belt_blocks_steps (gate shut, filter, overflow, bridge with a belt under it). Signs, arrows and the gate's striped bar keep their own colours.
- Script: docs/art/belts/belt_steps.py (headless Blender). It loads build_belts.py and build_belt_blocks.py, recolours the frame per step (the FRAME table) and draws a band picture per step (plank_band, stone_band, iron_band). STEPS_SHOTS=belts or blocks renders one sheet. Pictures only, no game files.
- Pictures (not in git): docs/playtest/2026-11-25-belt-looks: per sheet, summer and winter at the game's opening distance and one closer. All six on the card.

## Not done
- Nothing exported: the lead said no export before he answers the card.
- Winter in the pictures is only white ground; the game also puts snow patches on the frame (BeltRenderer _SnowPatch) and none on the band (Oak.cs _NoSnow).
- The junction's middle platform takes the frame colours, not the band picture.

## For others (when he says yes)
- Cheapest way into the game: one band picture per step (belt_band_plank.png etc.) plus the frame recolour, either as separate glbs per step or as a palette swap in BeltRenderer. That choice is world's and shift-audit's; nothing is exported yet.

## Card FTT-090 art-retire (25 Nov, after building-models-2): old stone camp and sawmill retired
- His Verified keeps the fuller stone lumber camp and sawmill (c310772f, Art/Feel/wood-set). The floor only versions are gone from what is left of them: the two review copies docs/oak/lumber_camp_stone.glb and docs/oak/saw_table_stone.glb (and their lines in docs/oak/manifest.json), the stone branch of docs/art/wood-set/build_feel_makers.py (it now builds and pictures only the plain camp and sawmill), the two dead names on build_oak.py's showcase stage, and the oak README lines that still listed them.
- Kept on purpose: build_oak.py's build_saw_table and build_lumber_camp keep their stone switch (the stone deck is shared with the mason, forge, mine and others, and building_steps_headless.py draws "stone today" with it); the icon lumber_camp_stone.png and the ArtTable and world-facts names (they name the new model); the review pictures in docs/playtest/2026-11-25-building-steps.
- Seen, not touched (not stone): docs/oak/lumber_camp.glb and docs/oak/saw_table.glb are stale oak copies too since 5552a188; docs/tools/oak_sync.py would drop them on its next run.

## Card FTT-094 storehouse-art (26 Nov): the open storehouse rack in four steps
- Four models, 2 by 2 tiles (2 m a side), in unity/Assets/Hollowtide/Art/Feel/wood-set: storehouse_open.glb (plain, 1 shelf, log posts on stones), storehouse_open_plank.glb (2 shelves, plank floor and ends, plank lean-to roof), storehouse_open_stone.glb (3 shelves on cut stone posts, slate roof), storehouse_open_iron.glb (4 shelves in an iron frame with X braces, metal sheet roof). The step files follow the game's naming (file, file_plank, file_stone, file_iron), so OakMotion and LevelFile find them.
- Open at the front (south, -z) and the back; the roof is high at the front so the shelves stay visible from the play camera.
- One part only, storehouse_open_frame, and no goods: the world draws the stock (card FTT-095).
- Empty spots for the world, all facing south: storehouse_open_shelf_1 to _4 (bottom first) at the middle of each shelf's top, at y 0.18, 0.68, 1.18, 1.68; their node scale is the free box on the shelf in metres (x 1.5, y 0.42, z 1.0). storehouse_open_sign is the middle of the sign's blank face (z -0.73, above the top shelf), scale = the picture size 0.5 by 0.3.
- Builder: docs/art/wood-set/build_storehouse_open.py (uses the building step kit). Export and pictures: docs/art/wood-set/storehouse_headless.py (STORE_PICS_ONLY=1 for pictures only). Pictures (not in git): docs/playtest/2026-11-26-storehouse-open, empty and with stand-in logs.
- The old 4 by 4 storehouse_rack files are untouched: the game still uses them until world switches the look row ("oak": "storehouse_open") with FTT-095. Unity makes the .meta files on its next import; commit them then.
- Also committed the 18 .glb.meta files of the plank and iron building models (b30b988a).
