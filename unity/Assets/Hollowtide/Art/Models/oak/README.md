# Golden oak models

Our own models, made by script from sheet /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/belt-themes/T2.png and the 7 Nov decisions in /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/DESIGN.md. Nothing here comes from a pack, so no licence applies. Never edit a glb by hand: change build_oak.py and rebuild.

## Rebuild

    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/Art/Models/oak/build_oak.py
    python3 /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/Art/Models/oak/check_oak.py

The first writes every glb and the two small pictures in this folder, and the renders in docs/art/oak (no Unity, about 5 seconds). The second reads the glb files back and refuses a piece that leaves its tile (or its 2 by 2, 3 by 3 or 4 by 4 square), sinks under the ground, or is too long for the gap between two items. Sizes are the constants at the top of build_oak.py: change WIDTH or ITEM_LONG there and rebuild.

## Sizes and axes

- One tile is 1 by 1 Unity unit since the grid was halved (8 Nov, DESIGN.md "The grid is halved"). Glb files are Y up, scale 1, origin at the middle of what the model stands on, on the ground. Nothing has a position or rotation of its own, so a model drops into BeltRenderer's matrices as they are.
- Written for the frame BeltRenderer uses: items leave a tile by local +z, and x is right of travel. Checked against the importer's source (com.unity.cloud.gltfast): it negates glTF x and flips v, so the files hold x and v the other way round and Unity sees them as described here.
- Frame 0.9 units wide (BeltRenderer.Width), items ride at y 0.24 (BeltRenderer.Top). The turn follows BeltRenderer.Line and the bridge follows BeltRenderer.Rise, so items stay on the band with no change to how they move.

## How the band scrolls

The tread is a separate mesh, a flat strip whose uv v runs along the way of travel: v 0 where items enter a tile, v 1 where they leave. It is not a row of 8 shifting slats. One tile is one repeat of oak_slats.png, which draws 2 slats (4 before the grid was halved, so a slat keeps its size on the 1 m tile), so tiles join with no seam and the slats fan round a turn. Set the tread's material to oak_slats.png with Repeat wrap and point filter; one repeat a tile is StripesPerUnit 1 now that a tile is one unit. In the junction, an arm's tread keeps the v it would have at that spot on a straight tile (0 to 0.25 coming in, 0.75 to 1 going out), so it meets its neighbour in step.

Everything else uses one material, oak_palette.png, a grid of flat colours with every point's uv in the middle of a cell. Point filter, no mip maps. The two pictures are also inside each glb.

## Swap brief for world

Pictures of everything are in /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/oak/ and not here, because the art table lists every texture under Art/Models and they would ship in the build. Everything below is in Unity's axes, as the importer delivers it. Nothing has been loaded in Unity yet, so the first load is also the first real check of the axes, the uv and the materials.

File for each content key, where the two differ:

- sawmill: saw_table
- storehouse: storehouse_rack
- belt: belt_straight, belt_turn_from_right, belt_turn_from_left, belt_end
- belt_junction: belt_junction (it replaced the fork and the merge, 7 Nov evening)
- walls.palisade: palisade
- walls.gate: gate
- barracks: none, it stays the KayKit model (Yassine, 7 Nov).
- Every other key has a file of the same name. Items are item_<id>.

- walls.plank: wall_plank. walls.stone: wall_stone. walls.gate_plank: gate_plank. walls.gate_stone: gate_stone.

barracks stays KayKit (Yassine, 7 Nov).

