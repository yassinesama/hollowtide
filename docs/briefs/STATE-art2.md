# STATE-art2 (feed-the-towers-art2), 27 Nov 2026

## Card FTT-396 refiner-lane-models (27 Nov, in review, look)
- The sawmill, mason, forge and arrow maker remade as 2 tiles wide and 1 deep, one belt lane per tile. Each lane IS a straight belt through the building: band at 0.24, 0.8 wide, the belt's own side beams (0.4 to 0.49 off the lane's middle, top 0.285), so a straight belt behind and in front meets it with no step and no gap. The lane's band is its own part and scrolls.
- Builder: docs/art/refiners/build_refiners.py. Its header is the contract for world (FTT-372): coordinates, lanes, item path, part names, joints, which way each tool moves. Export and pictures: docs/art/refiners/refiners_headless.py (`-- sawmill mason forge combiner`, REFINERS_OUT to write elsewhere, REFINERS_PICS_ONLY=1 for pictures only).
- Files: unity/Assets/Hollowtide/Art/Feel/refiners/<kind>_lanes.glb, _plank, _stone, _iron, for sawmill, mason, forge, combiner (16 files). New names on purpose: combiner.glb, mason.glb and forge.glb already exist in Models/oak, and the art table finds models by name. Unity makes the folder and file .meta files on its next import; commit them then. Nothing draws them yet: world's look rows still point at the old models (FTT-372).
- No turn: the in side is the back (+z, north), the out side the front (-z, south), as content's "in"/"out". Lane 1 at x -0.5, lane 2 at x +0.5. Lane 2's tools are there in every step; world keeps every _2 part still below the iron step.
- Item path per lane, level at y 0.24: in at z +0.5, worked at the kind's WORK points (sawmill blade z 0; mason stamp z 0; forge fire z 0.22 then hammer z -0.2; arrow maker press z 0.12 then feather wheel z -0.3), out at z -0.5.
- Moving parts (N = 1 or 2): every kind has _tread_N and _wheel_N (spins about local x). Sawmill _arm_N slides down local y by 0.47, _blade_N its child spins about x. Mason _stamp_N slides down 0.36. Forge _fire_N glows (still), _hammer_N swings about local x by 38 degrees to hit, _smoke an empty at the chimney top. Arrow maker _press_N slides down 0.3, _feather_N spins about x, _tip_<stone|iron|fire|stun>_N show the one the lane makes.
- Pictures (not in git): docs/playtest/2026-11-27-refiner-lanes. Per kind: _steps (four steps), _wood_sides and _iron_sides (south, east, north, west; south and north square to the belts), _path (the item in, worked, out).

## Gotchas
- build_levels.py (loaded by every wood-set headless script) sets a global PICS; a script that names its own pictures folder PICS gets it overwritten. Mine is REFINER_PICS.
- In the pictures, a turn about game x is a turn about Blender -x: the forge hammer comes down with +HAMMER_DOWN in Blender.
- The four steps differ only by the case (posts, rails, walls, sleepers) and the forge's bricks; the lanes stay wood belt bands in every step, as the belts' own steps are a separate choice of the player.
