# STATE-art (feed-the-towers-art), 25 Nov 2026

Job: card belt-looks, BRIEF-next-build.md section D (plank, stone, iron look for the belt and its pieces). Card is in review (look).

## Done
- First round, the cheapest look: today's belt models with other colours, no shape change. Plank: pale yellow sawn boards (four a tile), orange beams. Stone: mid grey flagstones (two staggered rows a tile, darker than snow and than a stone block), dark grey beams. Iron: dark plates with a bright rib and four rivets each, iron beams, light straps.
- Script: docs/art/belts/belt_steps.py (headless Blender). It loads build_belts.py, recolours the frame per step (the FRAME table) and draws a band picture per step (plank_band, stone_band, iron_band). Pictures only, no game files.
- Pictures (not in git): docs/playtest/2026-11-25-belt-looks: summer and winter at the game's opening distance, one closer. All on the card.

## Not done
- Gate, filter, overflow and bridge not pictured (the brief's picture list is straight, corner, junction). The same FRAME map applies to them; gate and filter are build_belt_blocks.py, overflow and bridge build_belts.py.
- Winter in the pictures is only white ground; the game also puts snow patches on the frame (BeltRenderer _SnowPatch) and none on the band (Oak.cs _NoSnow).
- The junction's middle platform takes the frame colours, not the band picture.

## For others (when he says yes)
- Cheapest way into the game: one band picture per step (belt_band_plank.png etc.) plus the frame recolour, either as separate glbs per step or as a palette swap in BeltRenderer. That choice is world's and shift-audit's; nothing is exported yet.
