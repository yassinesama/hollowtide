# STATE-art (feed-the-towers-art), 25 Nov 2026

Job: card tower-models, BRIEF-upgrades.md section 3. Towers done, not seen in the game yet (no build by this session).

## Done
- Plank step for arrow tower (redone), volley tower and ballista: docs/art/wood-set/build_plank.py, pictures and export by docs/art/wood-set/plank_headless.py (PLANK_EXPORT=1 writes the glbs). One family: pale sawn boards between log legs, board door, board parapet, pale parts on the machine.
- Files: unity/Assets/Hollowtide/Art/Feel/wood-set/{arrow_tower,volley_tower,ballista_mast}_plank.glb. Same part names, parents and joints as the wood towers (compared in the glb files), so the motion code needs nothing. Triangles 3696, 6100, 3918.
- Stone and iron models already existed for all three (arrow_tower_iron.glb too): not changed. No look row needed: the world finds <kind>_stone and <kind>_iron by the step's material, and the plank step by its "model".
- The heavy monsters check before this: docs/briefs/RESULT-heavy-monsters.md

## For others
- map: the plank step of each tower needs "model": "arrow_tower_plank" / "volley_tower_plank" / "ballista_mast_plank" and no material; stone and iron steps keep "material" and no "model".
- shift-audit: next side build makes the icons (IconRender: volley_tower_plank, ballista_mast_plank, arrow_tower_stone, arrow_tower_iron, arrow_tower_plank again). Pictures to take: each tower climbing its three steps, firing.

## Next (not started)
- The other buildings' upgrade steps: cheapest readable look, only after he has seen the towers.
- If he wants iron further from stone: iron today is the stone body with dark caps, bands and machine.