Stone upgrades (8 Nov, DESIGN.md "The stone picks"), one file beside its oak model, named <oak file>_stone: arrow_tower_stone, tesla_tower_stone, holy_tower_stone (option D, a cut stone body under an oak top); catapult_stone (option B, square stone piers under the oak platform); mason_stone, forge_stone, kiln_stone, combiner_stone, storehouse_rack_stone, mine_stone (row A, a cut stone floor, oak rails and machine kept). Every part keeps the oak model's node name, pivot and motion, so the oak file's root name is not a prefix of its parts here (mine_stone holds the mine's parts). The stone lumber camp and sawmill are no longer here: since 25 Nov they are the fuller stone of Art/Feel/wood-set (docs/art/wood-set/build_building_steps.py). The one pivot that differs is gate_stone's bar, below. flame_tower_stone and frost_tower_stone are the spires in cut stone. pot_maker has its _stone file too. outpost has its _stone file too (a cut stone floor). barracks has a stone cost but no oak model, so it stays tinted.

Moving parts obey their physics (DESIGN.md "Moving parts obey their physics", 8 Nov). Every moving part is its own node whose origin is its real joint: the axle it spins on, the hinge it swings on, the knot a cord is tied at. Each moves one way only, written below, and nothing slides away from what holds it. Pivots are in the model's own axes; a child node's pivot is written from the model's origin too, and the glb holds it as seen from its parent. Rest is the pose in the file. The pictures docs/art/oak/motion_<name>.png show each mechanism at rest, drawn (or loaded) and shot, side by side, made by build_oak.py from the poses in its STRIPS table.

- arrow_tower_bow: joint the swivel in the floor's middle, pivot 0, 1.55, 0. Turns about local y to aim; shoots along +z.
- arrow_tower_limb_l and _r: joint the pin at the grip, pivot 0, 1.925, 0.42, children of the bow. Each turns a little about local y as the bow is drawn, its tip coming in toward the middle so the cord, which does not stretch, reaches the drawn nock: right limb positive, left limb negative, 4.75 degrees at the full draw of 0.22. Rest 0.
- arrow_tower_cord_l and _r: joint the knot at its limb's tip, pivot -0.547 or 0.547, 1.925, 0.091, children of the limbs. Each half is a straight bar from its tip to the middle of the bow. Turn each about local y so it points from its tip at the nock (with the limbs bent as above the cord keeps its length, 0.547 a half): a straight line at rest, a V when drawn, straight again once shot. The cord never leaves the tips.
- arrow_tower_nock: an empty node, the middle of the cord where the bolt sits, pivot 0, 1.925, 0.091, a child of the bow. Draw: move it back along local -z, up to 0.22. Shoot: snap it back to 0.
- arrow_tower_bolt: a child of the nock at its origin, lying along +z with its tail in the nock. Rides the draw; hide it on the shot.
- catapult_arm: joint the axle across the frame, pivot 0, 1.72, 0.05 (the machine stands on its platform at 1.2 since 8 Nov). Swings about local x only: rest level and cocked, spoon south; the throw swings it up to about 78 degrees where it stops on the top beam; the winch brings it back down to 0.
- catapult_stone (a node in catapult.glb and catapult_stone.glb, not the file): a child of the arm at its origin, in the spoon. Rides the throw; hide it (world releases it) at the top of the swing.
- catapult_winch: joint the drum's axle on the back beam, pivot 0, 1.58, 0.58. Spins about local x only, while the arm comes back down. Nothing else moves with it.
- flame_tower_bellows_top: the top board, joint the hinge pin at the nozzle end, pivot -0.32, 1.405, -0.3. Swings about local z only: rest open, back end up 19.5 degrees; blow: swing it down 19.5 degrees onto the bottom board, then back up. The bottom board, nozzle and pin are part of the frame. The hinge is at the nozzle end, where real bellows hinge, so the back end with the handle is the end that opens.
- flame_tower_fire: pivot -0.3 (x mirrored as the file holds it), on the brazier. Scale it to breathe; it is flame, so scale is its motion.
- flame_tower_ball: pivot 0, 2.25, 0, over the brazier. Rest scale 0; load: grow it to 1 there; shoot: throw it at the target, then scale 0. It is a fireball, not a part of the tower.
- frost_tower_crystal: joint its own centre, pivot 0, 2.35, 0. Spins about local y.
- frost_tower_shard: pivot 0, 3.1, 0, at the crystal's tip. Rest in place; shoot: fly it to the target, hide it until the next load.
- tesla_tower_coil: joint the mast top, pivot 0, 2.3, 0. Spins about local y (or pulses its scale) as it charges.
- tesla_tower_spark_1 to _3: pivot 0, 2.3, 0, the coil's middle. Light, not parts: rest hidden, show and flick them about local y while charging, hide on the shot.
- holy_tower_light: pivot 0, 1.74, 0, the bell's mouth. Light: rest scale 0, swell on the pulse, back to 0. The bell does not move.
- mine_windlass: joint the drum's axle, pivot 0, 0.92, 0. Spins about local x only; the crank turns with it.
- mine_rope: joint the knot on the drum's side, pivot 0, 0.92, 0.1, hanging straight down 0.52. Scale local y by the rope still out: (0.52 minus the bucket's rise) over 0.52. It stays tied at the drum.
- mine_bucket: joint the rope's end at its handle, pivot 0, 0.40, 0.1. Moves along local y only, up as the drum winds: rise = drum radius 0.1 times the drum's turn in radians, from 0 at rest up to 0.44 under the drum.
- saw_table_blade: joint its axle, pivot 0, 0.42, 0. Stands across the items' path facing the camera (8 Nov) and spins about local z only.
- mason_wheel: joint its axle, pivot 0, 0.42, 0. Spins about local x; the crank turns with it.
- lumber_camp_axe: joint the head in the block, pivot -0.3, 0.46, 0.3. Rocks about local x.
- forge_hammer: joint the pin on the beam over the anvil, pivot 0, 1.72, -0.5. Swings about local z only: up to about -40 degrees, down onto the anvil at 0.
- forge_fire, kiln_fire and pot_maker_fire: flame, scale them to breathe. forge_fire pivot 0, 0.47, 0.5 (the hearth at the back); kiln_fire pivot 0, 0.17, -0.72; pot_maker_fire pivot 0, 0.11, -0.2 (the furnace mouth at the front).
- outpost_fire: flame on the campfire, pivot 0.42, 0.07, -0.42; scale it to breathe. outpost_light: the lantern's glow, pivot 0.86, 1.86, 0.5; scale it to flicker or swell it at dusk.
- pot_maker_chimney: an empty node at the chimney's mouth, 0.3, 1.8, 0.45, where feel puffs the smoke (orange for fire pots, pale blue for ice pots).
- combiner_vise: joint the screw, pivot 0.17, 0.74, 0. Slides along local x only, the jaw riding its screw.
- unloader_crate: joint its tilt axis on the low front edge, pivot 0, 0.66, 0.08. Rocks about local x only: rest tipped 26 degrees; tip it further down the chute to pour, back to stand it up.
- hearthfire_crystal: pivot 0, 3.5, 0. Spins about local y.
- belt_junction_paddle: joint its post in the plate's middle, pivot 0, 0.24, 0. Turns about local y to point at the out it sends to.
- gate_bar: joint the hinge at the tall post, pivot 0, 0.95, -1.34 in gate and gate_plank, 0, 0.95, -0.86 in gate_stone (the south pillar's inner face). Swings about local x only: shut along +z, up to about 80 degrees to open.
- Boss cart (Art/Models/bosses): rift_ox_cart_wheel_l and _r sit on their axle at y 0.42, x 0.74 and -0.74, and spin about local x only.

Facing at rotation 0: the working side looks south (-z), the side the camera sees. That covers the kiln's fire mouth, the forge, the unloader's chute (it ends at the tile's south edge on a belt) and the catapult's spoon.

Sizes that differ from the tile rule:

- Footprints since the grid was halved, origin always in the middle: lumber_camp, mine, unloader and the towers 2 by 2 (their old size, unchanged); saw_table, mason, forge, kiln, combiner and catapult 3 by 3; storehouse_rack and hearthfire 4 by 4. A 2 by 2 or 4 by 4 model goes on a tile corner, a 3 by 3 on a tile centre, as the sim snaps them.
- Makers on the axis (8 Nov, DESIGN.md "Makers take in at the back and give out at the front"): at rotation 0 items come in at the north (+z) mouth, cross the working part and leave by the south (-z) mouth. Decks have belt mouths at north and south only. docs/art/oak/axis_<maker>.png shows each with an item on the in belt, in the machine and on the out belt.
- The catapult is an open oak platform on four poles, floor at 1.2, the machine on top; belts reach any side's middle under it. The 3 by 3 makers stand on a low plank deck with a short post at each corner. The working part is in the middle, and the back and front sides each have a belt mouth in their middle: two rails and a lip at belt height, 0.5 deep. The saw and mason tables keep their 2 m length inside the deck.
- hearthfire: each fence side has a gap in its middle, 1.24 wide, for a belt.
- palisade, wall_plank and wall_stone lie along z, 1 long, 0.5 thick at most, one wall piece a tile: set WallRenderer's PieceLength to 1. Walls stand about 1.4 high since 8 Nov (DESIGN.md "Walls stand higher"), a little under a tower's floor at 1.55; docs/art/oak/stone_walls_60.png shows the 60 degree camera still sees a belt 1.5 behind each of them.
- gate, gate_plank and gate_stone are the whole gate, 3 long along z (three wall pieces), origin in its middle: draw one gate model per gate, not one per piece. Each holds gate_frame and gate_bar.
- Items are 0.6 long at scale 1: drop BeltRenderer.ItemScale for them, or they come out 0.36 long.

Loading: the art table's menu in MainScene.cs lists every model under Art/Models by file name, so rerun it and these come through ArtTable.Model.

Materials: the importer brings its own, so swap each mesh to the toon material with oak_palette.png as texture, point filter and no mip maps. Tread meshes take oak_slats.png the same way, with Repeat wrap.

## Pieces

Each mesh is named after its file. Frame and tread meshes are apart, so world can draw them as today's frames and running batches.

- belt_straight: _frame, _tread. Joins end to end.
- belt_turn_from_right, belt_turn_from_left: _frame, _tread. Two files because the band runs the other way. The names match BeltRenderer's FromRight and FromLeft: items come in from that side and leave by +z.
- belt_bridge: _frame, _tread. Level with belts at the tile's edges, deck underside at 0.67 over the belt below, four thin posts in the tile's corners (z 0.475 and -0.475) clear of a belt 0.9 wide.
- belt_junction: belts in or out on any side. _hub (a round plate on the 0.5 by 0.5 square of BeltRenderer.ForkSize) and _paddle, then for each side n, e, s, w (n is +z, e is +x): _arm_<side> (the rails, 0.25 long, out to the tile edge), _arm_<side>_in and _arm_<side>_out (the tread, its v running toward the hub or away from it, so the slats scroll the right way with the same offset as every belt), _arrow_<side>_in and _arrow_<side>_out (a cream arrow pointing in or out). Per side: a belt coming in shows the arm, _in and _arrow_in; a belt going out shows the arm, _out and _arrow_out; no belt hides all four.
- Every straight, turn and bridge tile has a small dark arrow in the middle, still while the slats move under it.
- belt_water_straight, belt_water_turn_from_right, belt_water_turn_from_left (8 Nov evening): the water belt, a belt tile carried over water on two oak piles, each with a stone collar at the waterline and two iron shoes, a cross beam under the frame. _frame and _tread exactly as the belt they copy, so the band scrolls the same way. Only the piles differ; on a turn they step in to stay on the tile.
- belt_end: one small roller at the +z edge of a tile. Same rotation as the tile for the end of a run, turned 180 degrees for the start.
- saw_table: _frame, _blade. The table top is at belt height, so bundles ride straight on. Since 8 Nov evening the blade stands along the in to out path, its disk in the yz plane, so the log runs into it lengthwise and splits in two. The blade object sits on its axle across the path at y 0.42: spin it about local x, positive turns the top teeth toward the incoming log (+z, the in side). The stone sawmill (Art/Feel/wood-set/saw_table_stone.glb) keeps the same blade.
- storehouse_rack: _frame, _goods, 4 by 4. Goods apart, so a rack can stand empty.
- arrow_tower: _frame, _bow, _limb_l and _r (children of the bow), _cord_l and _r (children of their limbs), the empty _nock (child of the bow), _bolt (child of the nock). The bow object sits in the middle of the floor at y 1.55 and shoots along +z: turn it about local y to aim. The crate on the floor holds wood arrows.
- lumber_camp: _frame, _axe (head in the block, rock about local x). mine: _frame, _windlass (spin about local x), _rope, _bucket. mason: _frame, _wheel (grindstone and crank, spin about local x). forge: _frame, _fire (scale it), _hammer (hangs from the beam, swing about local z). kiln: _frame, _fire. pot_maker: _frame, _fire, the empty _chimney. outpost: 2 by 2, _frame (deck, tent open to the south, campfire ring, lookout pole), _fire, _light. combiner: _frame, _vise (the moving jaw, slide along local x).
- unloader: _frame, _crate (rock about local x to tip it down the chute, which ends on a belt at -z). hearthfire: 4 by 4 units, origin where its four tiles meet, _frame, _crystal (spin about local y), gaps in the fence for belts. catapult: _frame (the platform), _turn (since 8 Nov evening, no wheels: a turntable disc on the deck at 0, 1.2, 0 carrying the machine; turn it about local y to face the target before the arm swings), _arm (child of _turn, level at rest, the throw swings it up about local x), _stone (child of the arm, in the spoon), _winch (child of _turn). catapult_stone the same. flame_tower (the spire since 8 Nov evening, S7 row 2, the red brute): _frame (plinth, three stepped tiers, two prongs), _ball at 0, 2.68, 0 between the prongs (swell it to charge; it stays there, the tower never throws it), _fire (flames over the ball, scale it to flicker, lean it about local x toward the target on the shot), _breath (the shot: a cone of flame along +z from the ball's middle, 0.95 long; hidden at rest, shown and stretched along local z to reach the target, the sim's 60 degree flame cone). frost_tower (S7 row 3, slender, three twisted columns): _frame, _crystal (the frost ball at 0, 3.0, 0, spin about local y), _motes (three ice motes over the ball, turn about local y), _shard (inside the ball pointing +z, fly it out on the shot). Both have a _stone file with the same parts. tesla_tower: an open frame of four poles on a stone footing, an iron mast, _frame, _coil, _spark_1 to _3. holy_tower: the same pole frame with a roof beam and a silver bell hanging under it, _frame, _light. Both 2 by 2.
- ballista_mast (second wave, 8 Nov evening): 2 by 2. A tall mast on a stone footing, four struts, a ladder on the south face and a crow's nest at y 2.55. Parts:
  - _frame.
  - _swivel: the turntable on the nest floor at 0, 2.55, 0. Turn it about local y to aim.
  - _cradle: the stock on its trunnion, child of the swivel, at 0, 3.01, 0. Tilt it about local x; negative raises the bolt toward a flyer.
  - _limb_l and _r: the arms, children of the cradle, pinned at the grip.
  - _cord_l and _r: children of their arms, tied at the tips.
  - the empty _nock, child of the cradle, and _bolt, child of the nock.
  The draw is the arrow tower's: bow_draw() in build_oak.py with the ballista's sizes. On the shot, hide the bolt.
- harpoon_pier (second wave): 2 by 2, built on a shore tile. Planks on piles, the -z half over land and the +z half over water. Parts:
  - _frame.
  - _launcher: the post, at 0, 0.5, 0.05. Turn it about local y to aim along the water.
  - _gun: child of the launcher, at the fork 0.55 above. Tilt it about local x.
  - _limb_l and _r and _cord_l and _r: a steel prod with the same cord rig, children of the gun.
  - the empty _nock, and _harpoon, child of the nock.
  - _reel: under the stock's tail. Spin it about local x.
  - _line: child of the gun. Tied at the eye on the gun (its pivot), it runs along local z to the harpoon's tail. As the harpoon flies out by d, stretch the line along local z by (L + d) / L, where L is 0.535, the eye to the tail at rest. Drawn by p, it is (L - p) / L.
  The pictures motion_ballista_close and motion_harpoon_close show rest, drawn and loosed up close.
- palisade: one tile of wall, long along z, 1 long, 0.5 thick. gate: the whole 3 long gate on the same line, _frame, gate_bar (hinged at the tall post, lies along +z, swing up about local x).
- item_<id>: one file for each key in content/items.json, and check_oak.py fails if one is missing. One mesh, standing on y 0, long side along z, about 0.6 units long at scale 1, at most 0.42 high so it passes under a bridge. Arrows point to +z, and their head and feathers carry the material's colour. Draw at scale 1, without BeltRenderer.ItemScale.

Triangles: straight 300, turn 552, bridge 448, junction 744, end 196, small machines 672 to 1860, 3 by 3 makers 1296 to 2088, rack 8284 (goods included), items 36 to 524.
