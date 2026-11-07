# Golden oak models

Our own models, made by script from sheet /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/belt-themes/T2.png and the 7 Nov decisions in /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/DESIGN.md. Nothing here comes from a pack, so no licence applies. Never edit a glb by hand: change build_oak.py and rebuild.

## Rebuild

    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/Art/Models/oak/build_oak.py
    python3 /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/Art/Models/oak/check_oak.py

The first writes every glb, the two small pictures and three renders in this folder (no Unity, about 5 seconds). The second reads the glb files back and refuses a piece that leaves its tile, sinks under the ground, or is too long for the gap between two items. Sizes are the constants at the top of build_oak.py: change WIDTH or ITEM_LONG there and rebuild.

## Sizes and axes

- One tile is 2 by 2 Unity units. Glb files are Y up, scale 1, origin at the tile centre on the ground. Nothing has a position or rotation of its own, so a model drops into BeltRenderer's matrices as they are.
- Written for the frame BeltRenderer uses: items leave a tile by local +z, and x is right of travel. Checked against the importer's source (com.unity.cloud.gltfast): it negates glTF x and flips v, so the files hold x and v the other way round and Unity sees them as described here.
- Frame 0.9 units wide (BeltRenderer.Width), items ride at y 0.24 (BeltRenderer.Top). The turn follows BeltRenderer.Line and the bridge follows BeltRenderer.Rise, so items stay on the band with no change to how they move.

## How the band scrolls

The tread is a separate mesh, a flat strip whose uv v runs along the way of travel: v 0 where items enter a tile, v 1 where they leave. It is not a row of 8 shifting slats. One tile is one repeat of oak_slats.png, which draws 4 slats, so tiles join with no seam and the slats fan round a turn. It works with today's scrolling as it stands: set the tread's material to oak_slats.png with Repeat wrap and point filter, and keep StripesPerUnit at 0.5 and the same SetTextureOffset. In a fork or merge, an arm's tread keeps the v it would have at that spot on a straight tile (0 to 0.25 coming in, 0.75 to 1 going out), so it meets its neighbour in step.

Everything else uses one material, oak_palette.png, a grid of flat colours with every point's uv in the middle of a cell. Point filter, no mip maps. The two pictures are also inside each glb.

## Pieces

Each mesh is named after its file. Frame and tread meshes are apart, so world can draw them as today's frames and running batches.

- belt_straight: _frame, _tread. Joins end to end.
- belt_turn_from_right, belt_turn_from_left: _frame, _tread. Two files because the band runs the other way. The names match BeltRenderer's FromRight and FromLeft: items come in from that side and leave by +z.
- belt_bridge: _frame, _tread. Level with belts at the tile's edges, deck underside at 0.67 over the belt below, four short posts at z 0.62 and -0.62 clear of a belt 0.9 wide.
- belt_fork: _hub, plus _arm_back (in), _arm_left and _arm_right (out), each with its _tread. The hub is the 1 by 1 square of BeltRenderer.ForkSize. World can leave out an arm, as Arms() does today.
- belt_merge: same idea at rotation 0, out by south, _arm_back; in by _arm_ahead, _arm_left, _arm_right, as buildings.json has it (three in).
- belt_end: one small roller at the +z edge of a tile. Same rotation as the tile for the end of a run, turned 180 degrees for the start.
- saw_table: _frame, _blade. The table top is at belt height, so bundles ride straight on. The blade object sits on its axle at y 0.42: spin it about local x.
- storehouse_rack: _frame, _goods. Goods apart, so a rack can stand empty.
- arrow_tower: _frame, _bow. The bow object sits in the middle of the floor at y 1.55 and shoots along +z: turn it about local y to aim. The crate on the floor holds wood arrows.
- lumber_camp: _frame, _axe (head in the block, rock about local x). mine: _frame, _windlass (spin about local x). mason: _frame, _wheel (grindstone and crank, spin about local x). forge: _frame, _fire (scale it), _hammer (hangs from the beam, swing about local x). kiln: _frame, _fire. combiner: _frame, _vise (the moving jaw, slide along local x).
- barracks: _frame, _dummy (turn about local y). unloader: _frame, _crate (rock about local x to tip it down the chute, which ends on a belt at -z). hearthfire: 4 by 4 units, origin where its four tiles meet, _frame, _crystal (spin about local y), gaps in the fence for belts. catapult: _frame, _arm (swing about local x, spoon starts south). flame_tower: _frame, _fire, _bellows (scale local y). frost_tower: _frame, _crystal at the top of the cage (spin about local y).
- palisade: one tile of wall, long along z, 2 long, 0.5 thick: set WallRenderer's PieceLength to 2. gate: same line, _frame, gate_bar (hinged at the tall post, lies along +z, swing up about local x).
- item_<id>: one file for each key in content/items.json, and check_oak.py fails if one is missing. One mesh, standing on y 0, long side along z, about 0.6 units long at scale 1, at most 0.42 high so it passes under a bridge. Arrows point to +z, and their head and feathers carry the material's colour. Draw at scale 1, without BeltRenderer.ItemScale.

Triangles: straight 288, turn 540, bridge 836, fork 472, merge 520, end 196, machines 372 to 1860, rack 4684 (goods included), items 36 to 524.
