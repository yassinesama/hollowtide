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

## Card FTT-111 unloader-art (26 Nov): the unloader as a small gatehouse of the fire hall, four steps
- Four models, 2 by 2 tiles, in unity/Assets/Hollowtide/Art/Feel/wood-set: unloader_hall.glb (plain: rough boards on log posts on field stones, bare plank roof, sign on a pole), unloader_hall_plank.glb (the hall's level 1: square capped posts, timber belt, plank rail, lanterns, lit windows), unloader_hall_stone.glb (level 2: pale stone panels in a timber frame, stone ring round the arch, parapet with merlons, red banner east), unloader_hall_iron.glb (level 3: the stone step strapped in iron, iron bands on the posts, two pinnacles with pennants at the back). Same footprint and foot height (1.3 m) in every step, so a step only swaps the file.
- The story it shows: a crate on the roof tips into a hopper, the goods drop inside and leave on a short belt out of the arched door in the south face (the output side at rotation 0).
- Parts, the same in every step: unloader_hall_frame (still), unloader_hall_crate (OakMotion rocks any "_crate" part; pivot on the hopper's north lip), unloader_hall_tread (the short belt's band, items run south, out), empty unloader_hall_sign = the middle of the sign board's face, scale = board size 0.72 by 0.56. The board leans back 35 degrees like today's code sign (Quaternion.Euler(-35, 0, 0)); the empty itself carries no turn, so world adds the UnloaderSign there with that turn.
- Builder: docs/art/wood-set/build_unloader_hall.py, loaded after build_main_base.py so it reuses the hall's own pieces (corner_posts, lit_window, square_rail, battlements, pinnacle, banner, stones, frustum). Export and pictures: docs/art/wood-set/unloader_headless.py (UNL_PICS_ONLY=1 for pictures only). Pictures (not in git): docs/playtest/2026-11-26-unloader-hall, also on the card.
- Not done, for world: the look row still says "oak": "unloader" (Models/oak/unloader.glb) and WorldGame.Looks.cs OakUnloader adds its own post and board at fixed spots. Switching to unloader_hall means reading the unloader_hall_sign spot instead and not adding the extra post. The steps (faster, sturdier) are rules and content work, not art. Unity makes the .meta files on its next import; commit them then.

## Card meteor-impact-art (26 Nov): where the necromancer's meteor lands
- Three files beside meteor.glb in unity/Assets/Hollowtide/Art/Feel/missiles, origin on the ground at the point of impact: meteor_crater.glb (crater_rim in the oak palette material; crater_floor and crater_heart in the glowing material "meteor_impact"), meteor_debris.glb (debris_1 to 5, each origin at its own centre, placed where it rests 1.7 to 2.6 m out), meteor_scorch.png (512, see through edges, meant flat on the ground 6 m wide, the blast is 3 tiles each way).
- Crater 3.2 m across, rim crest 0.3 m; the floor sits just above the ground (0.025 to 0.055 m) so the terrain does not cover it. About 1060 triangles for the crater, 80 a chunk.
- The glow is a separate map on emission, as on the meteor: world fades the emission strength to cool the crater (pictures: hot, cooling, cold).
- Builder: docs/art/meteor/build_impact.py (-- --no-export for the blend and maps only). Pictures: docs/art/meteor/shoot_meteor.py crater|debris|landing <out.png>. The crack recipe is docs/art/meteor/lava_kit.py, shared with build_meteor.py (refactor proven: meteor maps identical).
- Pictures (not in git): docs/playtest/2026-11-26-meteor-impact, on the card.
- For world (follow up card): point the meteor row's landing at these (crater model, debris models instead of plain stones, the scorch picture instead of the Scorch blotch), values on the row only. Unity makes the .meta files on its next import; commit them then.

## Card FTT-021 step-models (26 Nov): own models for the tesla iron step and both barracks steps
- Stick maker and point maker were skipped: they left the game in 161d3534 (rows in retired/arrow-bundles); the lead agreed.
- tesla_tower_iron.glb (Art/Feel/wood-set): the stone tower strapped in iron. Iron bands on the stone body, frame and braces in dark iron (METAL recolour), an iron cap on each post and a lightning rod with a copper tip rising from each top corner. Same five parts and joints as the wood model (the export refuses otherwise). Built by tesla_iron in docs/art/wood-set/build_building_steps.py; DRAWN now lists ("plank", "iron") for the tesla tower. Export: STEPS_EXPORT=iron with building_steps_headless.py -- tesla_tower.
- barracks.glb and barracks_stone.glb (Art/Feel/wood-set), 3 m square, one part barracks_frame, nothing moves. Wood: a log hall on the north half with a board roof, a door and two lit windows facing south, a straw dummy and a spear rack in the yard, a flag pole with a red banner. Stone: the same hall in cut stone on flagstones, slate roof, iron strapped door, two small turrets with merlons on the hall's south corners, a red banner, low stone walls on the yard's sides. Until now level 1 was the KayKit blue hex model; barracks.glb replaces it by its name (the look row's "oak": "barracks" now finds a file), so the two steps match.
- Builder: docs/art/wood-set/build_barracks.py. Export and pictures: docs/art/wood-set/barracks_headless.py (BARRACKS_PICS_ONLY=1 for pictures only). The pictures put the old KayKit model beside the new ones.
- Pictures (not in git): docs/playtest/2026-11-26-step-models (barracks) and docs/playtest/2026-11-25-building-steps (tesla_tower_play, tesla_tower_iron_sides).
- Not done until a side build with ICONS=1: the art table (so make thing says "drawn by its own model"), the icons barracks.png, barracks_stone.png and tesla_tower_iron.png redrawn from the new models (IconRender reshoots every building with a model of its own), the .meta files of the three glbs (commit them then).
- Gotcha: a headless picture script that renames objects to stand several steps side by side must rename their mesh data too, or assemble() of the next step deletes the earlier step's mesh by name (the wood barracks came out invisible).
