# STATE-art (feed-the-towers-art), 25 Nov 2026

Job: cards building-models (lumber camp, sawmill: Verified by him, per the lead) and building-models-2 (the rest), BRIEF-upgrades.md section 6. Models drawn and pictured, not seen in the game (no build by this session). Towers before it (card tower-models): done, he said "All good".

## Done
- Plank and iron models for lumber_camp, saw_table (sawmill), mine, mason, forge, combiner, storehouse_rack, outpost; plank for tesla_tower and catapult (the catapult had stone and iron, the tesla stone).
- Files: unity/Assets/Hollowtide/Art/Feel/wood-set/<kind>_plank.glb and <kind>_iron.glb. The export checks part names and joints against the wood model in Blender and refuses a difference, so the motion code should need nothing.
- Made by docs/art/wood-set/build_building_steps.py (a kit: floor, post, wall, roof per step), run by building_steps_headless.py (STEPS_EXPORT="plank iron" writes the glbs). The picture stage is now shared with the towers: docs/art/wood-set/steps_stage.py.
- The fuller stone replaced lumber_camp_stone.glb and saw_table_stone.glb (his Verified), in one commit of its own; undo it by reverting that commit. build_feel_makers.py now exports the wood models only.
- Pictures (not in git): docs/playtest/2026-11-25-building-steps, all on the cards.

## Waiting for his answer
- Stone of mine, mason, forge, combiner, storehouse and outpost: today's changes the floor only, nearly a tint. A fuller stone is drawn (low walls, stone corners, slate roof on camp and mine, hut on the outpost) and shown beside today's. NOT exported: their stone files are untouched. On his yes: STEPS_EXPORT=stone and the same script, with the kinds; it writes into Art/Feel/wood-set, so content's <kind>_stone.glb of the same name in Art/Models/oak must be retired for mine, mason, forge, combiner, storehouse_rack, outpost.
- Iron is drawn on the fuller stone, so if he keeps today's stone, iron is further from it.

## Not done
- Barracks: skipped (lead). Its model is a bought kit castle (building_barracks_blue), there is no barracks_stone file and no model of ours; its steps need a new model.
- Tesla iron: not asked, none exists.

## For others
- No building row has a plank or iron step yet. When one does: plank step "model": "<file>_plank"; iron step by material. The sawmill's file is saw_table, the storehouse's storehouse_rack.
- Triangles: 1400 to 5600 each, storehouse 9000 (plank) and 14500 (iron; its goods are most of it).
- shift-audit: next side build imports the models; their icons come when the rows have the steps.
- The heavy monsters check before this: docs/briefs/RESULT-heavy-monsters.md
