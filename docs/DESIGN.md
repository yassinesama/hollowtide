# Hollowtide (placeholder name), design

A top-down 2.5D medieval fantasy game for Game Off 2026 (theme SHIFT, deadline 1 December 2026). By day it is a factory game: you mine, cut and refine, and belts carry everything to your towers and your storehouses. By night it is a tower defense: the Hollow pour out of rifts and run for your Hearthfire, and what rolls on the belt into each tower decides what it shoots. A small hero explores the fog, feeds towers by hand in an emergency, and leads the strike that closes a rift. After three nights the summer turns to winter and the rules change.

Status: design settled with Yassine in chat on 2026-11-03 (third pass, the full factory version). Numbers are starting values, all configurable, none measured yet.

## Decisions log

Decided by Yassine, 2026-11-03:

- Three shifts only: day/night, summer to winter, and the ammo shift (what the belt feeds a tower decides what it shoots). Everything else from the first draft is cut.
- Full factory economy, Mindustry's way. Extractors on nodes, belts carry items, belts run straight into towers as ammo, refiners sit on the belt line, storehouses turn belt items into one global pile that buildings are bought from. No coins, no gold from kills, no workers, no recruiting. Every number in the game is a resource.
- Build from a bar at the bottom like a strategy game: click a thing, a ghost follows the mouse, click or drag to place it, it appears at once if the pile has the materials. Free placement, no visible grid. The hero does not need to be there.
- Towers are cliche magic towers, each fed by a mineral: arrow, flame, frost, tesla, holy, catapult. No crew. The mage tower is gone.
- Units are made Mindustry's way: a barracks with a belt input, what arrives decides the unit, it keeps producing while fed, up to a cap set by the Hearthfire level, new units walk to a rally flag.
- Every unit and tower has a target rule you set: strongest, closest to the Hearthfire, weakest.
- Hero kept, small: walks faster than units, reveals fog, gathers by hand before extractors exist, carries a visible stack of up to 10 items on his back from a storehouse to a tower (the emergency hand), shifts between bow and sword, has an aura that speeds towers near him, leads expeditions, respawns at the Hearthfire 20 seconds after dying. No horse.
- Enemies go for their target (the Hearthfire by default) by the cheapest path in TIME, computed: a wall costs the time it takes that enemy to break it, so a walker goes round a long wall and breaks through a short cheap one when the detour is longer (Yassine, 3 Nov night: "for walls it is better to compute"). Breakers smash walls and buildings on purpose (section 1).
- Dismantling anything intact refunds its full cost to the pile (Satisfactory's rule, said yes on 3 Nov). A building destroyed by monsters becomes a wreck: clearing the wreck refunds half, rebuilding it on the spot costs half (settled 3 Nov night after the review found the two rules colliding), so a lost building always costs something and is always cheaper to put back than to buy new.
- Units never stand on towers: they go out and fight. Archers shoot over walls and help the towers. Towers have no crew (said 3 Nov, evening).
- A tower type is chosen on the bar and has its own accepted inputs. It never changes type with what it eats; the feed changes the shot within the type, and the glow on top shows the current feed. Holy tower uses the yellow tower model, not the church. Bats are the Quaternius bats scaled down.
- The level of a building must be obvious at a glance (asked 3 Nov): one more floor and one more flag per level on the modular KayKit towers; the Hearthfire gets a bigger ring and a taller flame per level.
- Towers get levels, but not yet (said 3 Nov, evening): after ring 1. Two upgrade roads will exist: levels (the same tower, stronger) and improvements you pick from (a choice, not a ladder). Currency undecided: materials from the pile, a rare mineral, or scrolls from ruins. Deferred, see section 12.
- Belt rules (said 3 Nov, evening): a belt can only end in a building that takes input; a belt ending anywhere else stops and fills up; a building that takes no input shows no socket; a belt cannot start from a building that gives no output. The sim refuses the placement with reason `no_input` or `no_output`.
- Hero model: H2 the Barbarian for now; the real hero comes later.
- From the Satisfactory research, folded in as assumed: a stopped belt is a full belt and items never vanish; nodes have a purity (0.5x, 1x, 2x) shown and never explained, the rich ones out in the fog; rates divide cleanly (drill 60 a minute, forge 30, hopper 10) and hovering a tower shows how well it is fed; an empty hopper at night is a loud alarm the hero can fix by hand.
- Losing: the Hearthfire has a health bar (500). Monsters that reach it hit it; at zero it goes out and the run is over. It mends slowly by day.
- Intel on the next wave comes from territory: an outpost in sight of a rift shows that rift's wave at dusk.
- Seasons in the jam build: summer then winter, 3 nights each, 2 minutes of day and 2 minutes of night, all in one config file.
- Graphics: Warcraft 3 feel, KayKit characters on their shared rig first, generated models on a dummy later if time allows, non-biped monsters animated in code.
- Engine: Unity 6 (URP), C#, pure simulation in its own assembly, web export must work. Decided after the builder session made the same showcase in Godot 4 and Unity and Yassine compared them. The Godot twin in game/ stays as a reference until ring 1 is under way.
- Maps: first one by hand, then a generator with rules. Repo private on Yassine's GitHub until submission.
- Sound (said 3 Nov night, after everything else is done): a simple sound for every action and event, a small light music by day, and at night no music, only a quiet ambience (wind, crickets, the fire crackling). Stock CC0 clips.

Decided by Yassine, 2026-11-04 (after his first play of the 05:05 build):

- Fog has three states, Warcraft 3's way: never seen is black (no ground, no nodes, nothing); seen before but not in anyone's sight now is the fog again (dim ground, no enemies, no items moving); in sight is clear. Sight comes only from the hero, buildings and units he owns, and goes away when they leave or die. Nothing stays revealed for free.
- Sight and range: towers see 3 times further and shoot 2 times further than before; the hero sees 2 times further.
- Walls are thick enough to read from the high camera: half a mesh (0.5 m) at least, drawn and collided the same.
- What is drawn blocks, what blocks is drawn: a mountain or forest is impassable exactly where its picture is, so a wall can be built up to its foot. No hero walking through a ridge.
- A walk order into the fog or onto a blocked spot still moves the hero: he goes to the closest reachable point to the click and stops there.
- A belt end snaps to the socket of the building it is pointed at and the last piece reaches it, never a belt that stops short of a tower; two forks side by side are both reachable, the end snaps to the one nearest the cursor.
- One song at a time: a season or phase change stops the old loop before the new one starts.
- Auto-connect searches for a road: when the straight or one-bend belt between two sockets is blocked, the ghost does not stay red, it looks for another way (more bends, round the obstacle) and shows the first green one; red only when no road exists at all, with the reason.

Decided by Yassine, 2026-11-04, second batch (the early game is too hard):

- The arrow tower eats wood directly. One wood is 10 wood arrows; the hopper holds 50 wood (500 shots). The hero unloads his 10 wood into a tower and it has 100 arrows: early on no belt is needed at all. Wood arrows are today's arrow (2 hits kill a runner); the arrow maker's arrows become the better arrow (iron tipped) later, ring 0 teaches wood only.
- Towers are cheap so you build many: arrow tower 10 wood, no stone (content tunes the rest the same way).
- A combiner building: two inputs (north and south), one output, and what arrives decides the recipe from a table in content (wood and iron make iron arrows, stone and lapis make ice pots, and so on). Over time it replaces the one-recipe refiners; the old ones stay on the bar until Yassine says.
- Belts piece by piece: a single belt piece placed against a belt end joins it and takes its direction; a quarter turn fits in one tile and is drawn as a curve, not two straight pieces; click and drag draws the run and the game straightens and snaps it so it looks like what you meant. Complex drags are the tests: an S, a U turn, round a building, into a combiner from both sides.
- Belt density: an extractor's rate puts one item every 3 belt pieces at belt speed, so a belt shows a few items, not a full queue.
- Wood: many small groves of single big trees; a lumber camp built on a tree looks like a chopped trunk with an axe in it (the chop animation can wait).
- Towers side by side form a wall: the footprint is the full tile so neighbours touch, the base is drawn wide enough that ten in a row read as a wall, and enemies treat a tower row like a wall (break through or go round by time cost).
- Admin: the spawn sliders per monster kind and a wave size multiplier are available on every map, not only the equilibrium world.
- After all of it, ring 0 is re-tuned by content and played again.
- Many more trees (said after seeing the groves): trees everywhere, often in clusters, and a cluster of trees blocks enemies the way a mountain does, so the map's lanes are shaped by woods as much as by the ridge; cutting a cluster down with lumber camps opens a new lane. The hero walks between trees where they stand apart, nobody walks through a dense cluster.
- Belt routes go the most direct way, Lucidchart style: a drag is a start and an end, the game draws the straightest orthogonal road between them (shortest first, fewest bends, leaving and entering sockets straight), never a snake that follows the finger. A click on the way adds a waypoint when the player wants a detour.
- A belt can be built with nothing feeding it: start on empty ground, end on empty ground, it sits idle until something connects. The sim no longer refuses a belt for no_output; only a start pressed against a building's socketless side is left unlinked.
- Every building says what goes in and what comes out, at a glance: on the bar's hover card and on the selected building's panel, the name, its icon, then "needs 1 wood and 2 iron" with the item icons and "makes: iron arrows" with its icon (towers: "eats: wood, iron arrows"; extractors: "makes: wood"; the storehouse: "takes anything"). No reading the design doc to know what a kiln wants.
- Dragging a belt back over itself never doubles it: moving the finger back along the drawn road shortens the road to that point (undo by retreat), and the ghost is only ever the route from the start to the current end.
- The hero shoots while walking: in bow mode he keeps auto-shooting the nearest enemy in range as he moves, no stop to fire (the sword still needs him to be next to the target).
- Socket arrows on every building: a red arrow pointing in on each side that takes, a blue arrow pointing out on each side that gives, drawn on the ghost, on a hovered or selected building, and on every building while build mode is open. The combiner takes on three sides (north, south, west) and gives on one (east); it replaces the earlier two-input shape.
- Rotate while placing (R or the button) stays; and an Edit mode (E, or an Edit button on the selected building) for every building: pick it up and drop it somewhere else, rotate it, at no cost; the belts that touched it are cut at its old sockets and the hopper's contents travel with it.
- A belt fork takes a full mesh (the 1 m square round its point) and drops onto any point of a belt, a corner or a point next to a socket included: it cuts the belt there and the two halves link to it. Never refused on a belt for a half-tile reason; the ghost snaps to the nearest belt point.
- A belt merge, the mirror of the fork: a full 1 m square that takes belts on up to three sides and sends everything out the fourth. The maths, settled: the output belt moves at belt speed with one slot per item spacing; each tick the merge fills the next free output slot from its inputs in turn (round robin over the inputs that have an item waiting at their end), so with every input full each gets an equal share of the output's rate, and with slack every input flows at its own rate; an input whose item cannot enter simply stops (a stopped belt is a full belt, items never vanish or stack), which is how an overfed belt slows down. Items keep their order per input. Fair share when saturated, no priority side, no buffer inside the merge.
- Extractors work an area, not one node: a lumber camp takes from the trees inside its circle, one tree at a time (the nearest with wood left), and moves to the next by itself when one is bare; it needs at least one tree in its circle to be placed. The mine does the same with the rocks in its circle. Trees regrow, very slowly: the numbers are set so that one plain lumber camp needs about 8 trees in its circle to run forever (the regrowth of 8 trees equals one camp's rate; with the camp at one wood every 2 s that is one wood every 16 s per tree). The number 8 will move later.
- Rocks the same way (asked after the groves): a rock node is one big round boulder, tree sized, drawn bigger or smaller by how much stone is left; more of them, in groups near the base like the groves; a mine needs about 3 rocks in its circle to run forever, so rock regrows at a third of a mine's rate per rock (the mine takes one stone every 6 s, so one stone back every 18 s per rock), and a group is 4 boulders (one in the middle the mine is built on, 3 round it). Ores (iron, coal, lapis, copper, silver) stay finite, they are the thing you go out for.
- Stone arrows (yes on 4 Nov, afternoon): the arrow tower keeps two stores, arrows and stone tips. One wood in = 10 arrows, one stone in = 10 tips; each shot spends 1 arrow and, if a tip is there, 1 tip, and is then a stone arrow at double damage. Wood only shoots wooden arrows, stone only shoots nothing. The tower holds 100 arrows (10 wood) and 100 tips (10 stone), so the hero's full load fills it. Two thin bars on the tower, brown for arrows and grey for tips, numbers on hover; a stone arrow flies with a grey head. The hover card says "Eats wood (1 = 10 arrows) and stone (1 = 10 stone tips, double damage)".
- Stone arrives 3 times slower than wood: the mine makes one stone every 6 s against the camp's one wood every 2 s, so stone is the scarce upgrade.
- Buildings have a wood layer and a stone layer: every building is built in wood first (wooden look, even the ones whose model is stone today get a wooden skin) and can be upgraded to stone from its panel for a stone cost, which doubles its health and gives it the stone look. This is the first level of the levels work (section 12); one upgrade step for now, more later. Named "Reinforce" (4 Nov, afternoon) so "stone" on a tower's card only ever means the ammo; and a building can be built reinforced straight from the bar (a Stone toggle on the bar, or Shift held while placing) for its wood cost plus its reinforce cost, same result as reinforcing after.
- Belt pieces, forks and merges are all one mesh: a belt tile is 1 m long and nearly as wide (0.9 m), a fork or merge is a 1 m square sitting exactly on the belt line, the belt tiles next to it end at its edge, so a belt with a fork in it reads as one continuous strip with a box on it, never a box beside the strip (Yassine's 12:28 picture: the fork sat half off the belt). Items are sized to the tile.
- A fork shows all three sides it can give on in blue (dim where no belt leaves yet) and its taking side in red; a merge the mirror. Arrows always visible on the placed piece, not only on the ghost.
- Every bar entry has a key, shown on the icon and as the highlighted letter in the name: Belt B, Belt fork F, Belt merge M, Lumber camp L, Mine I, Storehouse S, Arrow tower A and towers 1 to 6 in bar order, Wooden wall W, Gate G, Take down Backspace; find the hero moves from F to H. Keys that clash with hero-mode keys are fine because the two modes never overlap.
- A stopped belt looks stopped: when a belt is backed up and nothing moves, its stripes stand still; only a moving belt scrolls.
- Edit mode shows the same circles as placing: the work circle of a camp or mine with the count in reach, a tower's range, an outpost's sight.
- The fork and the merge go anywhere, on a belt or on empty ground, exactly where the player puts them and facing the way he turned them; belts drawn later link to their sides. Only belt shapes self-correct, never a fork's or merge's place or facing.
- Keys (Yassine, 4 Nov, after vetoing a camera change): the camera keeps W A S D to pan and Q E to turn; the bar letters avoid them: Belt B, Fork F, Merge M, Lumber camp L, Mine I, Combiner O, Iron forge N, Arrow maker K, Crystal kiln P, Pot maker J, Storehouse T, Barracks U, Outpost Z, towers 1 to 6, Wooden wall V, Stone wall Y, Gate G, Take down Backspace; Edit E works on a selected building when no tool is in hand; find the hero H.
- The hero's two columns never shrink: both at the same item size, 10 high, one behind the other on his back along his facing.
- Frame cap: the game draws at most 60 frames a second with vsync on, 15 while its window is unfocused or the game is paused, and an admin row sets 30 for battery play. Never uncapped (4 Nov: the uncapped Mac app pegged the GPU).
- Belts never cross: a belt cannot be laid across another belt (refused, the router goes round); a belt merge is the only way to bring two lines together (side joins removed 5 Nov, see below).
- F12 saves a full-screen picture of the game to ~/Desktop/hollowtide-shots/ (the Mac's own Cmd Shift 3 works too).
- No overkill (my call after the doubled range made two towers waste a quarter of their arrows on the same lead runner): a tower does not aim at an enemy whose remaining health is already covered by shots in flight; it takes the next enemy by its rule. Splash shots are not counted as covering anyone.

Decided by Yassine, 2026-11-05 (phone play):
- The hero hands over what the building can take, in this order: first the building's main item (wood for an arrow tower), then, when that column is empty or full on the building's side, the improvement item (stone tips). An item the building cannot take (coal at an arrow tower) is simply skipped and stays on his back; it never blocks the items it can take, and the game never says "cannot take" while something on his back fits. The refusal shows only when nothing he carries fits.
- The hero does not shoot while he is busy with an action: gathering, handing over, repairing a wall, or any other hands-on task. He shoots while walking or standing idle only. The bow comes back the moment the action ends.
- Rows by dragging (Yassine agreed proposals 1 and 2): with the fork tool, press and drag lays a fork every metre along the line; forks in a row pass items along and share fairly, so a fork line beside a tower row is the pipe that feeds every tower (the arrow tower takes from all four sides). With a tower tool, press and drag lays a tower every 2 m. Same gesture as the belt drag; refused spots are skipped. Towers stay 2 m, belts and forks 1 m. Towers do not pass items to their neighbours (kept as a fallback only).
- A belt flows from the thing that gives to the thing that takes, whichever way the player drew it. A belt between a lumber camp and a tower runs toward the tower even when it was dragged from the tower. When one end touches a giving socket (or a belt's open end) and the other a taking socket, that fixes the direction; only when neither end tells (both ends on empty ground) does the drag order decide. Single pieces follow the same rule from their neighbours. The ghost shows the settled direction before the click.
- One tile for everything built (Yassine, 5 Nov 13:20, after the fork pipe cost challenge): the tile is the unit of the game and the only word for size; nobody says metres any more, in the design, the hints, the prices or the admin panel. Today's 2 m map cell is that tile. Every built thing is one tile (belt piece, fork, merge, every tower, combiner, lumber camp, mine, storehouse, barracks, outpost, every refiner); the Hearthfire is 2 by 2 tiles; walls run along tile edges. Positions are tile positions, no half tiles, no socket points: a building takes on the sides that take and gives on the sides that give (the combiner keeps three in and one out), and two tiles touching with a giving side against a taking side feed each other, forks and merges included, so a fork row is a touching line of boxes. A belt tile has an in side and an out side and turns inside the tile; a belt still flows from the giver to the taker. Prices per tile: belt 0.5 wood, fork 1 wood and merge 1 wood (both were 8), towers unchanged. Belts, forks and merges do not block walking: the hero, units and monsters walk over them; towers, refiners, camps and walls block. Distances in content (ranges, sight, work circle, speeds) are rewritten in tiles. Accepted cost: about two days without a playable app while the sim, the UI and the world meet, and a plugged-in afternoon of bot sweeps afterwards to re-prove the rings.
- The core replaces the Hearthfire (Yassine, 5 Nov 13:40): the Hearthfire as a thing will disappear; until it has a name it stays called Hearthfire in the code; its dummy look (Yassine, 5 Nov 14:35, "change the fire model to something that makes sense") is a 2 by 2 stone plinth with a standing stone and a glowing crystal set in its top, the level stages round it, no fire. It still is the thing to defend and the lose condition. It has levels, and each level does three things: the player sees further (sight radius grows per level), the next resource becomes gatherable (by the hero and by its extractor), and the buildings of that resource unlock. Locked buildings are not on the bar at all (Yassine, 5 Nov 14:20, overriding the greyed idea): the bar shows only what the current level can build, and the core's panel is where the player reads what the next level unlocks. The ladder, tiers 1 and 2 decided, 3 and up my proposal to confirm: level 1 wood (lumber camp, belts, fork, merge, arrow tower with wood arrows, wooden wall, gate, storehouse); level 2 stone (mine, Reinforce upgrade from wood to stone on every building, stone tips, stone wall, catapult since it throws stone; the Stone toggle and building reinforced directly are removed, everything goes through Reinforce); level 3 coal and iron (iron forge, iron arrows, flame tower, barracks); level 4 crystal and copper (crystal kiln, frost tower, lightning tower); level 5 silver (holy tower, pot maker, outposts and expeditions). Each building row in content says its level. Growing a level costs resources of every tier opened so far, and the bill grows (Yassine, 5 Nov 14:00): level 2 costs 30 wood; level 3 costs 100 wood and 30 stone; my continuation to confirm: level 4 costs 300 wood, 100 stone and 30 iron; level 5 costs 1000 wood, 300 stone, 100 iron and 30 frost crystal. Delivered to the core by hand or by belt, each item counted separately, the core's panel shows what is still missing. Changed 5 Nov 14:25 after Yassine's play (the first 30 wood vanished and he could not build): everything brought to the core joins the pile, always, by hand or by belt; nothing is skimmed for the bill. Levelling is a choice: the core's panel has a button "Level up" that pays the whole bill from the pile at once (greyed with what is missing until the pile holds every line). Test: wood streamed by belt or handed by the hero raises the pile count one for one. Early on the player chooses between arrows and progress; this closes the "fire never grows" question. The dev rings (content/rings.json) stay the jam scope, separate from the levels.
- No side joins (Yassine, 5 Nov, from his play): a belt that ends against the side of another belt does not feed it. Its items stop at its last tile and wait. The only way to bring two lines together is a belt merge dropped on the receiving belt's tile (which cuts in and takes from its sides). The ghost says so at such an end: "Ends here. Drop a belt merge on the other belt to join".
- Two games in one (Yassine, 5 Nov 14:50): the jam judges give five minutes, so the first thing anyone plays is a short tutorial, "First Night", and the full run with the five core levels waits behind it for whoever is hooked. First Night is about five minutes: scripted steps, one at a time, each a thing to do (move the hero, gather wood, hand it to the core, place a tower, lay a belt from the prebuilt camp, build a wall), and the game shortcuts to night when a step is done, with a handful of monsters spawning close so the fight is quick; the hero kills monsters too; two short nights, then "the real game" opens on the first map with the level ladder. Days and nights in the tutorial are short (content numbers), and the step list is content, not code. The full run keeps everything.
- Stone arrows are made, not mixed at the tower (Yassine, 5 Nov 15:00, after stone could not reach the far towers of a line): the combiner moves to level 2 and its first recipe is 1 wood plus 1 stone into one item, stone arrows (10 shots, double damage). A tower takes wood (plain arrows) or stone arrows; stone alone does nothing at a tower, and the "stone tips" store inside towers is removed. One belt, one ammo, the whole wall gets the good arrows.
- Sound (Yassine, 5 Nov 15:00): two music loops play at once during a winter day, a bug to fix. Two toggles on the top strip, music and sounds, each off or on, remembered between runs.
- A menu, not an automatic tutorial (Yassine, 5 Nov 15:20, after the tutorial was built when he had asked only for its design): a plain launch opens the same game as before, nothing starts on its own. The game gets a start menu with the ways to play: Play (the first map with the level ladder), First Night (the tutorial), Sandbox (the equilibrium world with everything open), and later Continue. From any game a Menu button (and Escape) leaves the current game for the menu, with a yes or no since the game is lost. The jam page will say "start with First Night" instead of forcing it.
- Waves come in batches, not a trickle (Yassine, 5 Nov 15:40): a night's wave spawns as groups that arrive together, so a swarm hits the line at once; a wave row in content says its groups (count, kind, seconds apart) and the monsters of a group spawn within a second of each other and walk together. The admin's "keep spawning" slider also spawns in batches (its rate per minute kept, released as a group every N seconds).
- Ammo balance (Yassine, 5 Nov 15:50, stone arrows were too slow to matter): one stone arrow item is made from 3 wood and 1 stone: wood is the shafts (1 wood = 10 arrows, so 3 wood = 30), the stone tips them, so one item is 30 stone arrows (changed from 100 at 16:20, "the numbers must make sense"); a tower's store is 100 shots for either ammo. Wood arrows are nerfed: 4 hits to kill a runner (damage 4 against 16 health); a stone arrow kills a runner in one shot (16). A tower always shoots its best ammo first. The bar over the tower shows two layers: the best ammo on top (full stone reads full), the lesser one as a second layer under it. Same shape for iron and fire arrows at their levels.
- Every building the bar offers is tested when picked: the ghost's arrow count and directions equal the building's sockets at every rotation, checked against the sim's own socket table (the fork: no fixed arrows, one green arrow per link; the merge: three in, one out).
- Touch aiming (Yassine, 5 Nov 16:30 and 17:05, phone): the finger hides the tile it aims at. A first fix moved the spot one tile above the finger; he refused it ("it doesn't start from where I start with my finger"). The rule now: the spot is always exactly under the finger, from press to lift, and a round zoomed window above the finger (below it near the top strip) shows the tiles, ghost and arrows the finger hides. A quick tap lands under the finger; lift fixes a belt or wall line and Place builds it. First Night has phone words (touchText) that say press, slide, lift and Place.
- The first map is a mountain hold (Yassine, 5 Nov 17:15): one small map, about a quarter of First light (aim 50x36 tiles), the base in the bottom third. The south edge is the end of the world, west and east are impassable ridges the full height of the map, and one rift stands at the north end of the valley: enemies come from one side only. The player sees up to the natural wall line and a few tiles beyond from the start. Every batch is 10 enemies spawning together, and a wave is several batches (night 1 two batches, night 2 three, night 3 four, then tuned). Play starts on this map; First light stays as a file. Later maps open the other sides.
- Camera past the edge (Yassine, 5 Nov 19:40): on the mountain hold the camera must be able to slide past the map edge, up to about half the screen of black, on every side. With the top strip and the bottom bar covering the picture, a camera stopped at the edge hides the edge itself; seeing the black outside is how the player knows where the map ends. The earlier cap (camera never looks past an edge) is replaced by a cap at half a screen beyond the edge.
- Wall damage and crowd overlap (Yassine, 6 Nov 00:10, review build): ten runners broke a wooden wall edge "super quick" (100 hp against 5 damage a second each is about 2 s). Walls must hold long enough for towers to work; content proposes the numbers, the sim adds a cap on how many enemies can hit one edge at once. Enemies also overlap each other too much: their hitbox must be respected, or kept a little wider. He picks the spacing from side by side pictures of the same swarm at several spacings.
- A gate goes on top of a wall (Yassine, 6 Nov 09:40): placing a gate on a tile that already holds a wall edge replaces that piece of wall with the gate, with the wall's price for that edge refunded or counted off. The player must not have to take the wall down first.
- A wooden wall upgrades to stone in place (Yassine, 6 Nov 09:50): drawing a stone wall line over wooden wall edges turns those edges to stone, paying the stone price per edge (no wood back), health kept at the same share of the new maximum. Today the stone line skips edges that already hold a wall, so the player had to take the wooden wall down first; that is gone. Stone walls and the mine still open at core level 2 (30 wood into the core), content's number.
- Wall numbers (me, 6 Nov 10:05, for Yassine to feel in the next build): wooden wall 300 health, stone 1200, runner hit stays 5, and at most 4 enemies hit one wall edge at a time (content key maxAttackersPerEdge per wall kind). Ten runners then need about 15 s on a wooden edge, which is the time two towers need to kill a batch; today it is 2 s. A full mend costs what the edge costs to build (it was 10 wood against 4). Stone wall moves to ring 0 so it exists on the Play map (it was ring 1 and absent from Mountain hold's tables); it still opens at core level 2.
- Monsters go their path (Yassine, 6 Nov 10:20): by default enemies take the shortest way to their target as if the player's walls were not there, and break whatever wall stands on that way. They do not weigh wall health and do not go round to a weaker side; "they should happily crash into the wall". Today the route counts a wall as a cost by its health, so blocking one side sends them to the other, which he finds too smart. Seeking the weak spot becomes a trait for later enemy kinds or a mode (reconnaissance: they know the weak spot and strike there), off by default.
- A road on the ground (Yassine, 6 Nov 11:00): the enemies' way from each known rift to the core is drawn as a dirt road in the ground, always visible by day and night, on every map including First Night, in place of the build mode dashes. The tutorial says "by the road" and "across the road" and there was no road to see; he built the tower off the glowing spot and the step did not pass. The road follows the same rule as the monsters (shortest way, walls not weighed) and redraws when the route changes.
- Only the first line hits the wall (Yassine, 6 Nov 11:40, from docs/swarm.html): a melee enemy hits a wall edge only when its body touches it; the second row and everyone behind wait, they cannot reach over the first line. Spacing 1.25 if that rule already keeps the second row out of reach at 1.25, otherwise 1.5 ("1.5 looks good"). The cap of 4 attackers an edge stays as a ceiling.
- Footsteps follow the ground (Yassine, 6 Nov 12:00, from the footsteps page): grass steps (card 1) on grass, gravel steps (card 3) on the dirt road, soft earth steps (card 2) on bare earth, which is the ground around the rift where the monsters come out. Steps are paced by the hero's walking speed, no clip twice in a row, none while paused.
- The rift is a wide portal (Yassine, 6 Nov 12:00): wide enough that a batch of ten walks out of it abreast, with bare earth around it. Monsters appear progressively through the portal, walking out of it one after another and taking shape as they cross it, "so it looks scary and nice"; no popping into place.
- Sound picks (Yassine, 6 Nov 12:20, from the sound pages): axe on a tree card 2 Plank hits; pick on rock card 2 Rock hits; arrow tower card 1 Longbow to try, the old swish kept as the fallback; enemy death depends on the monster, skeletons get card 1 Bones falling; dusk keeps today's single horn call, dawn gets M2 Small fanfare when the day comes back.
- The first map opens with a hold already standing (Yassine, 6 Nov 13:30): the front to defend is cut down first by natural things (a lake, forest, rock, others if they fit) so that what is left is the road through an entrance that is not wide. Across that entrance a wooden wall with a gate already stands, with two arrow towers behind it, both full of arrows, and a lumber camp near them not yet linked by a belt. By day a mob comes now and then so the player feels how a fight goes; at night the swarms come as they do now. Night 1 is survivable with the towers' own arrows and the hero. Night 2 needs the belt from the camp to the towers (the arrows run out otherwise): the wall may break but the game does not end if the player built nothing more. Night 3 does not forgive: fewer than three fed towers plus the hero and the swarm passes and hits the base. The first thing missing is the belt; the game teaches by what is already built.
- Economy chains accepted to try (Yassine, 6 Nov 13:45, docs/economy.html): each level's refined item pays for the next level. Level 1 wood, a sawmill (20 wood) turns 2 wood into 1 plank every 2 s; planks pay for level 2 things, the core's bills, later belts and walls. Level 2 stone, a mason (10 planks) turns 2 stone into 1 block; blocks pay for level 3. The same shape goes on with coal and iron, crystal and copper, silver, as the page draws it. Camps and mines always cost wood so gathering is never locked behind refining. It is a try: the numbers move with play.
- Monsters attack anything on their way (Yassine, 6 Nov 13:45): an enemy walking its straight path hits whatever stands on it, walls, gates, belts, camps, mines, refiners, storehouses, towers, until it breaks, then walks on. No more walking round a storehouse. The core stays the goal.
- Phone builds on request only (Yassine, 6 Nov 13:50 and again at the build 5 review): review builds are the local Mac app; a phone version is made with make web-deploy only when he asks for one (he asked for build 5 from his phone). The web deploy tooling stays in the repo.
- Workers swing at a human pace (Yassine, 6 Nov 14:20): the gathering animation (woodcutter, miner) plays at a normal pace, about one swing a second, and never speeds up or slows down with the building's production rate. The item appears when the sim makes it; the swing does not wait for it.
- Mountain hold nights (me, 6 Nov 11:30, from content's sweep on sim f86a311, for Yassine to feel): night 1 two batches of 10, night 2 three of 10, night 3 three of 20 at 15 s apart, then four, five and six batches of 20. With the hero idle: the prebuilt towers alone hold night 1 and lose three edges on night 2; the belt alone leaves the fire at 45 of 500 on night 3; three fed towers hold night 3 with one edge lost. Waves walk out of the portal as a front about 10 wide (each enemy keeps the sideways offset it had at the portal), so several edges get hit at once instead of single file; a lane that ends on rock or trees rejoins the road, and lanes close within 8 tiles of the core.
- No unbreakable walls (Yassine, 6 Nov 14:45, seen on the equilibrium map): monsters were hitting stone walls that can never fall. Every wall can be broken; a map that wants a lasting wall gives it a lot more health instead (the equilibrium lane walls, for example 20 times a stone wall). The unbreakable flag goes.
- Build target at the screen centre (Yassine, 6 Nov 17:40, phone, build 5): the zoom window above the finger is not good enough. On touch, in build mode, the ghost is pinned to the middle of the screen; one finger slides the map under it and the ghost snaps to the tile at the centre; Place builds there. A belt or wall line: Place once fixes the start at the centre, slide the map, Place again fixes the end. Nothing is ever hidden by a finger, so the zoom window and the aim-under-the-finger rule go away. His words: "have the construction target always be in the center of the screen then we can move the map however and it follows the middle ... we avoid every problem at once." Replaces the 5 Nov touch aiming decision. Follows on the phone (ui, accepted as the default, Yassine can overturn): a small cross marks the centre so Take down has a mark; a row of towers or forks is one Place each; belt bend points go (R still swaps the corner); the two tap route from building to building goes, a line still gets the game's road; the Copy box takes two Places for its corners.
- Waves four times bigger by default (Yassine, 6 Nov 19:35, Mac, build 7, mountain hold day 5 played at wave size 5 on the Admin slider: "you can by default have the waves x4, I did x5 now and I managed"): every night's enemy counts and pour rates become four times today's, so the Admin slider at 1 gives what 4 gave. Content multiplies the counts in waves.json and each enemy's perMinute by 4, nightlyGrowth unchanged; the slider stays for play tests.
- Wood must keep coming (Yassine, same play, 14 wood left on day 5 in winter with the lumber camp, mine, sawmill and storehouse all saying need wood): "the wood should replenish a little better or have more trees in the base". My pick, content applies, Yassine can overturn: two more woods inside the start light on every map (the hand maps and the generator), woods regrow 0.125 a second (7.5 wood a minute per woods, double today's 0.0625), and winter regrows at half instead of not at all (seasons.json regrowMultiplier 0.5; summer stays 1). Section 8's "not at all in winter" is replaced by this line.
- Nothing builds on a standing tree, belts included (Yassine, 6 Nov 20:05, Mac, build 8): a belt could be laid across a tree while a fork or any building could not. The rule is one: a tile with a tree that still has wood takes nothing; the lumber camp on its own grove stays the one exception (it clears the trees under it). My pick for the edge cases, sim applies: a bare tree (a stump) is free ground for belts, forks and buildings alike, since cutting a tree to make room is the factory loop (buildings were refused on a stump before); a covered stump does not grow back until its tile is free again; a tree growing back takes its tile at once.
- Trees in a mix of clusters and scatter, with room to build (Yassine, 6 Nov 20:05, build 8): today's groves, a ring of single trees around a middle one, scatter trees so evenly that belts cannot get through and nothing looks real. New layout, content applies, Yassine judges from the map pictures: dense irregular clusters (a camp grove is a cluster of 7 to 9 with its camp spot at the edge or inside, filler clusters of 3 to 6 as blobs not rings), a few lone trees between them, and clear ground kept around the fire and along the lanes so belts and buildings have room. Hand maps and the generator both.
- Planks feed the arrow tower too (Yassine, 6 Nov 20:20, build 8): a plank is processed wood, so it gives far more shots than wood. Numbers, my pick: 1 plank = 30 shots at the wood arrow's damage (a plank costs 2 wood, so 15 shots a wood against 10 raw, the sawmill pays). Feed order: iron, fire, stone arrows, then plank, then wood. Content only: a feed row on the arrow tower, its card text, the balance page.
- The unloader (Yassine, 6 Nov 20:35, build 8): stone arrows belted to the base sat in the pile with no way out but the hero's backpack. Mindustry's answer, his pick: a separate one tile building, the Unloader, placed touching a storehouse or the Hearthfire; you pick one item from the pile on its panel and it puts that item on its output belt, one item a second, taken from the global pile; nothing picked, nothing flows. The storehouse stays as it is (takes in, never gives out). Numbers: costs 6 planks (Yassine, 20:50: "the unloader is quite important, it should be plank or stone block"; planks since the sawmill is level 1, so it comes after the first refining step), 200 hp, level 1, ring 1, one output side like the lumber camp. A new word in words.json: Unloader, "Next to a storehouse. Pick one thing from your pile, it puts it on the belt." In the world (Yassine, 20:55): a small sign on top of it shows the picked item, the item's own picture, so you read what it pulls from across the map; nothing picked, an empty sign.

Assumed by me, to tune: every number below, and the exact tower and enemy lists (Yassine asked for cliche and obvious; the lists are my pick of cliche).

Researched: Game Off 2026 page; the SoundDrout Mindustry video; Kingdom Two Crowns; advancenine production method (research/advancenine/LEARNINGS.md); Tower Factory feel (research/real-civil-engineer/FEEL.md).

## 1. One day, start to end

A day is one round. Jam default: 2 minutes of day, 30 seconds of dusk, 2 minutes of night.

Day. The factory half. You place extractors on nodes, belts from them to refiners, storehouses and towers, walls to shape the lane, a barracks to make units. The hero walks out into the fog, chops a tree or mines a rock by hand if the factory is not there yet, loots a ruin, founds an outpost, and grows the Hearthfire from the pile when he can afford the next level. Everything you place is paid from the global pile and appears at once.

Dusk, 30 seconds. The sun drops. Every outpost that sees a rift shows icons above itself: what comes from there tonight (12 runners, 3 husks, 2 ice elementals). The ammo shift at dusk is three moves, because a belt keeps carrying what is already on it (a 20 m belt holds about 27 items, half a minute of the old shot): dismantle the wrong belt (its items go back to the pile), lay the right one, and run a stack of the new mineral by hand into the tower so it fires right from the first second. The hero's bow comes out.

Night. The tower defense half. The Hollow run from the active rifts to the Hearthfire. Towers shoot whatever the belt has fed them. Units shoot or hold where you dropped them, following their target rule. The hero stands where you want his aura (towers within a short radius fire 50 percent faster), shoots, and if a belt is wrong he runs a stack of the right mineral to the tower by hand. Night ends at dawn or when the wave is dead. Belts and extractors keep running at night, so the factory never sleeps.

Losing. Monsters that reach a unit kill it. Monsters that reach the Hearthfire hit it; when its bar reaches zero the fire goes out and the run is over.

Every building has hit points and the Hollow can attack them (decided 3 Nov evening, refined the same night). Two personalities, a field on the enemy row:
- Walkers (runners, most things): take the cheapest path in time, where a wall or a building costs the seconds it takes them to break it (hp divided by their damage per second). So they go round when the detour is shorter than the breaking, and chew through when it is not. A tower beside the lane is never hit by a walker; one standing in the cheapest path is.
- Breakers (husks, golems, later others): target walls and buildings directly. They walk to the nearest wall or building on their way and smash it, which is how they open lanes for the walkers behind them.
Belts are the weakest, a tower the toughest; a broken building stays as a wreck until cleared (half refund) or rebuilt on the spot (half cost). Each kind keeps its target preference (bats go for drills, ghosts straight for the fire).

The Hearthfire mends by day (assumed, 3 Nov night, after a headless run carried 97 fire hp from night 3 into night 5 and lost there): a slow heal during daylight, enough to recover about two thirds of the bar over a full day, so a bad night still costs something the next night.

The Hearthfire is the base (decided 3 Nov evening, after the first play: "where do I put the wood?"). It is the first storehouse: anything the hero drops into it, or a belt delivers to it, joins the pile. Growing the fire is a separate, explicit purchase: a "Grow the fire" button on its panel that spends wood from the pile for the next level. So the first minute is: right click a tree, carry wood to the fire, see the pile count go up, build a drill. Nothing is ever eaten by accident.

Dawn (assumed, 3 Nov evening, raised by a headless run where the boss burned the fire out in daylight): the Hollow cannot stand sunlight. Anything of theirs still alive at dawn burns away over 5 seconds, boss included, and gives no loot. So a night can be survived by holding, not only by killing, and daylight is always safe to build in. Kingdom does the same with the Greed running home at dawn.

## 2. Resources and the belt

Nodes on the map, each finite, so the factory must creep outward; from night 3 the bats hunt drills, so a far node needs a tower, and a node on a lane needs a wall:

| Node | Gives | Where |
|---|---|---|
| Woods | wood | everywhere near the keep |
| Quarry | stone | near |
| Iron seam | iron ore | one near, better ones far |
| Coal seam | coal | mid distance |
| Copper seam | copper | mid distance |
| Lapis vein | lapis (the blue mineral, cold magic) | mid distance, always near water |
| Silver vein | silver (holy metal) | far, one or two per map |

Buildings on the belt line:

- Extractor: sits on a node, outputs the raw item onto a belt. One kind: lumber camp on woods, drill on everything else, same building with a different hat.
- Belt: straight, corner, splitter (one in, two out). Nothing else in the jam. Items visibly roll on it.
- Forge: iron ore to iron bars.
- Fletcher: wood to arrows; wood plus iron to iron arrows; wood plus coal to fire arrows (changed 3 Nov night from arrows plus coal, which needed two fletchers in a chain).
- Kiln: lapis plus coal to frost crystal.
- Pot maker: stone plus coal to fire pots; stone plus lapis to ice pots.
- Storehouse: a belt input; anything that arrives joins the one global pile. Buildings, walls and towers are bought from that pile. The storehouse is a sink: nothing ever comes back out onto a belt (settled 3 Nov night). The factory puzzle is a belt from the right node to the right tower; the hero's hands are the only bridge from the pile to a tower, and they are the emergency, not the plan. The UI warns when a tower's mineral is flowing into a storehouse while that tower stands empty.
- Barracks: a belt input; what arrives decides the unit (section 5).
- Hearthfire: a belt input and the hero's hands; whatever arrives joins the pile (it is the base storehouse). Its level is bought from the pile with the Grow button.

Dismantling refunds everything, so rebuilding the factory when a node runs dry costs only time. Rule: anything a tower eats is at most two buildings away from a node. The first map has wood, stone, iron, coal and lapis within reach of the keep, copper and silver out in the fog.

## 3. Towers, each fed by a mineral

Six towers, no crew, each with a belt input and a small hopper of about 10 shots so a belt hiccup is not instant silence. What arrives decides the shot. Nothing on the belt, nothing fires.

| Tower | Fed | Shot | Strong against | Useless against |
|---|---|---|---|---|
| Arrow tower | arrows / iron arrows / fire arrows | single target, fast, hits air | runners, bats; iron arrows pierce husk plate; fire arrows burn packs and ice elementals | husks with plain arrows (they bounce), golems, ghosts |
| Flame tower | coal / fire pots for a longer burn | short cone of fire, burns the ground | ice elementals, runner packs, ghosts (spirits burn) | fire elementals, golems |
| Frost tower | lapis / frost crystal | cold blast, slows; frost crystal freezes 2 s | fire elementals, fast packs, buys time at a wall | ice elementals |
| Tesla tower | copper / silver | lightning arc that jumps to 3 enemies, 6 with silver and it stuns | husks (metal plate conducts), bats, packs, golems | ghosts (nothing to conduct) |
| Holy tower | silver | light pulse in a circle, also mends walls near it a little | ghosts, the boss | anything alive and unarmoured, slow against packs |
| Catapult | stone / fire pots / ice pots | big slow splash, long range | golems, husks, the boss; fire pot splash burns, ice pot splash freezes | bats, anything fast |

Silver feeds both tesla and holy and there is little of it, so where the silver belt goes is a real choice.

Walls: palisade (wood, cheap, burns), stone wall (strong), gate (lets your people and belts through, closes at dusk). Walls shape the lane because a walker weighs the detour against the time to break through: a long palisade bends the lane, a short one in the way gets broken, a stone wall (400 hp) is almost always walked round. Breakers smash walls on purpose. Ghosts walk through walls, bats fly over, golems break any wall in three hits.

## 4. The Hollow

Seven enemies plus a boss. Every one has two answers and one thing that visibly does nothing (the arrow bounces with a tink).

| Enemy | Does | Dies to | Shrugs off | First night |
|---|---|---|---|---|
| Runner | fast, weak, packs | arrows, frost, flame | nothing, it is the filler | 1 |
| Bat | flies over walls, goes for extractors | arrows, tesla | catapult, frost on the ground | 2 |
| Fire elemental | sets palisades and belts on fire | frost, ice pots | flame, fire arrows | 2 |
| Armoured husk | slow, plate, hammers walls | tesla, catapult, iron arrows | plain arrows, flame | 3 |
| Ice elemental | freezes every tower within 3 m as it passes, 5 s each, once per tower | flame, fire arrows | frost | 4 |
| Ghost | walks through walls and buildings on its own road, round rock and open water, straight for the Hearthfire | holy, flame, fire arrows | arrows, catapult, tesla, walls | 6 |
| Golem | huge, breaks any wall in three hits | catapult, tesla | arrows, flame, frost | 6 |
| Rift mother (boss, nights 3 and 6) | slow, spawns a runner every 8 s while walking | catapult, holy, sustained everything | small arms | 3 |

Wave size grows about 20 percent per night from 8 runners on night 1. Everything in waves.json.

## 5. Units, Mindustry's way

A barracks has a belt input. What arrives decides the unit; each costs about 10 items and 20 seconds; the barracks keeps producing while fed and stops at the unit cap.

| Unit | Fed | Does |
|---|---|---|
| Archer | wood plus iron (iron arrows on the belt) | shoots, hits air, follows the target rule |
| Knight | iron plus stone | holds a line, soaks hits, blocks a gap in the wall |
| Pyromancer (ring 3) | coal | walking flame tower, for the expedition |

Unit cap: the Hearthfire level. Grow it from the pile (the Grow button, wood); each level gives room for 5 more units and pushes the fog back a little around the keep. So the fire is both the thing you lose and the thing you grow.

Rally flag per barracks: new units walk there. Units stand where you drop them and auto-attack. Target rule per unit and per tower, set from a small toggle: strongest (most health), closest to the Hearthfire (default), weakest. The hero can call nearby units to follow him for an expedition.

## 6. The hero

Small, always present, never the whole game.

- Walks faster than every unit. Boots upgrade later.
- Reveals fog around himself. Only he and outposts reveal.
- Hand gathering: click a tree or a rock, he walks there and swings, the item goes on his back. This is the first five minutes before any extractor exists.
- The emergency hand: walk to a storehouse, items fly one by one onto his back into a column up to 10 high; walk to a tower or the Hearthfire and they fly off the top into it with a tick. He carries up to two columns of two different things at once (said 3 Nov night), side by side on his back, 10 each; unloading takes from the column the target accepts. Backpack upgrade to 20 per column later.
- Bow and sword: one key shifts him. Bow auto-shoots like a unit; sword is short range and hits harder.
- Aura: towers within about 6 metres fire 50 percent faster. Where he stands is the night's decision.
- Dies and comes back at the Hearthfire 20 seconds later. The night goes on without him.
- Leads expeditions: calls nearby units, walks to the rift, kills the warden.

## 7. Outposts, expeditions, rifts, map

The map starts dark except the keep. Revealed stays revealed, and in the jam build revealed means fully seen (enemies included); a second layer of "explored but not watched" is not worth its code this month.

Outpost: a small storehouse that lights a circle, placed from the bar out in the revealed fog. If a rift is in that circle, you see its wave every dusk. Belts can reach it, or the hero carries. Towers and walls around it are placed the normal way, there is no special slot (simplified 3 Nov night). At night it holds with what you built there, or it falls and you rebuild it tomorrow.

Expedition (3 Nov night): the warden fights back (it attacks units and the hero within its reach, never leaves its rift), so the strike needs enough units, not just a walk. Units following the hero shoot while walking at half their rate, so a march through a pack is a running fight, not a parade.

Rift: where the Hollow come from. Each has a rift warden that never attacks the keep. Kill it with the expedition and the rift closes forever: one fewer lane. Close every rift on the map and the run is won. The jam map has two rifts.

First map by hand: the keep in the middle, two rifts far on opposite sides, wood, stone, iron, coal and lapis near, copper and silver halfway to the rifts, a lake between the keep and one rift. Mountains (asked 4 Nov): rock ridges far from the base that nothing walks through, shaped so that each rift's road to the keep passes through one gap, two gaps in all; the player defends two lanes, not a whole circle, and the ridges are where the rich nodes sit (a mine in a mountain pass is a reward and a risk). Bats fly over mountains, ghosts do not pass them. In winter the frozen lake can open a third way if the map puts water in a ridge gap. After that a generator with placement rules we tune until it feels right.

The generator (asked 4 Nov): a script that writes a map from a seed and the rules, so we can generate many and pick what we like. Terrain it knows: mountains (solid ridges, bats fly over), dense forest (solid, a wall of trees nobody walks through, different from woods you can cut), high ground (a plateau with cliff edges that are solid except at ramps; enemies marked "climbs" in content, golems and bats, cross cliffs anywhere; a wall may run along or across a cliff top, a building may not stand astride the edge; nothing with no road ever walks through rock, forest, water or a cliff, it waits), water (frozen in winter), and open ground. Rules: the keep in the middle with wood, stone, iron, coal and lapis in the start light; two rifts far apart; every rift's road to the keep passes through exactly one gap, two gaps in all, and the gaps are at least 30 m from the keep; the rich nodes near the gaps or on high ground; copper and silver far; one lake between the keep and a rift; two ruins; every node reachable on foot by the hero. Each generated map is checked by the sim (check-maps plus a headless run on both lanes) and drawn as a picture; the admin panel lists the maps so a generated one can be played at once.

## 8. Seasons

Summer is nights 1 to 3, winter nights 4 to 6. Night 3 and night 6 are boss nights. The run ends at dawn after night 6 if the Hearthfire still burns, or earlier if both rifts are closed.

| | Summer | Winter |
|---|---|---|
| Day | 2 min | 1 min 30 |
| Night | 2 min | 2 min 30 |
| Woods | regrow slowly | do not regrow |
| Lakes | water, enemies walk around | frozen, enemies walk across: a new lane opens |
| Units and hero | normal | 20 percent slower off the belts |
| Enemy mix | runners, bats, fire elementals | husks, ice elementals, ghosts, golems |
| Belts | normal | 20 percent slower |

The frozen lake is the visible season shift: the wall you built on the shore is suddenly on the wrong side.

## 9. Look

Warcraft 3 feel: chunky low poly, big heads and hands, saturated colours, thick dark outline, black fog of war, high far camera. Cast is KayKit CC0 on the shared rig (the Barbarian is the hero for now, the Knight the knight unit, Hooded Rogue the archer, Skeleton Minion the runner, Skeleton Warrior the husk, Skeleton Mage tinted blue and red the two elementals, Skeleton Rogue half transparent the ghost). Towers and factory buildings from KayKit Medieval Hexagon and City Builder packs, items on belts are coloured cubes with one icon each. Golem is three stacked rocks animated in code. The showcase and the training yard are in unity/.

## 10. Code shape, so it outlives the jam

The simulation knows nothing about the screen. It is a plain C# library (its own assembly, no UnityEngine reference) that advances by fixed ticks, runs headless for tests and bots from the command line, and is deterministic for a seed. Same shape as Keepfall at /Users/yassineboujida/workspace/personal/game/keepfall.

```
sim/        pure C#: core (tick, ids, events, seeded RNG), grid (fine invisible grid, flow field pathing), units (stats, orders, target rules, groups), combat (projectiles, damage types, status effects), buildings (towers, hoppers, walls, refiners, storehouses, barracks, Hearthfire), logistics (belts, items, splitters), economy (pile, costs), calendar (day, dusk, night, seasons), director (waves, rifts, boss), world (map, fog, nodes, ruins), ai (bot player)
content/    JSON: towers, items, recipes, enemies, units, seasons, waves, maps
unity/      scenes, models, input, the bottom bar, sound; reads sim state, sends sim commands, nothing else
tools/      headless runner, balance runner, screenshots, tests
```

Two rules: content is data not code (a new tower is a row in towers.json with its feed table), and the screen talks to the sim through two doors only, apply(command) in and state() out. A later strategy game reuses units, combat, grid and logistics untouched.

## 11. Jam scope in three rings

Ring 0, the first thing Yassine plays (asked 3 Nov evening): one tower type and its feed chain, nothing else. Woods, lumber camp, belt and splitter, fletcher (wood to arrows), storehouse, arrow tower, palisade, the Hearthfire, the hero, runners for three nights. He never sees a fake or a stub again: every link is Main with the real sim.

Ring 1, must ship (weeks 1 and 2): one map, day/dusk/night, Hearthfire, hero with hand gathering and the stack, extractor, belt (straight, corner, splitter), forge, fletcher, storehouse, the bottom bar, arrow tower and flame tower and frost tower, palisade and stone wall, runners, bats, fire and ice elementals, 6 nights with summer and winter and the frozen lake, one boss night. Complete and on theme by itself.

Ring 2, should ship (week 3): barracks with archers and knights, target rules, outposts that show waves, tesla and catapult, husks and ghosts, kiln and pot maker, one rift with a warden and the expedition to close it, the aura.

Ring 3, if time (early week 4): second rift, holy tower and silver, golem, pyromancer, generated map, backpack and boots upgrades.

Week 4 is polish, sound, itch page, README, trailer gif. Graphics and Audio are voted separately.

## 11b. Small rules settled after the review (3 Nov night, all assumed)

- A tower with several accepted items keeps one hopper per item and, for each shot, fires the item that hurts the enemy it is aiming at the most (weakness, resistance and immunity applied); content's feedPriority only breaks ties (changed 3 Nov night from a fixed order, after iron arrows kept firing at ghosts while fire arrows sat unused). So feeding a tower two ammos is a real strategy: iron plus fire on one arrow tower covers husks and ghosts. The counter shows the ammo of the last shot. Several belts may end in one building; two belts join only through a belt merge tile (5 Nov).
- Placing a building on an existing belt is refused (blocked). A wall drawn across a building skips the building's footprint and continues on the other side, so the building becomes part of the wall and the pieces hug its edges (asked 4 Nov after walls round a tower went red); a wall drawn across a belt puts a gate where it crosses. The ghost shows the pieces that will be laid, the gates in another colour, never a whole red line for one obstacle; one truly blocked piece (a belt lying along the line, water, the fog) refuses the whole line so nobody gets half a wall by surprise. A building may touch a wall or sit in a gap a wall left for it, never stand across one (the old rule refused a tower that merely touched a wall, which is what went red on 4 Nov). A splitter sends everything to its free side when the other is blocked or full, and stops when both are. A dead-end belt shows a marker in the UI.
- Buildings and belt points snap to an invisible 1 m grid; free placement in feel, gridded in fact.
- The hero and units pass gates in any phase; walls block them; enemies never pass a gate, a closed gate is a 150 hp wall to them. Units standing in the cheapest path are obstacles with the same time-cost rule as walls (a blocking knight is a 200 hp wall piece).
- The hero dies carrying: the stack goes back to the pile. Unloading into a part-full hopper fills what fits and keeps the rest; unload takes the same time per item as load.
- A building shows why it is quiet on hover: node empty, no input, output full, frozen.
- The ice elemental freezes every tower within 3 m as it passes (an aura), not only what it touches.
- When a rift is closed, the remaining rift's waves grow by half, so closing a rift is relief, not half a game.
- Ice is ground in winter: you can build on the frozen lake and what you build stays. Belts run 20 percent slower in winter.
- A night ends when the spawn list is spent and nothing of theirs is alive, or at dawn.
- No dismantle while a building is under attack (reason under_attack), so a dying tower cannot be refunded mid-fight.
- Walls are repaired by hand (said 3 Nov night): the hero carries wood to a damaged wall piece and unloads into it, each item repairing a share of its hit points (palisade: 1 wood mends 10 hp; stone wall: 1 stone mends 10 hp). Nothing else mends walls at ring 1; the holy tower's small mend comes at ring 3. So a wall that takes hits every night is a chore the hero carries, which is what the equilibrium world shows.
- The target rule "closest to the Hearthfire" is labelled "furthest along" in the UI, the tower defense word. The dusk banner says you can still build at night.
- At ring 0 the hero can hand-mine the quarry for stone, so a third arrow tower is the reward for walking.
- Each Hearthfire level also raises the day heal by a quarter and pushes the light out about 6 m, so growing it is felt from level 2.

## 11c. The equilibrium world (asked 3 Nov night)

A second map, built up from the start, for watching the machine run and for the trailer: nodes with drills pumping, belts carrying and refiners transforming, every tower kind fed and firing at monsters that never stop coming. Tuned at equilibrium: if the towers can kill about 30 monsters a minute, about 30 a minute come, so the towers are never at ease and never overwhelmed. Some walls stand on the lanes and take hits from the odd breaker without ever falling. Day and night still cycle (the light, the music, the ambience) but the monsters come day and night in this world. It opens from the admin panel ("Equilibrium world") and from `make play-equilibrium`; it is not the jam's run, it has no win or loss unless the fire goes out.

Pieces: the map carries a prebuilt list (buildings, belts, splitters, walls) the sim places at tick 0 for free, and an "endless" block (monsters per minute, the mix, breaker share) instead of nightly waves; the map sets its own ring so all six towers appear. Content sets a starting rate from the towers' real throughput and the admin panel has a slider per monster kind, in monsters per minute (0 to 120), live, so Yassine tunes the flow himself while watching; the sim's headless runner prints kills per minute and the fire's hp every minute. Per minute, not per second: at these numbers one a second is already a flood, and a minute reads as a rate a person can picture.

## 11d. On the phone (asked 3 Nov night)

The same game, the web build, played in a phone browser in landscape, reachable from anywhere (not only the laptop's wifi). Controls on touch: a virtual stick bottom left moves the hero; two round buttons bottom right (Act, which is the right click: gather, load, unload, repair, on whatever he is near or facing; and Bow or Sword). The build bar folds into one button and opens as a drawer; tapping a thing in the drawer puts its ghost at the screen centre, one finger drags it, Place and Cancel buttons confirm; a belt or wall is drawn by dragging one finger from start to end; two fingers pinch to zoom and slide to pan; a long press on a building opens its panel. The admin panel works the same with the backquote replaced by a small gear. After his first phone play (3 Nov night): one finger on empty ground slides the map and never walks the hero (the hero walks only with the stick and Act); dragging the ghost never moves the hero; iPhone Safari cannot go full screen from a page, so the door says to add the game to the home screen, from where it runs without browser bars; every bar button carries a plain display name and a one-line "what" from content (Lumber camp on trees, Mine on rocks, Arrow maker, Iron forge, Crystal kiln, Lightning tower, Light tower, Wooden wall, Take down) because the ids meant nothing to him. The web profile from limits.json applies (single thread, lower caps). Hosting: Cloudflare Pages (the account that hosts the travel page), project hollowtide, behind a simple passphrase gate page and noindex until the jam makes it public; `make web-deploy` builds and publishes; the URL goes to Yassine's phone.

## 11e. Hero mode and build mode (asked 4 Nov, after the phone play)

Two modes, never both at once. In hero mode the camera is locked on the hero and follows him; the stick, Act and the bow move him; nothing is placed. Opening the build drawer (or picking anything on the bar with a mouse) enters build mode: the camera detaches, one finger or the mouse pans, the ghost is dragged, the hero stands still and takes no order. Closing the drawer (or Escape, or placing the last thing and tapping Done) returns to hero mode and the camera glides back to him. A small "find the hero" button (F on the keyboard) re-locks at any time. A minimap (asked 4 Nov) sits bottom right: terrain, fog, buildings, belts, the hero, seen enemies, rifts and the camera's rectangle; a tap on it moves the camera there.

Rotation: every building with a side has four directions. Sides, measured by the sim on 4 Nov: a refiner takes at north and south and gives at east and west (one input jams a two-item recipe, one output lost ring 0 on every seed), a drill gives at south, towers, the storehouse, the barracks, the Hearthfire and outposts take on all four sides; a socket is the middle of a side and takes one belt. The ghost shows its input side as a green notch with an arrow going in and its output side as an orange notch with an arrow going out; a Rotate button (R) turns it a quarter. Belts, splitters, the lumber camp and mine, refiners, the storehouse, the barracks and the towers all show their sockets; the Hearthfire takes from any side.

Belt auto-connect (like drawing an arrow between two boxes in Lucidchart): tap a building that gives items, then tap a building that takes them; the game proposes the shortest belt in straight lines and right angles from the nearest free output socket to the nearest free input socket, round buildings, walls, water and other belts, drawn as a ghost with its cost; tap Place to lay it, or drag a corner to adjust, or Cancel. Drawing a belt by hand stays for anything custom. The same router the bot uses does the proposing, so what the player gets is what the bot gets.

## 11f. Feel: the things the proof did and the game lost (asked 4 Nov)

The factory proof showed items flying one by one onto the hero's back and off into a tower, a drill with a visible rhythm, a pile that grew. The real game must do at least that, everywhere:

- Hand gathering: click (or hold Act) on a tree or rock and the hero chops or mines without stopping until he is full; the axe or pick swings, chips fly, each item hops onto his back; when a column is full he raises his arms with a small "full" sign over his head and stops.
- The lumber camp saws (blade spins, a log slides through), the mine's cart rocks and dust puffs, in rhythm with the sim's output; a stalled building goes still.
- Piles: one visible pile per material around the Hearthfire (logs stacked, stones heaped, iron bars, coal, lapis, arrows in bundles), each growing in steps as the count climbs (a few tiers, say 10, 50, 200, 500), never a number only. Every item that enters the pile flies in from where it came (the hero's back, the belt end) and every item spent flies out toward the thing being built. The same for a storehouse, with smaller piles.
- Towers: the shot leaves the hopper visibly (the arrow bundle shrinks), the hopper refills item by item from the belt.

Owned by a dedicated session, shift-feel, in unity/Assets/Hollowtide/World/Feel/, on hooks shift-world exposes (building placed, item moved, hero load and unload, gather tick, stall). Nothing in Feel touches the sim.

## 11g. Settled after the journeys walk (4 Nov, all assumed)

- Night 1's wave is always shown at dusk, on every map and ring (a gift for the first night); from night 2 you need an outpost in sight of the rift, except at ring 0 where every rift stays visible.
- A tower never spends ammo on an enemy it cannot hurt: if its best ammo does nothing to the target it aims at another enemy in range it can hurt, and if there is none it holds its fire and keeps the ammo. The tink stays for the hero's own arrows and for a hit that lands while the enemy's resistance changes.
- Ring 0 has no rift warden on purpose; its only win is dawn after night 6. From ring 2 the second win exists.
- The admin panel can restart the current map at any ring (0 to 3), so every journey can be played and tested before the full game is the default.
- A belt started within one grid step of a fork's point counts as that fork's output.
- Night 1 at ring 0 is spawned over the whole first minute so at least one tower fires before it is over.

## 12. Still open and deferred

- The real name. Hollowtide is a placeholder and the folder follows the name.
- Exact day and night numbers: only playtests settle them.
- Tower levels and improvements (deferred to after ring 1, 3 Nov). My suggestion when we get there: levels are paid in materials from the pile so there is one economy, and improvements are the ruin rewards (a ruin offers a pick of two, Satisfactory's alternate recipes), so exploring is the only way to get them and no second currency is needed.
- The real hero model and the generated models on a dummy.
- A true tile grid for belts: no longer deferred. Decided 5 Nov as "one tile for everything built" (decisions log, 5 Nov), in progress.
- Hearthfire growth now that wood is ammo: open. In bot runs the fire never grows. Options: grow on stone (my pick, it is already the improvement material), a much cheaper first step, or growing is a deliberate sacrifice of ammo.
