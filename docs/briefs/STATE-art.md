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
- Builder: docs/art/wood-set/build_barracks.py (since FTT-309 the guard hall with four steps). Export and pictures: docs/art/wood-set/gather_headless.py with `-- barracks`; the old barracks_headless.py is in retired/barracks-old-headless.
- Pictures (not in git): docs/playtest/2026-11-26-step-models (barracks) and docs/playtest/2026-11-25-building-steps (tesla_tower_play, tesla_tower_iron_sides).
- Not done until a side build with ICONS=1: the art table (so make thing says "drawn by its own model"), the icons barracks.png, barracks_stone.png and tesla_tower_iron.png redrawn from the new models (IconRender reshoots every building with a model of its own), the .meta files of the three glbs (commit them then).
- Gotcha: a headless picture script that renames objects to stand several steps side by side must rename their mesh data too, or assemble() of the next step deletes the earlier step's mesh by name (the wood barracks came out invisible).

## Card FTT-212 new-monsters-models (26 Nov): the hoard rat, the war drummer and the wraith
- Three part built models in unity/Assets/Hollowtide/Art/Feel/enemies, on the creature palette (export_enemy.py; every colour found exactly): hoard_rat.glb (17 parts), war_drummer.glb (17), wraith.glb (12). Built at full size: the rat 0.95 m nose to rump (1.7 m with the tail), the drummer 1.75 m to the plume (2.05 m to the banner's top), the wraith 2.0 m to the hood. World picks the scale in the present block (other monsters use 0.55 to 0.62).
- Builders: docs/art/enemies/build_hoard_rat.py, build_war_drummer.py, build_wraith.py, all on the new docs/art/enemies/new_monster.py (stage, pose table and key points, export, four sides, side frames, size beside the runner). ENEMY_EXPORT=1 exports; ENEMY_OUT_DIR=<folder> exports elsewhere (use it while the build lock is held, then copy with with-lock.sh --no-grant cp).
- Pose tables (docs/art/enemies/poses/<kind>.json and .points.json, game copies in World/Resources/World/Poses), with a "parents" map beside the joints:
  - hoard_rat: run_0..7 (0.36 s bound), climb_0..3 (hips turned -88 about x and moved, belly to +z; put the origin on the wall face, the "belly" key point is there), eat_0..3.
  - war_drummer: walk_0..7 (1.1 s stride; left beat at walk_0, right at walk_4), war_raises, war_beats, war_roars. Every beat is searched (shoulder ry and rx, elbow, wrist) so the stick's knob lands on its skin, misses 0 to 2 mm, kept in notes.knob_miss_m; the solver also asks the stick to slope about 13 cm down from the fist (an upright stick read wrong).
  - wraith: drift_0..7 (1.6 s float; the hover and bob are in the body's move), attack_rises, attack_lunges, attack_rakes. The see through look is world's material (notes.look); the pictures use alpha 0.6 with a faint cold light, and no shadow.
- Not done, for world (FTT-214): the present blocks, the content rows (FTT-213), the .meta files (Unity makes them on its next import; commit them then).
- Gotchas: a two sided face (the wraith's robe) must have its back on its own points, or Blender calls the mesh not valid and warns at export. Light coloured straps beside bone sticks read as the sticks: straps are dark ("rag"). Pictures under docs/playtest are not in git (.gitignore); they live on the card.

## Card FTT-238 drummer-bigger (26 Nov evening): the drummer half a shield giant tall, banner raised
- Measured in the pictures (beside_pack prints them): the shield giant's game model is 4.0 m to the horns, a pack runner 1.08 m, the drummer 1.84 m to the plume at scale 1.1 and 2.0 m at 1.2. So world draws it at present scale 1.2 (written in the pose table's size note); content size 1.1 stays the rules' business.
- The banner pole's tip went from 1.15 m to 1.65 m above its joint (BANNER_TOP in build_war_drummer.py); drawn at 1.2 its top is 3.3 m, about 2 m above the runners' heads. Joints and poses unchanged, only the banner mesh and the banner_top point moved.
- New helper beside_pack in docs/art/enemies/new_monster.py: the monster at its drawn scale in a knot of five runners, the shield giant's game glb posed beside (walk_0.550), from the south, east, north and west. Picture: docs/playtest/2026-11-26-new-monsters/war_drummer_pack.png, on FTT-212 and FTT-238.
- Gotcha: the commit gate refuses build scripts and pose tables in one commit (two areas), and B6a/B6b refuse either pose copy alone. Commit both pose copies and the points together, then the glb, then the scripts. A new notes key changes world facts; keep new numbers inside an existing note when the golden is staged by someone else.

## Card FTT-239 lightning-tower-look (26 Nov evening): the lightning tower as a big scary coil, four steps
- One builder for every step: build_oak.build_tesla_tower(name, stone=False, step=None) in unity/Assets/Hollowtide/Art/Models/oak/build_oak.py. A black iron mast ("coal") braced by four legs, copper rings stacked up it in a narrowing cone (TESLA_RINGS: 3, 4, 5, 6), a spiked crown with a smooth glowing ball ("crystal_light"), three jagged arcs. Footings: wood field stones and log legs with a rope lashing, plank a boarded plinth, stone a cut stone plinth, iron the plinth strapped in iron with corner spikes and riveted black legs, eight crown spikes.
- Parts unchanged (frame, coil, spark_1..3), so TowerMotion's "coil" code drives it as before: the coil (crown and ball) spins and pulses, the sparks show in turn while charging and turn about the mast. The rings are on the frame round the mast, so a turned arc still lands on its ring. The coil and spark joints moved from 2.3 m to 2.75 m (TESLA_CROWN, now defined above PIVOTS); top of the ball about 3.2 m.
- Files where the game already read them: Models/oak/tesla_tower.glb and tesla_tower_stone.glb, Feel/wood-set/tesla_tower_plank.glb and tesla_tower_iron.glb. Export and pictures: docs/art/wood-set/tesla_headless.py (TESLA_OUT_DIR while the lock is held, TESLA_PICS_ONLY=1). build_building_steps' tesla_plank and tesla_iron are gone; tesla_step calls the one builder.
- For world: the ball and the arcs have no light of their own in the model (the night picture shows them dull); the glow is world's material, as on the other glowing parts. The step icons are redrawn only by a side build with ICONS=1.
- Pictures (not in git): docs/playtest/2026-11-26-lightning-tower, on FTT-140 and FTT-239.

## Card FTT-240 monster-sounds (26 Nov evening): real sounds for the war drummer and the hoard rat
- In the game (content/sounds.json, a7f69d14): DrumBeat plays drum_beat_1-2 (fvcalderan's CC0 kick 3 and 6 played at 0.72 speed, -14 dB, row volume 0.6), RaidHeading rat_squeak_1-3 (qubodup's CC0 squeaky rat, -20 dB), StockEaten rat_eat_1-3 (StarNinjas' CC0 eating crunches at 1.3 speed, -21 dB). Lines in Art/Audio/LICENSES.md, every candidate in docs/sound/CREDITS.md.
- Pick page docs/sound/monster-sounds.html (build_monster_sounds.py <oga folder> [write]): found and made side by side, a game moment each. If he picks another card, change what "write" writes and the clip list of the row.
- Gotchas: the horde war drums loop is a dense roll, its cut takes are small rolls and blur at one a second, so the kick is the default. The messy feast slices can land at the file's end (kept only takes of 0.5 s or more). Run the docs/sound scripts with plain python3 (not -I): they import their neighbours. A sounds.json clip change moves the world facts golden: write it and commit it with the row.

## Card arrow-item-models (26 Nov evening): no model needed
- The fire and stun arrow icons were plain discs because fire_arrow and stun_arrow have no row in Looks.json "items". Plain, stone and iron arrows are rows on the one model Props/arrow_bundle, each with its own "tub" colours (tub, shaft, tip), and the icon render draws from those rows. The lead gave the two rows to world (proposed: fire tip [0.98, 0.45, 0.1] on a dark shaft, stun tip [0.78, 0.88, 1.0] on a pale blue shaft) and an item "look" rule to shift-audit (a row in Looks.json items, or a model file item_<id> as the skull has).
- Lesson: before modelling an item, check its look row; most items are colours on a shared model.

## Card FTT-249 electrified-look (26 Nov evening): the cartoon shock and the shot zapped in the air
- The look is data, one block for every monster: docs/art/shock/shock.json ("shock" for any stunned body, "zappedInAir" for the meteor and stone rows). Sizes are in body heights, so no kind is named; a monster that needs it smaller says so on its effects row. Nothing is in Looks.json yet: world copies the blocks in when it wires it after lightning-rework (FTT-248).
- The shock: the body flickers between bright white with a dark ink line and dark navy with a bright cyan line (every 0.07 s), yellow bolts crawl on it, sparks pop, dark spikes stand up from the top (hair or bones), the body jitters stiff; at the end it goes soot grey for 1 s with the spikes still up and a puff of smoke. Copper (stun under 0.4 s) plays only one bright and one dark flip, one bolt, a few sparks. Stun arrows keep their stars; only the lightning hit plays the shock. Bosses are never stunned (the hound in the pictures is a boss: it shows the look on a four legged body only).
- Zapped in the air: the shot flashes bright on the tower's bolt, bursts (flash ball, ring, pieces flying out, embers for the meteor, dust for the stone), smoke where it was, the pieces fall and lie on the ground with a small dust puff each (his add on), no damage, no crater. The meteor's pieces are meteor_debris.glb at scale 1; the stone's are plain pebbles.
- Pictures: docs/art/shock/build_shock.py (headless, SHOCK_ONLY=runner|giant|hound|meteor|stone), read their numbers from shock.json. In docs/playtest/2026-11-26-electrified (not in git), on the card.
- Gotchas: the outline is a solidify shell with flipped normals and a back face culled emission material; on thin parts (the giant's spikes) it looks blotchy, a shader outline in the game will be cleaner. Marks and smoke need visible_shadow off or their shadows land as odd blobs on the ground.

## Card FTT-271 tesla-sounds (26 Nov evening): pick page done, waiting for his pick
- Page docs/sound/tesla-sounds.html, built by docs/sound/build_tesla_sounds.py <oga folder> [write] (commit 0a6fe4cf). Packs (all CC0, fetch with fetch_oga.py): electricity-game-sound-pack electricity-sound-effects-0 rain-long-thunder synthesized-explosion chunky-explosion battle-at-sea.
- Four groups, each with a game moment: S the shot (S4 is today's shot_tesla.mp3), Z a skull rock zapped, M a meteor zapped, B the buzz while stunned (every B take is a seamless 0.6 s loop).
- "write" puts the first card of each in Art/Audio: tesla_shot_1-2, zap_stone_1-2, zap_meteor_1-2, shock_buzz_loop. If he picks another card, change what "write" writes. Nothing written yet.
- Rows planned: ShotFired.arc gets the new shot clips; ShotZapped.skullRock and ShotZapped.meteor; a loops row shock.buzz with "near": "stunned". The last two need world first (lead told): SoundPlayer keys ShotZapped by projectile, and a "stunned" near loop like "burning".
- After the rows: CREDITS.md and Art/Audio/LICENSES.md lines, the world facts golden with the sounds.json change, then a play check naming where each is heard.
- Gotcha: board image only takes pictures under ~/workspace or ~/Desktop; copy shots into docs/playtest/<date>-<name> first.
- His picks landed (26 Nov evening): S1 and S2 as tesla_shot_1 to 3 on ShotFired.arc (playing), Z2 as zap_stone_1 on ShotZapped.skullRock, M0 as zap_meteor_1 and 2 on ShotZapped.meteor, B0 and B3 as shock_buzz_1 to 3 on the loop shock.buzz ("near": "stunned"). Commits 40a73f0d, e1dfad12, 3a8669e3. The last three rows are silent until world's tesla-sound-hooks. Proof: a side build after that.

## Card FTT-267 day-nature-bed (26 Nov evening): picks in, proof waits for a side build
- Page docs/sound/day-bed.html, builder docs/sound/build_day_bed.py <oga folder> [write]; calm_spans.py finds the calmest stretch of a long recording (no bumps, little voice range). Packs: park-ambiences ambient-bird-sounds bird-chirping-sounds crows-singing crow-caw.
- His picks: W0, W4, W2 as day_bed_warm_1 to 3 on ambience.day (no season: spring and summer); A0, A1, A2 as day_bed_autumn_1 to 3 on ambience.day.autumn. Winter keeps ambience.wind (a row with a season beats one without). Files at -20 dB, row volume 0.2, like the night bed: 14 dB under the music. Commits 505b1765, 0639f43c, 8f56f0fc.
- A loop row with several clips plays them one after another, so each clip has 1 s soft ends.

## Card FTT-268 night-start-signal (26 Nov evening): pick page on the card, a question
- The rules already send WaveStarted on a normal night (Kind -1, one per rift, GameTests Day_then_dusk_then_night_then_the_next_day); SoundPlayer keys it "WaveStarted" when there is no boss. So the row is a plain "WaveStarted" with maxAtOnce 1, no code.
- Page docs/sound/night-start.html, builder docs/sound/build_night_start.py (write puts N0 as night_start_1 and 2; change it to his pick). Level -14 dB like the dusk horn. Packs: 52-cc0-drums-and-synths horde-war-drums-loop their-coming-generic-horn-sound 100-cc0-sfx.

## Gotchas from today
- The world facts golden is computed from the working tree: another session's uncommitted ArtTable.asset adds 8 drum and rat lines. After --write, take lines that are not yours back out before committing, or the gate refuses ("8 lines gone").
- Write clips under unity/ inside the lock: bash unity/tools/with-lock.sh --no-grant python3 docs/sound/<builder>.py <oga> write.
- The shared checkout's git lock is often held by another session's commit gate; wait for .git/index.lock to go, do not remove it.

## Card FTT-275 drop-old-step-models (26 Nov evening): landed, in review (look)
- Barracks: no upgrade step. Stone tier gone from its content row (c477c0e4); barracks_stone.glb in retired/barracks-stone-step (bf623385); build_barracks.py and barracks_headless.py build the one barracks only (4b0b75cc). Since FTT-309 (26 Nov night) the barracks has four steps again: see that section.
- Tesla: tesla_tower_iron.glb has been the coil's iron step since b60c4811, its icon since 99c5d803. Not retired. Proof picture docs/playtest/2026-11-26-tesla-sounds/tesla-steps-game-files.png, drawn by the new docs/art/wood-set/show_game_files.py (draws model files exactly as the game has them, with their names).
- Left for others: Icons/Buildings/barracks_stone.png (screens or an ICONS=1 side build) and the barracks_stone lines in ArtTable.asset (side build).
- Fight pulse row after his pick (lead): "fight.pulse", "near": "attacked", fadeSeconds about 1, fadeOutSeconds about 3.

## Cards FTT-268 night-start-signal and FTT-269 fight-pulse (26 Nov evening): his sound picks in
- Night start, his pick N3: night_start_1 and 2 (two 2 s bursts of William Hector's horde war drums, CC0, -14 dB) on a new plain "WaveStarted" row; a normal wave already asks that key (SoundPlayer.KeyFor), no code. maxAtOnce 1, so two rifts play it once. His words "drum only": PhaseChanged.Dusk and RiftWoke (the one-rift dusk horn) are silent rows now; dusk_horn.ogg and rift_woke.ogg stay in Art/Audio. BossComing and FullMoonRose keep their delays timed after the old horn (harmless).
- Fight pulse, his pick F3: fight_pulse_loop.ogg (the horde war drums loop as recorded, 14.8 s, -20 dB, seam checked clean) on loop row fight.pulse: near attacked (world's SoundPlayer.AnyHittingStructure), fadeSeconds 1, fadeOutSeconds 3, volume 0.7.
- Scripts: docs/sound/build_night_start.py and build_fight_pulse.py, with "write" they write the picks. Source packs in the old session's scratchpad (oga folder from fetch_oga.py).
- Commits 9b17eda4 (scripts, credits), 5d7893e0 (audio, licences), 205ac692 (rows plus world facts). Proof: scene attackedloop in the next side build (shift-audit, lead's grant) must list fight.pulse as audible. Both cards in review, check play.
- Gotchas: audio files under unity/ are world's area, docs/sound is design's: separate commits. A content or audio commit must carry the world facts golden written from the STAGED files (health.head_copy(FACT_INPUTS, "index") then world_facts.facts()), never from the shared tree. The facts check read the enemy list from the shared tree until shift-audit's 5c233285.

## Card FTT-274 runner-ladder (26 Nov evening, for map): the Raider without the helmet
- Characters/Raider.fbx (Art/Feel/Resources/Characters, commit 47f95501): the heavy runner's armour minus every helm piece, the bare skull showing. Same rig and 95 takes as the runner, bones checked identical. Built by docs/art/enemies/build_heavy_runner.py with HEAVY_KIND=raider (fc14600f); without it the script still builds Heavy_Runner.fbx as before.
- Scamp needs no model: its look row is "like": "runner", and a "like" kind is drawn at the ratio of the content sizes (LookTable.SizeShare: 0.65 / 0.8 = 0.8125), so no "scale" on its row (it would shrink it twice; map, 91ea55a3). A kind with its own model row (raider, heavy runner) is drawn at share 1.
- Pictures (not in git): docs/playtest/2026-11-26-runner-ladder (four sides, a crowd at the game camera, raider run, hit, death), on FTT-274.
- Not done: raider.png is still the heavy runner's icon copy; a side build with ICONS=1 redraws it once the look row points at Characters/Raider.

## FTT-298 Sawmill model (26 Nov, in review)

- New family file /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/wood-set/build_gather_machines.py: gather_case (2 by 1 m, long side along z, plinth with brass rimmed holes over three wheels, bed tread at BED_Y 0.5, posts, a roof over the middle only, a balance wheel) and build_sawmill. The fletcher (FTT-299) reuses gather_case.
- build_building_steps.py draws every saw_table step from build_sawmill (DRAWN saw_table = all four, own joints from sawmill_joints).
- gather_headless.py (was sawmill_headless.py; `-- saw_table` or `-- combiner`): exports the four files (SAW_OUT_DIR while the lock is held, then with-lock.sh --no-grant cp), refuses differing parts or joints, pictures in docs/playtest/2026-11-26-sawmill.
- Open for others: the bed is 0.26 m above the belt (a tilted last belt piece), the arm, wheels and balance moves (FTT-301), the 2 by 1 size (FTT-297, FTT-300).

## FTT-299 Fletcher model (26 Nov, in review)

- build_gather_machines.build_fletcher on gather_case(roof_on=False): lower line stick blade, narrow upper track with the head hammer and a chute to the join press, feather wheel, sign arrow with four tip parts. Props combiner_stick, combiner_head (neutral grey), combiner_stick_head in Art/Feel/wood-set, with metas made by copying a glb meta with a fresh guid.
- The old combiner_vise part is gone: OakMotion's "_vise" slide and MakerPass's combiner slide now find no vise (world, FTT-301).
- At the 40 m opening camera the machine is about 90 photo pixels long: the two lines only just read. Said so on the card.

## FTT-309 Barracks model (26 Nov night, in review)
- A guard hall, 3 by 3 m, front (the double door) at -z. Builder docs/art/wood-set/build_barracks.py, built through build_building_steps.py (STEP_BUILDS, DRAWN, WIDE and the new JOINTS table, which replaced the per kind ifs in building_step).
- Files: unity/Assets/Hollowtide/Art/Feel/wood-set/barracks.glb, barracks_plank.glb, barracks_stone.glb, barracks_iron.glb (the three new ones have new .meta files).
- Parts: barracks_frame; barracks_door_left and _door_right (hinged at the door's sides, open outwards about y, about 100 degrees); barracks_wheel_1 and _2 (brass, on the front wall, spin about local z); barracks_bell (swings about local x, on the east wall); barracks_banner (its joint at the pole's top); barracks_shield_01 to _10, barracks_bow_01 to _10, barracks_lantern_01 to _05, each shown or hidden alone, numbered left to right as seen from the front. An empty spot shows its iron peg on a dark board.
- gather_headless.py takes `-- barracks` (the rest pose is 7 shields, 4 bows, 2 lanterns; the work pose is doors open and everything shown). frame_of() in build_gather_machines.py learnt the z axis (wheels facing the camera).
- Pictures: docs/playtest/2026-11-26-barracks/. At the 40 m opening camera the seven shields can be counted (barracks_opening_camera_middle.png).

## FTT-314 Fishing machine model (26 Nov night, in review)
- Builder docs/art/wood-set/build_fishery.py, built through build_building_steps.py. Export and pictures: gather_headless.py with `-- fishery` (GATHER_CULL=1 hides back faces as the game does; use it for every new model).
- Files in unity/Assets/Hollowtide/Art/Feel/wood-set: fishery.glb, fishery_plank.glb, fishery_stone.glb, fishery_iron.glb, item_fish.glb, pond.glb (each with a new .meta).
- Parts: fishery_frame; fishery_rod (axle along x at (0, 1.35, 0.45), built up at 28 degrees, a dip turns it 50 degrees down so the hook reaches the water); fishery_line (the rod's child at its tip; turn it back by the rod's angle so it hangs straight); fishery_reel (spins about local x, seen through a brass rimmed hole in each side wall); fishery_balance (swings about local y). The pond is on the +z side, the fish leave down a chute at the -z edge at belt height.
- The pond: pond.glb, two parts (pond_frame: bank, stones, reeds; pond_water), 3 m across, centred on its origin, lying on the ground. Its size on the map is not decided yet (card fish-rows, not started): scale it to the pond's tiles.
- item_fish: one chunky teal fish with an orange tail, nose along +z, its origin under its belly.
- Live page: docs/design/gather-machines/live.html now shows all four buildings working; run pack_live_models.py after a model changes.

## FTT-345 Pond centre (27 Nov): water all across
- pond.glb lost its teal disc in the middle: under the game's warm light it read as a green island under the fishing hero. The pale rings stay. Four-side picture: docs/playtest/2026-11-27-pond-centre/pond_four_sides.png (made with a scratch script that imports pond.glb and shoots it like gather_headless does).
- In his herofishing picture there was blue water outside the sandy bank; pond.glb has none there (the bank is its outer edge), so the world may draw its own water under it. Told the lead.

## FTT-337 Lumber camp machine (27 Nov, in review)
- Builder docs/art/wood-set/build_lumber_machine.py (his pick on FTT-282: it fishes trees), built through build_building_steps.py for all four steps. Export and pictures: gather_headless.py with `-- lumber_camp` (trees placed round it at the game's size, coloured green as the game tints them). Pictures: docs/playtest/2026-11-27-lumber-camp/.
- Files in unity/Assets/Hollowtide/Art/Feel/wood-set: lumber_camp.glb, _plank, _stone, _iron (same names as before, the old .meta files kept).
- Parts: lumber_camp_frame; lumber_camp_turn (turntable, mast and curved rod at (-0.45, 0.48, 0), turns about local y; at rest the rod points to +x with its tip over the block); its children lumber_camp_reel (rope drum, spins about local z), lumber_camp_rope (from the tip, 0.3 long straight down: scale local y to pay out, turn it to cast), lumber_camp_hook (grapple at the rope's end); lumber_camp_axe (on an upright post right of the block, at rest bitten into the trunk's foot, swings flat about local y, back 75 degrees); lumber_camp_wheel (spins about local x, OakMotion spins any _wheel already); lumber_camp_balance (about local y).
- Careful: OakMotion's "_axe" job rocks a part about local x. Until world wires this camp with a look row, the new axe will rock the wrong way in the game; world should give it a flat swing about y (or name the job in the row).
- The block is on the right tile's middle (game x 0.5), so the chute ends square on a belt there at the -z edge. A caught tree is the game's own tree shrunk to 1.4 m, standing on the block (foot at y 0.64) with its top in the grapple; each chop takes a log off its foot.
- Old builder build_feel_makers.py retired (it would overwrite lumber_camp.glb and saw_table.glb with the old models).
- Live page: the camp at the far left turns, casts, reels a tree in through the air, chops four logs onto the belt; stump left where the tree stood, it grows back. live-models.js now packs 33 models (the trees too).

## FTT-338 Mine machine (27 Nov, in review)
- Builder docs/art/wood-set/build_mine_machine.py (his pick on FTT-282: the nodding pick), four steps through build_building_steps.py (old mine_step gone). Export and pictures: gather_headless.py with `-- mine`. Pictures: docs/playtest/2026-11-27-mine/.
- Files, same names as before: wood and stone in unity/Assets/Hollowtide/Art/Models/oak (mine.glb, mine_stone.glb), plank and iron in Art/Feel/wood-set, the way the fletcher's are. Models/oak/build_oak.py no longer writes mine, mine_stone, combiner or combiner_stone (3bdc3f80), so a rerun is safe.
- Parts: mine_frame; mine_rock (the mound, its own part so the game can tint it per ore); mine_hammer (the seesaw beam with counterweight and pick, axle along z at (-0.12, 1.42, 0.12); at rest the pick bites the rock; +35 about local z lifts it, which is exactly OakMotion's "_hammer" job, up slow then down fast, so the game moves it with no new code); mine_wheel and mine_balance (the lumber camp's, same builders).
- The old windlass, rope and bucket parts are gone, so OakMotion's bucket code has nothing to drive on the mine now.
- Live page: the mine at the far right, one rock every 4 s into the hopper and onto the belt. The panel scrolls now (six buildings of text).

## Card FTT-383 elevator-model (27 Nov): the belt elevator
- Script: docs/art/belts/build_elevator.py (headless Blender; borrows belt_steps.py's step colours, bands, camera and items). Its header holds the whole contract for world: part names, joints, the stacking rule and the plate path.
- Game files in unity/Assets/Hollowtide/Art/Feel/belts, named as the belt steps (Looks.json beltSteps): elevator_foot, elevator_middle, elevator_head, elevator_plate, each as wood (no suffix) and _plank, _stone, _iron. Parts: <file>_frame, <file>_tread (the belt's oak_tread band, scrolls like a belt), <file>_wheel (foot and head only, turns about x); the plate is one mesh <file>.
- One frame for every part: origin the middle of the foot tile at the foot's ground, +z toward the cliff (the way up), cliff face at z 0.5, the top tile's middle at (0, H, 1). Stack for a cliff H tiles tall: foot at (0,0,0), middle k at (0, 0.5+k, 0) for k = 0..H-2 (none for H = 1), head at (0, H, 0). One middle = 1 m of rise.
- Wheels: foot wheel pivot (0, 0.24, 0.12); head wheel pivot (0, 0.07, 0.12) in the head's frame (H + 0.07 overall). Chain radius R 0.17.
- Plate path (plate origin = its top face; a thing sits on it as on a deck, level all the way): take (0, 0.24, -0.05), straight up to (0, H+0.07, -0.05), half circle over the head axle to give (0, H+0.24, 0.12) at the top, the thing slides +z onto the head deck (starts z 0.43, ends 1.5), plate goes down at z 0.29 to (0, 0.24, 0.29), half circle under the foot axle back to take. Loop length 2(H-0.17) + 2 pi 0.17. Incoming deck ends at z -0.2. Going down: the same loop backwards.
- Tower is upright, not leaning: a lean would change with H and break the stacking. The tower stands against the cliff with iron pins into the face and beams lying on the cliff top.
- Pictures (not in git): docs/playtest/2026-11-27-elevator, a 3 tile elevator from four sides, two close-ups, the four steps. On the card.
- Unity makes the .meta files on its next import; commit them then.

## Card FTT-395 scaffold-models (27 Nov): lumber camp and mine as a scaffold over their node
- Script: docs/art/gatherers/build_gatherers.py (headless Blender). Its header is the contract for world (FTT-367): files, part names, hinges, turns.
- Files: Art/Feel/gatherers lumber_camp, mine (+ _plank, _stone, _iron). Art/Feel/trees tree_leafy, _b, _c, tree_conifer each + _mid, _small (same part names with the size in the file name; draw at the FULL tree's scale). Art/Feel/rocks rock_node, _mid, _small (pale, tinted by the node colour, game size, scale 1).
- Second pass (lead: "too small", his "an axe big"): the scaffold is 3.2 m tall and both tools hang from its top. lumber_camp_axe pivot (-0.849, 3.1, -0.849), resting yaw 45 so its +x points at the trunk; exported DOWN, edge in the trunk at 0.7 m for every tree size; -110 about its own z = swung out over the corner. Crane _turn (0.9, 3.75, 0.9) about y; children _reel, _rope (0.45 long, stretch y), _hook. mine_hammer pivot (-0.85, 3.08, 0), exported with its point on the SMALL rock; meets the middle rock at +7, the full at +11; +75 = raised over the top. One helper (swing_parts) places both heads.
- Wood and ore leave by a chute at (0, 0.24, -1).
- Old camp and mine models, their import files and build_lumber_machine.py / build_mine_machine.py retired to retired/scaffold-gatherers; build_building_steps.py and gather_headless.py no longer build them.
- New rule one_model in make things: a building's model files (own and steps) must be in Art/Feel once.
- Handed on: the live page repack (pack_live_models.py still reads the retired files) is the pages worker's; the old part words in Looks.json are world's (told). Unity makes the .meta files of the new files on its next import.
- Pictures (not in git): docs/playtest/2026-11-27-scaffolds, game_30_* and game_40_* from the game camera's own distances; on the card.
- The 8 .meta files Unity made for the scaffold files were committed later (5dfb22f4); the elevator's 16 too (aa528d73). Commit the .meta files as soon as Unity has made them: the gate needs them.

## Card FTT-401 gatherer-rich-look (27 to 28 Nov): the camp and mine rebuilt beside their resource, ballista level (closed 28 Nov, he approved 71b9c6eb)
- He rejected the scaffolds ("everything is wrong"); his references: docs/art/reference/his-lumber-reference, his-stone-reference, his-mine-junction-reference (27 Nov). His bar: the ballista ("a lot of details, animations").
- Script: docs/art/gatherers/build_rich.py (headless; borrows the stage and swing_parts from build_gatherers.py). Its header is the contract for world: parts, pivots, what each motion does. Pictures in docs/art/gatherers/pics-rich2 (in git): rest and work four sides, game camera at 30 m, steps.png, ores.png, beside_reference_*.png.
- The building stands BESIDE its resource (a tile touching one of its four sides); the work happens at the building.
- His notes 27 Nov: the axe and the pick hang low on a stand, the haft level at the blow with the head square to it, striking a log / a chunk lying on the ground in front. The mine shows what it mines: chunk, ore, bin load and crate heaps come once per item a rock gives (stone, iron_ore, coal, copper, silver), named mine_<part>_<item>; world shows the nearest node's.
- Steps: the building takes the step's material (FRAME maps plus the slats); goods (logs, chocks, stones, bucket) and tools stay as they are.
- His change 28 Nov (his file hollowtide-play/new-buildings.blend): the tool swings FORWARD, toward the camera, about its own x, and strikes in front of the building; the camp's chop is a cut tree stump (bark, roots, rings); the mine's rock bigger; the crane and winch removed for good (he called the hook "that fishing thing"). The stump stays inside the 2 by 2 footprint (his edit had moved the log onto the belt's tile). Pictures now in docs/art/gatherers/pics-rich3 (four sides with nothing in the way, the game camera with the tree or rock). Commit 88f5491a.
- In the game: 71b9c6eb, the eight files in Art/Feel/gatherers (copied under the build lock), with 13 left over .meta files of gatherers, rocks and trees. RICH_EXPORT=<folder> writes all eight. World must read the swing about x (tapAxis "x") and drop the crane words from the Looks.json rows.
- Dropped: CC0 free parts (KayKit, Quaternius) assembled in Blender looked worse than the oak kit; the parts are downloaded in vendor/polypizza-gatherers with SOURCES.txt.

## Card FTT-458 parts-check (28 Nov): the commit gate keeps the rules part map true (in review)
- health.py --quick has a step rules_parts(): a staged new .cs under sim/ or sim-tests/ (or test data under sim-tests/fixtures) that the staged docs/design/rules-parts.json does not list is refused with a PARTS line naming the file and its likely part (the part holding most files with the same first word after the class). Build files (.csproj, .props) are left out. Commit bf7d6579.
- Tests: docs/tools/architecture/rules_parts_test.py (6, red when the check is broken, green back). Gate proof: docs/tools/architecture/parts_gate_proof.sh (private index: unlisted exit 1, listed exit 0). Proofs that add a made-up rules file list it with parts_list_in_map.sh.
- Found and told shift-audit: the small files proof's red step passes because the B18a ceiling is 101 while the last commit measures 98; the gate tests (rename, big files, parts) run in no suite, only by hand.

## Card FTT-426 old-build-new-content (28 Nov): a build keeps its baked content when the rules refuse his folder's (in review)
- unity/Assets/Hollowtide/Bridge/ContentSource.Trial.cs (no Unity): Pick(baked, withRepo) loads the set through the rules once (GameContent.Build desktop ring 3, Catalog.From, every maps/ key through MapData.FromJson); on any error the whole baked set and the reason. ContentSource.MapsFromRepo calls it after reading his files; a refusal puts "your content folder, this build's rules refuse it: ..." in BadFiles (the corner) and one warning in the log. The verdict is cached by a hash of the texts, since the content is read many times a start. Commit 6f83d00e.
- Test: unity/Assets/Hollowtide/UI/Check~/ContentTrialTests.cs in make ui-check (4 tests; 2 red with the trial off, green back). It reads content/, not sim-tests/fixtures: the commit gate's ui copy has no sim-tests/.
- Not proven in a built game: no Unity run was asked for.

## Card FTT-413 split-world-files (28 Nov): MakerPass.cs split by what the code does (in review, proof build to come)
- MakerPass.cs (252 lines: Piece, Maker, start, Show, Clear, Axis, Step) plus MakerPass.Tools.cs, StepWatch.cs, Pieces.cs (306), Logs.cs (the saw), Shots.cs (proof pictures). Whole members moved; a sorted line compare shows only the new file headers. World facts unchanged, compile-light green.
- Looks.json stays whole until after the jam (the lead, 28 Nov, after the scheme's "last or not at all": 33 KB, one writer, eight Python tools read it by path).
- Left: a proof build showing the same pictures (shift-audit builds).

## Card trial-design-file (28 Nov, urgent): the content trial starts only what a new game starts (in review)
- His game refused all his content: the FTT-426 trial read maps/abbey-waves-design (the waves page's sheet, baked in the build) as a map. Now ContentSource.Refused is one call to the rules' new game loader, Catalog.LoadsLikeANewGame(content, mustStart) (53b177c6, the live rows file's own loader, never throws). It starts only maps Catalog.Offered(row) says the menu offers (the rules read it, "menu" not false); mustStart is the build's own menu maps, so a map his folder broke is refused, never dropped. Bridge dc8e221a, screen checks 8a47aeb6.
- Tests: LiveRowsTests (a menu map naming a missing building is refused; red with the entry off, green back); ContentTrialTests (design file taken, missing building refused, unreadable menu map refused; red on the old trial, green now); 818 screen and 1720 rules tests green.
- world will switch its menu test (UiGameBridge.Runs.cs:631) to Catalog.Offered. Reaches him with the final build.

## Card FTT-475 tutorial-icons-progress (28 to 29 Nov): icon beside a game word, goal bar under the step text (landed, stopped on his call: tutorial killed)

- In: rules 5da65d86 (TutMissionItem, the step's goal item), bridge 1ff36434, screens 936c8f00 (InlineWords NameBeside, StepCard bar row: icon, bar, "0 / 5 wood"; title is the mission alone), proof scene stepcard 7f9e8376, parts map c0226f33. ui-check StepGoalTests: 3 of 4 red with the change off, 4 green back.
- Not in: the {wood} {stone} {hearthfire} marks in content/tutorial.json (shared with screens' FTT-473 titles) were still waiting on the content gate when he killed the tutorial. If it lands, it is one commit naming FTT-475 and FTT-473.
- Lesson: commit the screen side before the bridge line that reads it. The content gate's live test key covers sim/ too, so fast rules commits keep restarting it.

## Card FTT-467 sawmillcut-flaky (29 Nov): the sawmill proof scene decides the same every run (landed, in review)

- Fix 6845d5cc, Parade.SawmillCut.cs only (the game unchanged). The two reds were the scene's: "the wheels turned" read the wheel's angle, which wraps at 360 (a red read 6.8), now the turn is added up frame by frame; "a stalled sawmill stands still" waited for 60 wood to run out (a red: still turning at 10 planks), now the wood storehouse is taken down at 10 planks and the scene waits until no plank came for 4 s. New check: "the input stopped and the sawmill ran dry".
- Proof: shift-audit's 5 runs on a build holding 6845d5cc, queued before the 29 Nov restart; not seen yet.

## FTT-409 junction-look redo (29 Nov, on the lead's ask after his play)

- Script df1f4486, models fec835b4: small thin muted arrows round the lid's middle (rust in, teal out, no new palette colour: the palette picture is shared), small ochre plates on the overflow and the filter, dark passage (dark floor boards under the box, a soot ceiling and skirt clear of an item's top). Part names and joints unchanged. Pictures: docs/playtest/2026-11-29-junction-thin. Card in review.
- FTT-475's word marks landed late in a98d2613 (with screens' FTT-473 titles).
- After the restart: with-lock.sh hung on a mutex whose pid the Mac had given to another program; the lead cleared it, shift-audit fixes the script.
