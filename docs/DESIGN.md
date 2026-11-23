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
- Belts never mix: a belt cannot be laid along another belt (refused, the router goes round); a belt merge is the only way to bring two lines together (side joins removed 5 Nov, see below). Since 7 Nov a belt may pass straight over another on a bridge tile, the two never touch (see the decisions log).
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
- Family slots on the build bar (Yassine, 6 Nov 21:20, build 8): things that are the same thing at another strength, walls and towers, share one slot; a press on the slot opens a small list going up with every variant, the unlocked ones live and the locked ones grey with the level that opens them, so the bar stays short as the game grows. Shape, ui's default, Yassine can overturn: the slot shows the variant last used (the best unlocked one at first) with its own cost, one tap places it, a tap on the small arrow on the slot or a hold opens the list, a pick closes it; the family key (V walls, 1 towers) cycles the unlocked variants; Gate stays its own slot since it is a different thing, belts stay three slots since fork and merge are not strengths of a belt. Families now: Walls (wooden, plank, stone), Towers (arrow and the rest as they come).
- Repair tool (Yassine, 6 Nov 21:30, answer A): a Repair tool in the Tools group next to Take down; a click on a damaged wall mends it whole at once, paying the wall's own material from the pile (planks for a plank wall, at the wall's mend rate, rounded up); not enough in the pile, a refusal with the need words. The hero's hand mend stays for the wall far from any pile. Holding the tool and sweeping mends every wall passed.
- Forests grow as areas (Yassine, 6 Nov 21:30, on the stump pick): a cut tree is free ground, but the forest must grow back nearby. A grove is the trees placed together on the map (one id prefix), its most is how many it had at the start; a standing bare tree regrows its wood as today; a stump that gets covered by a belt or a building, or a tree taken down, is gone, and the grove then sprouts a new tree on a free tile touching one of its standing trees at its regrow pace (one new tree per tree's worth of regrowth time), never above its most; a grove with no tree left is gone for good. So you can clear a lane through a wood and the wood spreads back from its edge, not under what you built. (First shape, circles per grove with a map list, measured by content at 393 areas on the first map and dropped the same hour.)
- Take down works on trees (Yassine, 6 Nov 21:30): a tree can be removed with Take down like anything else; it gives no wood (wood comes from the camp or the hero's chopping) and costs nothing; its grove may sprout another later. Holding Take down and sweeping removes everything passed over (belts, walls, trees, buildings alike) until the button or key is released.
- Belt hum: B1, rolling but slow (Yassine, 6 Nov 21:30, from https://hollowtide-docs.pages.dev/sound/towers). The tower level T is still open.
- Music, more of it and Zelda like (Yassine, 6 Nov 20:30, build 8: "I'm tired, I want zelda like sounds"): the one loop wears thin; sound finds free tracks in that feel (adventure orchestral, ocarina or flute lead, harp, a hopeful day theme and a tense melodic night theme) and puts them on a pick page; Yassine picks, then they rotate by day and night.
- The build bar is seven group buttons (Yassine, 7 Nov morning: "click on one style, for example transport, and all the related ones appear, so the menu takes way less space, and we clearly see in gray what is missing"): the bar shows only the groups it already has (Belts, Gather, Refine, Store, Towers, Walls, Tools), one button each; clicking a group opens its members in a row going up, every member of that group from content, locked ones grey with "Level N", unlocked ones placeable; clicking another group swaps the row, clicking the open group or placing closes it; the group button shows the last member used. This replaces the family slots of 6 Nov (walls on V, towers on 1): the keys 1 to 7 now pick a group and a second press steps through its unlocked members. Repair and Take down stay in Tools.
- Building happens around the hero, in a wide circle (Yassine, 7 Nov morning: "all construction must be around the hero, although very wide zone", like the ship in Mindustry building from a distance, "in medieval terms, some magic maybe"): the hero carries an ember of the Hearthfire and everything is built or taken down inside its glow, the build circle, radius 20 tiles around him (assumed, admin slider); an outpost carries an ember too, so its sight circle is also a build circle. A ghost outside every circle is red with "Too far" and cannot be placed; a belt or wall drawn across the edge places only the pieces inside. The circle is drawn faintly while a tool is in hand, like a tower's range. No builder units, no walking workers: the frame rises by itself, sparks and hammer sounds with no hands, which is the magic. Nothing else changes: the Hearthfire, the storehouse and the pile stay where they are.
- Building and taking down take time (Yassine, 7 Nov morning: "it takes time to build things and to destroy them even"): a placed thing is first a frame (grey, scaffold look) that becomes the real thing after its build time; the price is paid at placement as today; the frame blocks like the finished thing, does nothing, and has a tenth of the hit points. Build seconds in content per row (assumed: belt piece 0.5, fork and merge 1, wall piece 1, gate 2, storehouse and unloader 3, every tower 4, every maker 4, barracks 5, outpost 6); a frame keeps rising after the hero walks away, the ember was lit. Take down takes half the build time, the thing stays working until it is gone, the refund comes at the end, and clicking it again cancels. A tree cut by Take down takes 1 second. Repair stays instant. Sim owns the clock (events BuildStarted, BuildDone, TakeDownStarted, TakeDownDone), the world draws the frame and a rising bar, the bar hint shows "Builds in 4 s".
- A group row shows the next level only (Yassine, 7 Nov midday): the members of the levels already unlocked are clear, the members of the very next level are grey with "Level N", and everything further away is hidden. Keep level 1: level 2 in grey and nothing else; keep level 2: levels 1 and 2 clear, level 3 grey, 4 and 5 absent. Same on the phone drawer.
- Music round one rejected (Yassine, 7 Nov midday: "I don't like any of the music"); the three tower sound levels sounded the same to him. Sound does a second round with a tighter brief and proves the tower files differ.
- Belts cross on a bridge (Yassine, 7 Nov afternoon: "a belt that passes above another one so we can cross, a junction kind of", "when we drag and get the ghost, it should automatically do that", "that bridge cost a different thing than the belt, a little higher"): a bridge is one belt tile that rides over another belt on two wooden posts, a short footbridge; the belt below runs under it untouched, the two never mix. Never a hand tool: while a belt is dragged, every tile where the line crosses a standing belt straight across (the two at right angles, both straight at that tile) becomes a bridge tile by itself, shown in its own colour in the ghost with its price in the hint. The new belt always goes over, the standing one stays below. A bridge costs 2 wood a tile against half a wood for a belt tile (assumed, content tunes), builds in 1 s, 60 hp, burns like a belt, level 1 so it is in the First Night. The router counts a crossing as four belt tiles, so it walks round a belt when the detour is shorter than that and bridges when it is longer or there is no way round. Refused, red "Cannot cross here": a crossing at a bend of either belt, a belt dragged along another belt (today's rule stays), a bridge over a fork, a merge or a building, a bridge over a bridge. A belt may run across two touching belts: two bridge tiles in a row, three at most. Take down on a crossed tile takes the bridge first, the belt below on the second click; a belt taken down from under a bridge leaves the bridge standing as a plain raised belt. The sim keeps the two pieces on one tile, the frame rules apply to the bridge like any belt tile.
- The belts decide a building's sides, not the building (Yassine, 7 Nov afternoon, build 11: "I don't like that a building like the sawmill has pre-defined in and out, it breaks a lot of nice streamline things, the sawmill always has to be in a 90 degree shape"): a building has no fixed input or output sides any more. A belt whose last tile points into the building is an input, on any side; a belt whose first tile points away from the building is an output, on any side; a belt lying alongside does nothing. Several outputs share fairly (round robin, like the merge); several inputs all feed in. So wood can come in from the west and planks go out east in a straight line, or in from the south and out north, as the layout wants. Applies to every building that takes or gives: sawmill, mason, forge, kiln, pot maker, combiner, lumber camp, mine, unloader, barracks (and towers and stores already took from every side). Rotation no longer changes what a building does, only how its model faces, so R while placing stays for the look and the Edit mode keeps it. The belt fork and the belt merge keep their fixed shapes, they are belt pieces whose shape is the point. The socket arrows (3 Nov) go: the ghost and the hover show arrows on the belts that actually connect instead, red for a belt bringing in, blue for a belt taking away, and a belt end dragged to any side of the building snaps to it. The sides lists in content/buildings.json stop meaning anything; content removes them or marks them as the look's default facing.
- Days last 3 minutes (Yassine, 7 Nov afternoon, build 11: "make the days last longer, 3 min"): daySeconds goes from 120 to 180 in content/seasons.json; dusk and night stay 30 s and 2 minutes. Winter still scales the day by 0.75, so a winter day is 135 s.
- Belts drawn at half a mesh, a try (Yassine, 7 Nov afternoon, build 11: "now that everything works with full belt, make them half a mesh now, to try out"): the belt tile is drawn 0.45 m wide instead of 0.9 m, forks and merges as 0.5 m squares on the line, items scaled to fit; the sim grid does not move, a belt still takes its 1 m tile. My reading of "half a mesh" is the look, not the grid; he judges on a picture before a build and can send it back.
- Building lights, proposed (Yassine, 7 Nov afternoon: "we should see something at the top of a refiner that is not functioning properly, red if they cannot collect or nothing is coming in, yellow or orange if not ideal but works, green if all good, small but meaningful"): a small lantern on the roof of every working building, green at full pace, amber under half pace or about to run out, red when stopped for 3 s (blinking), built on the sim's stall reasons plus a 10 second work counter, hover says why, a red count in the top bar. Decided 7 Nov ("Go for the light"), with the page picks: an oil lantern on a pole on the roof, green dim and always on, amber steady, red blinking once a second, a storehouse with no belt is amber, hover says why in words, a red badge in the top bar counts the stopped buildings and a click jumps to the next one. Proposal page docs/building-lights.html.
- Buildings are open machines, readable from four sides (Yassine, 7 Nov late afternoon: "once you see it you know what it does", "the one that cuts wood into planks should be a table with the big thing that cuts, when something comes in it turns fast and the wood goes through it, wood should be 3 trunks packed together, and it goes out as planks", "I don't want it to be covered, from 4 directions you fully understand what it does", "minimalist but you get directly what they do and they follow the theme"): no roofs, no walls, no boxes on the makers; each is an open wooden bench or frame with one visible working part and the raw material going in on one belt and the product out on another, visibly different. The sawmill is a long table with a big circular blade that spins fast while a bundle is going through, slow or still otherwise. The wood item is a bundle of three short trunks tied with rope. Everything in one wood theme, picked from the sheets at docs/belt-themes.html; the buildings follow the belt theme. Open machine sheets O1 to O6 drawn for his choices.
- Open machine picks (Yassine, 7 Nov evening, on the O sheets): refiners as open benches accepted, with the combiner shown taking stone and planks straight in, there is no arrowhead item. The sawmill is the saw table (O2 A) with an animation: the trunk bundle rides the belt onto the table, the blade spins, the bundle is cut in two as it passes and leaves the far end as a plank bundle. The belt is the slat tread (O3 A) with the two end rollers made small, drawn in several wood textures to choose from. Gathering and storing accepted. Towers accepted with the frost tower's blue crystal at the top of its frame, and the gate is a thing that opens and closes with an animation. Items accepted minus the loose arrowheads. The look must be toony and merge with the existing KayKit characters, monsters and buildings, so the next sheets are drawn against the KayKit sheets as reference.
- Four undead bosses (Yassine, 7 Nov evening, on the sheet docs/art/belt-themes/B1.png: "I like all of them, add them in the game"): a bone dragon (four legged, no wings), a bone hound (giant skeletal wolf), a skull colossus (a tower of skulls on four long bone legs) and a rift ox (giant skeletal ox pulling a cart of skulls), all bone white with glowing blue eyes in the KayKit palette. No models or animations exist yet: content looks for free rigged animated bases (Quaternius packs, CC0) for the dragon and the hound, the colossus and the ox are Blender builds animated in code like the golem. Rules decided 7 Nov evening ("Ok for bosses" to my four lines), lives counted in runner lives (a runner has 30 hp): the bone hound on night 3, fast, 15 lives, hunts the hero and the units before buildings, leaps a wooden wall; the rift ox on night 5, slow, 40 lives, rams gates and walls for triple damage, its cart drops 5 runners when it dies; the bone dragon on night 7, 60 lives, a blue breath that freezes one belt run for 10 seconds (the shift theme on screen); the skull colossus on night 9, 120 lives, stomps one building flat every 8 seconds, only towers hurt it. Each boss comes through the boss slot waves.json already has (bossRift), replacing the rift mother on nights 3 and 6; waves.json needs rows to night 9. Sounds picked 7 Nov evening from docs/sound/bosses.html: S2 (wood crash and bone rattle) for the colossus smash, B4 (freeze spell with ice cracks) for the dragon breath, H3 (round thump) for the hound landing, roars my picks R1 to R4, one per boss.
- The grid is halved (Yassine, 7 Nov night: "I like the belt to be thinner so it grants double the space to build, otherwise the belts are huge and taking a lot of space and it looks bad, it is mainly for aesthetics", then "Go"): a tile becomes one metre, half of today's two, so a map keeps its real size and holds four times the tiles. Belts stay one tile wide, so they look as thin as the half mesh try and pack twice as dense; buildings take several small tiles and the free sides rule lands on every edge tile. Sizes in new tiles: 1 by 1 belt, junction, bridge, wall piece, the gate 3 long along the wall line; 2 by 2 lumber camp, mine, unloader, arrow, flame, frost, tesla and holy towers; 3 by 3 sawmill, mason, forge, kiln, combiner, pot maker, barracks, catapult, the working part in the middle and the belt mouth drawn mid side; 4 by 4 the core (same real size) and the storehouse ("storage 4x4 and expensive": 80 wood instead of 20, hit points up to match). A belt tile costs half (same wood per metre). Speeds and ranges keep their real size on the ground (numbers in tiles double) except the hero, who moves twice as fast as today ("make the hero way faster, like 2x"). Hand maps and the generator are redone at the new grid, replays retaken, the oak makers rebuilt at three metres. Estimated four days across sim, content, world and ui, started 8 Nov.
- Every tower plays a full firing loop (Yassine, 7 Nov night: "a complete animation looking pro for every little thing, the reload phase, prepare and shoot, pegged to the speed of attack so the whole loop goes, and that for every tower"): each shot is a loop of four phases paced by the tower's own attack time from content, so a fast tower cycles fast and a slow one slow: load (the projectile appears and is set in place), draw (the mechanism tenses), shoot (release, the projectile leaves from the muzzle, not from the tower's centre, and the mechanism snaps), recover (back to rest). Arrow tower: a bolt is laid on the bow, the cord is pulled back with the bolt, the cord snaps forward and the bolt flies, the cord returns, the next bolt is laid. Catapult: the arm winds down, a stone is set in the spoon, the arm throws, the stone flies, the arm comes back. Flame tower: a fireball forms and grows over the brazier as the bellows press, then it is thrown. Frost tower: the crystal charges and brightens, a shard flies from its tip. Tesla tower: the coil sparks build, then the bolt. Holy tower: light gathers at the top, then the beam. The sim's shot timing is the truth; the world times the phases from the last shot and the attack interval. Content models every moving part as a named node (cord, bolt, stone, ball, shard), including the tesla and holy towers in oak.
- Moving parts obey their physics (Yassine, 7 Nov night, on build 14: "the bow shoots weirdly, the rope stays straight and magically translates, it should form a triangle when loaded and go straight once it has shot, and the rope should not move away from where it is attached to the bow, the physics should be respected, and that for everything, it is supposed to be evident"): a law for every animated part, in the model and in the code that moves it. A part only moves the way its joint allows: a thing on an axle turns about that axle, a thing on a hinge swings about the hinge, a cord stays tied at both ends and bends in the middle, a wheel turns as far as it rolled, a thrown thing leaves at the moment and from the point where the arm lets it go, a flame grows where it burns, nothing slides through or away from what holds it. The bow: the cord is two halves tied at the bow tips that meet at a nock; drawing moves the nock back so the cord makes a V and the limbs bend a little; the shot snaps the nock forward and the cord is straight again; the bolt rides the nock. Content builds every part so its pivot is its real joint and names the anchors; world moves only the joint; both check a part by asking "what holds it, and could it move like this if it were real". Content renders rest, drawn and shot of every mechanism before handing it over.
- The wood theme is golden oak (Yassine, 7 Nov evening, sheet T2 at docs/art/belt-themes/T2.png: "Golden oak!"): warm golden oak planks, round darker wooden pegs at the joints, slats a little lighter than the frame, flat KayKit colours, no outlines. Every belt piece, the open machines, the storehouse rack and the wooden towers follow it; the core plinth stays stone. Built as glb models by script in Blender (content), swapped in by world.
- Fork and merge read as a router and a merger, with arrows (Yassine, 7 Nov evening, on the oak page: "fork and merge should look like a router and a merger kind of, not sure how but make it work, and also indicate with arrows"): the fork has a visible switching part in the middle and arrow marks on each out, the merge narrows three arms into one out with arrows pointing in, every belt tile carries a small direction mark. Proof pictures of the oak pieces come from the game itself ("use the game engine to attach things"), not from the browser page, so world swaps the models in first.
- One junction instead of fork and merge (Yassine, 7 Nov evening: "the fork and merge should just be one thing and they can connect on the 4 sides, base yourself on what already exists"): the fork and the merge are replaced by a single one tile piece, the junction, that follows the same rule as buildings since 7 Nov: a belt pointing into it on any of its four sides feeds it, a belt leading away on any side takes from it, several outputs share round robin, so one in and two out is a fork, three in and one out is a merge, two and two is both. Built on the existing merge (a one tile building with free sides and round robin outputs); the fork piece in the belt chain is no longer placeable. One model, the router plate with four arms, a paddle that swings toward the out it feeds, and arrow marks that show in or out per connected side. Bar shows Junction where Fork and Merge were.

Assumed by me, to tune: every number below, and the exact tower and enemy lists (Yassine asked for cliche and obvious; the lists are my pick of cliche).

Researched: Game Off 2026 page; the SoundDrout Mindustry video; Kingdom Two Crowns; advancenine production method (research/advancenine/LEARNINGS.md); Tower Factory feel (research/real-civil-engineer/FEEL.md).

## 1. One day, start to end

A day is one round. Jam default: 3 minutes of day (2 until 7 Nov), 30 seconds of dusk, 2 minutes of night.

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

### Big enemies keep their body on land (8 Nov 2026)

Feel's first picture of the skull colossus in the game had two metres of its body over the lake: enemies find their path as a single point, so a boss four tiles wide could stand with its centre on the shore and its legs in the water. Decided: an enemy wider than one tile paths only through cells where every cell within half its size is walkable ground (water and trees block, walls and buildings are still things to hit). If no such path exists it falls back to the point path, so a boss is never stuck. Sim owns it; world keeps drawing the boss exactly where the sim puts it.

### A hit flash never hides a boss (8 Nov 2026)

The first in game pictures of the ox, the hound and the dragon came out pure white. The cause was the hit flash: every arrow made the boss white (three times its colour) for a tenth of a second, and two towers each hitting every 0.22 s kept the boss white for most of a fight. The models Yassine approved were never on screen. Decided: a boss flashes at 1.5 times its colour for 0.06 s and at most once every 0.4 s. A hit still reads, feel's puffs carry the rest, and the boss keeps its look.

### Each boss breaks a basic base its own way; better materials hold it (8 Nov 2026, Yassine)

Yassine's rule: thrown at a basic defence (wooden palisade, two arrow towers with wood arrows) every boss must get through and wreck the base, the colossus fast, the others slower. Thrown at a late defence (stone walls, frost, tesla or holy towers, better arrows) the base should hold or the boss should take far longer. Each boss has one special that does the breaking, and the sim proves both ends with a boss bench. This replaces the 7 Nov "breath freezes a belt" rule.

- Every boss hits wide: one blow lands on every wall piece or building under its own width (its size in tiles), not one piece.
- Bone hound (night 3): fast, leaps wooden walls, never stops for towers; it goes for units and the core, so towers get few shots. The basic base falls to it quickly.
- Rift ox (night 5): charges. With a wall in line within a few tiles it runs at double speed and the charge destroys a wooden wall piece outright; a stone piece survives heavily damaged. Short recovery, then it charges again.
- Bone dragon (night 7): breathes fire in a cone. Wooden things it touches (walls, towers, buildings, belts) catch fire and burn for seconds, taking damage per second until a wooden wall dies in a few seconds; stone barely burns. Flames show on burning things. The frost tower does heavy extra damage to the dragon. Its breath is the pack's attack clip.
- Skull colossus (night 9): bigger than the round two model. Every 8 s it crushes the ground: every unit within its reach dies, walls and towers in reach take heavy damage, wood destroyed and stone left at about half.
- Numbers belong to content's enemies.json and the sim's boss bench, which runs each boss against both defences headless and reports time to the core broken or the boss dead. Targets: basic base broken by the colossus in about a minute, by the others within two; late base holds every boss or stretches the fight three times over.

### Boss breaks sound picks (8 Nov 2026, Yassine)

From https://hollowtide-docs.pages.dev/sound/boss-breaks: dragon fire breath D1, wood burning F3, burnt thing falls C3, ox charge hoof thunder O2, ox bursts a wall W2, bigger colossus crush S1. Burning plays once per thing catching fire plus a quiet 3D loop near burning things, like the belt hum. The belt freeze sound goes with the rule.

### Play notes on the first boss build (8 Nov 2026, Yassine)

Seen in the 10:57 Mac build: the dragon slides instead of walking and never attacks; its breath is a mess that reads as nothing; the ox strikes with its back legs, which is no front attack. Decided: the ox's normal melee is the headbutt, horns visibly hitting the piece; its special is the charge, and a charge is a run up: the ox backs off a few tiles, then runs fast and hits. The dragon walks with its walk clip, turns to face what it breathes on, and the breath is a proper fire cone seen mid breath at full length. Rule for every boss from now on: nothing reaches Yassine's build until the coordinator has seen pictures of the boss walking (feet moving across frames, no slide), its melee landing on the thing it hits, and its special at full effect, from the side.

### A building placed over belts takes their place (8 Nov 2026, Yassine)

A sawmill or any other building can be placed on top of belt pieces: the pieces under its footprint are removed, their wood refunded in full, and the belts that ran into the footprint from outside now feed the building and carry on from it exactly as if they had been laid after it. The ghost shows the footprint as valid over belts and says how many pieces it replaces. Nothing else under a footprint changes: walls, buildings, trees and rocks still block.

### Take down is X (8 Nov 2026, Yassine)

Removing something is on X. Backspace keeps working as a second key. The hero's Let go, which had X, moves to V; the hero panel button says so.

### The sawmill must cut, not hammer (8 Nov 2026, Yassine)

His screenshot of the 10:57 build: a hammer hits on the sawmill, the log bundle pops onto the far side of the table and nothing is cut. This breaks the 7 Nov pick (sawmill O2 A). Restated: a maker shows its item going through it. On the sawmill the bundle rides in from the input belt along the belt line, the blade spins up, the bundle passes through the blade and splits in two, the halves ride on and leave as planks, all timed between the sim's item arrived and item produced so nothing pops. No hammer on anything that is not struck. The other makers follow the same principle, each by its own mechanism.

### Raw wood builds only level 1 (8 Nov 2026, Yassine)

Wood and the sawmill are easy now, so every building of level 2 and above costs planks, not wood. Raw wood stays the price of level 1 things only (belts, lumber camp, sawmill, wooden wall, the first tower, whatever else is level 1 in buildings.json). Content converts each level 2 and up wood cost to planks at about half the number (two wood make one plank), rounded to a round figure, and keeps the other materials as they are. The bot plan and the baselines follow.

### A stone upgraded building looks like stone (8 Nov 2026, Yassine)

A tower or building upgraded with blocks still looks like golden oak. Every building that has a stone upgrade gets its own stone look in the same toon family: stone base, piers and bands, the oak kept where wood makes sense (the roof, the machine itself), so that from above you tell a stoned tower from a wooden one at a glance. Content draws the options first (a sheet per family: towers, makers, walls), Yassine picks, then Blender.

### Walls upgrade in place (8 Nov 2026, Yassine)

A wall is upgraded, not torn down: dragging the plank wall or the stone wall tool over an existing lower wall turns those pieces into the higher wall in place, at the higher wall's own price per piece, keeping the line, the gate and whatever is mending. A piece already of that material or higher is skipped and the ghost says so. Same for towers later if he asks; today their stone upgrade is the block bill they already have.

### The gate matches its wall (8 Nov 2026, Yassine)

A gate placed in a plank wall is a plank gate, in a stone wall a stone gate: the same resistance as the wall (a 3 m gate has the lives of three wall pieces of its material), its cost and mend material as that wall's pieces, and a matching look (content builds gate_plank and gate_stone beside the oak gate). When a wall upgrades in place, its gate upgrades with it.

### Big bosses trample trees (8 Nov 2026, after Yassine's picture of a stuck colossus)

His night 4 picture: the size 6 colossus stood still on the north road of Mountain hold, where the cliff and the forest leave no six tile wide way. A boss must never stand stuck. Decided: a walker of size 4 or more treads trees down, the tree is removed where its body passes (world drops it with a puff, no wood), so for it only rock, water and the map edge block the wide road; and whenever the wide road still has no way, the walker takes the point road at once rather than waiting.

### Night sounds (8 Nov 2026, Yassine)

No music at night. The bed is B1 soft wind, and in winter B4 winter wind. Over it, sparse night sounds, one every 20 s or so in all: owl, a distant howl, creaks, crickets (not in winter), fire pops. Picked from https://hollowtide-docs.pages.dev/sound/night

### The stone picks (8 Nov 2026, Yassine, from https://hollowtide-docs.pages.dev/belt-themes)

Round five decided. Arrow tower S1: D, stone body (the lower body a solid stone tower, only the top deck and the bow in oak). Flame tower S2: D, stone body. Frost tower S2: no open frame around the crystal any more. Lightning and light towers S3: D, stone body. Catapult S4: redrawn as the arrow tower (an open oak platform on four poles) with the catapult on top instead of the bow; its stone version is B, stone piers. Makers and storehouse S5: row A, the deck becomes cut stone flagstones, oak rails kept, machine unchanged. Walls S6: plank wall and plank gate as drawn; stone wall B, blocks with merlons like a small castle wall, the stone gate two stone pillars with an oak bar.

### Flame and frost towers are Sauron towers (8 Nov 2026, Yassine)

His words: "See the eye of Sauron in Lord of the Rings, I want a flame and frost tower like that where the eye is replaced by a ball of fire or ball of frost." So both towers are a tall slim spire ending in two prongs that cradle a floating ball: a ball of fire on the flame tower, a ball of frost on the frost tower. The ball is the working part (the fire lights, the frost glows). Stone version: the spire in cut stone. Content draws the spire first (a sheet with two or three spire shapes, wood and stone side by side) for his pick, then Blender.

### Walls stand higher (8 Nov 2026, Yassine)

Walls are waist high today. Every wall (wood, plank, stone) and its gate stands higher, a little lower than a tower, so a defended base reads as walled from above. The camera must still see over them into the base; content checks that against the 60 degree camera before committing the models.

### The building light flies a banner (8 Nov 2026, Yassine, playing the 12:38 build)

The lanterns work but he cannot read them at a glance: "I need them to be more obvious. On the top right of it, higher, and showing a banner, not just a small flag." So every working building gets a tall pole at its top right corner, rising well above the roof, flying a long cloth banner in the status colour (green, amber, red), big enough to read from the normal camera height; the lantern can stay at the pole's top. Same meanings, same blink on red, same hover words.

### Makers take in at the back and give out at the front (8 Nov 2026, Yassine)

The sawmill's blade can only face one way, so an item fed from the side cannot be seen cut in two. His call: "force the sawmill to have an in and out straight so we know once we place it. Same for all the others." So every maker (sawmill, mason, forge, kiln, pot maker, combiner) has one axis: belts come in only on its back side and leave only on its front side, straight through the machine; the player turns it with R before placing and the ghost's red in arrow and blue out arrow show the axis. The model is built along that axis so the item visibly goes in, through the working part and out. Towers, the storehouse, the barracks, the unloader and the core keep taking from any side.


### Build sounds picked (8 Nov 2026, Yassine, from https://hollowtide-docs.pages.dev/sound/build-sounds.html)

U1 three hammer taps for a wall going wood to plank, V1 heavy block for plank to stone, B3 rattle and ting for the belt refund (once per building, not per belt piece), H1 stone knock and X2 crack and rubble for a stone building hit and broken (wood and plank keep today's sounds), C1 thump and whoosh for the catapult, F1 double flap when a banner light changes colour, P2 latch for pause (take 1) and unpause (take 2). All CC0 from packs already in CREDITS.md.

### Zone hits for the ox and the dragon (8 Nov 2026, Yassine, from https://hollowtide-docs.pages.dev/bosses)

The rift ox charge throws back every unit standing in its line. The bone dragon's breath burns units caught in the cone, 10 a second for 3 s, the first fire that touches units. The bone hound stays a single target hunter, the skull colossus crush was already the zone.

### Pause menu, end screen, how-to-play card, itch page (8 Nov 2026, Yassine)

Ui builds a pause menu with music and effects sliders and Restart, and an end screen for a won or lost run. Content writes a one screen how-to-play card (pictures first) and updates the itch.io page with today's looks.

### The combiner takes planks (8 Nov 2026, Yassine, playing the 14:51 build)

Every combiner recipe takes one plank, not wood: plank and stone make a stone arrow, plank and iron make two iron arrows, plank and coal make a fire arrow. A combiner is fed from a sawmill, so arrows cost a refining step like everything else built after the first day.

### A big boss is never stuck, and stone does not burn (8 Nov 2026, Yassine, playing the 14:51 build)

The skull colossus got stuck a second time after tree trampling. Rule: a big boss always has a way. It paths one tile wide and tramples every node it walks over; when no path exists it walks the straight line to the core and attacks whatever building or wall stands in the way; a boss that has not moved for 3 s takes the nearest building toward the core as its target. Proven by a sweep on every map.

The dragon's breath does no burning tick to a stone building: stone does not catch fire, it takes only the direct hit. Wood and plank burn as before.

### Box select and act on the group (8 Nov 2026, Yassine)

A left drag with nothing in hand draws a box; every building and unit inside is selected. The panel shows the selection grouped by type with counts; a click on a group keeps only that group; Upgrade to stone, Repair, Take down, call and move act on the whole selection, with the total bill shown first. First use: repair every wall in one go.

### The second wave of content (8 Nov 2026 evening, Yassine's ask, shift-game-design's picks, in progress)

Yassine asked for flying enemies with a tower that kills them, swimming enemies with a turret in the water, units he can build (slow, one building, belts feed it), a tech tree, archer-like enemies with a counter, the storehouse paid in planks, and more SHIFT. Much of it exists in rings 1 and 2 which no map opens yet (bats fly, the barracks makes an archer, a knight or a pyromancer every 20 s from belt-fed materials, the flame, frost, tesla and catapult towers, husks and ghosts). So the first move is to open the rings on Mountain hold, then add what is missing:

- Air: the bat stays the swarm flyer (ring 1). New flyer "carrion kite" (ring 2): 90 health, flies over walls, dives on belts and makers and tears items off them. New tower "ballista mast" (ring 1, level 3): a tall mast with a crow's nest and a swivel ballista, hits only flyers, range 20, bolts of 25 at one per 1.5 s, fed planks (1 plank is 5 bolts) or iron (iron bolts, 40, pierce two flyers in a line). Existing towers keep their small hits on flyers.
- Water: lakes and rivers become a road for two swimmers. "Mire eel" (ring 1): 60 health, swims only, fast, leaves the water at the shore nearest the core and bites the first building it meets. "Drowned" (ring 2): 140 health, walks and swims, slow, ignores palisades by wading round them. New tower "harpoon pier" (ring 1, level 3): built on a shore tile, half on land half on water, fires harpoons along the surface at swimmers, range 16, 30 per harpoon at one per 2 s, fed iron; fed fire pots it launches a floating powder barrel that skims the water and bursts (the torpedo), 40 in a 3 m splash.
- Units: the barracks as designed, capped at one per map; the hopper takes belts so the queue runs itself at one unit per 20 s. Materials as in buildings.json (archer wood and iron, knight iron and stone, pyromancer coal).
- Ranged enemies: "bone archer" (ring 1): 40 health, stops 10 m from a wall and shoots arrows over it at towers and makers; its counter is a knight charge or a catapult rock (splash). "Shield husk" (ring 2): 200 health, a shield that stops arrows and bolts from the front; its counter is fire (flame tower, fire arrows, pyromancer) or lightning.
- Storehouse costs planks, not wood.
- Tech tree: the Hearthfire level opens things today (a ladder). Proposal: each Hearthfire level also gives one ember to spend on a three branch tree: Archery (ballista mast, iron arrows, archers), Masonry (stone walls, catapult, knights), Alchemy (fire pots, flame tower, torpedo barrels). Needs Yassine's yes before anyone builds it.
- SHIFT: (a) in winter the lake freezes: swimmers walk on it, the harpoon pier is silent, your units cross it too; (b) at dusk every belt can be told to shift direction so a line that fed the storehouse by day feeds the towers by night; (c) units work two shifts: by day they carry items like the hero, at night they fight. Picks pending.

### Touching junctions link (8 Nov 2026 evening, after Yassine's "2 junctions in a row seems to be a problem")

Two junctions on neighbouring tiles link like a belt tile between them: the first gives into the second, the second takes from the first, any pairing of fork and merge. Until now they deliberately never linked (7 Nov code), so items stopped at the first.

### Yassine's evening picks (8 Nov 2026)

- **Tech tree, yes, as improvements**: technologies that improve the towers, the hero, the output of buildings, how fast trees come back. Design below ("The ember tree").
- **SHIFT**: the lake freezing in winter is in. Belts shifting direction at dusk and units working two shifts are out. More SHIFT ideas are proposed below.
- **Building light**: a maker whose input arrives slower than it can eat shows steady amber the whole time, never flicking green to amber or red for a few seconds. The light changes only when the new judgement has held for 5 s; red means nothing has arrived for 15 s.
- **Flame and frost spires**: the flame tower is the red brute, thick, the stepped three tier spire (S7 row 2); the frost tower is blue, slender, more detailed, the twisted columns spire (S7 row 3), feminine against the brute.
- **Night 1 on maps with several rifts**: the wave count is the total, spread across the rifts, not per rift. Mountain hold has one rift and keeps its 32.
- **Sound pages**: he picked B2 (low spring) for the ballista, H1 (whoosh and chain) for the harpoon, R1 (wood burst) for the barrel, K0 (screech) for the kite, and stopped: the rest of the rows made no sense without seeing the moment. From now on a sound choice page shows the move with the sound: a click plays a short clip of the game moment (the unit taking the hit, the tower shooting) together with the card's sound. Rows S, E, W, A, D, U come back that way.

### The ember tree (8 Nov 2026 evening, shift-game-design's design for Yassine's yes)

Each Hearthfire level from level 2 gives one ember. An ember buys one technology; each column opens top to bottom. Twelve technologies in three columns:
- Towers: Sharp arrows (arrows and bolts hit 25 percent harder), Long sight (every tower sees 2 m further), Fast cranks (every tower reloads 20 percent faster), Twin bolts (the ballista mast fires two bolts a shot).
- Hero: Big pack (carries 15 instead of 10), Quick boots (walks 25 percent faster), Hunter's bow (the hero's bow hits twice as hard), Second wind (comes back from death twice as fast).
- Works: Sharp saws (refiners work 20 percent faster), Deep picks (mines dig 25 percent faster), Green shoots (trees grow back twice as fast), Quick belts (belts run 25 percent faster).
Content holds them in content/tech.json (id, column, tier, name, one line, effect key and amount); the sim keeps the bought set in the state and takes a Research(id) command (reasons no_ember, locked, already); the UI shows the tree behind a Tech button, with the embers unspent as a badge.

### More SHIFT, proposals (8 Nov 2026 evening, awaiting Yassine's picks)

- Seasons change the water: winter freezes the lake and the river (swimmers walk, piers fall silent, your units and the hero cross the ice, a big boss breaks through); spring floods widen the river and drown the fords (only belt bridges cross); summer drought shrinks the lake and leaves piers stranded.
- The rift wanders: each dawn the rift closes and a new one opens elsewhere on the edge, so the defence must shift with it.
- The wind shifts each day: banners show it, kites ride it faster downwind, arrows and bolts drift with it.
- The tide: each morning the water drops and a ford appears, each evening it rises and covers it.

### The saw blade stands along the path (8 Nov 2026 evening, Yassine, playing the 19:45 build)

The sawmill's disk is turned 90 degrees from today: its plane lies along the items' path, its axle across it, so a log runs through the blade lengthwise and comes out as two halves parting left and right. It spins the right way already. At rotations 0 and 2 the camera sees the disk edge on with the log split around it; at 1 and 3 it sees the disk's face. That is physics, not a bug.

### The catapult turns on a turntable (8 Nov 2026 evening, Yassine, playing the 19:45 build)

The catapult has no wheels. The machine sits on a round turntable on its platform and turns about that pivot toward whatever it throws at, then the arm swings about its axle. Wood and stone alike.

### Water belts, and stone at the start (8 Nov 2026 evening, Yassine, playing the 19:45 build)

A belt can cross water on piles: the water belt, a second member of the Belts group, laid tile by tile like a belt but only over river or lake water (and the shore tiles it leaves from), costing one plank and one stone a tile. Ordinary belts refuse water. The belt bridge (a belt over a belt) stays as it is.

Mountain hold starts with too little stone for walls and stone upgrades. The start pile carries 40 stone beside the 40 wood, and the four quarry rocks south of the core grow from 60 stone each to 300 and radius 1.5, so a mine on them lasts.

### Planks pay for wood (8 Nov 2026 evening, Yassine, playing the 19:45 build)

Wood flows into sawmills, so the pile is often short of wood while planks pile up. Rule: a plank stands in for a wood, one for one, in every cost, repair and rebuild. The pile pays wood first, then planks for the rest; a refund gives back what was paid. The bill reads "3 wood (planks will do)". Nothing becomes plank only; the arrow tower keeps eating both as before.

Amended (8 Nov 2026 evening, Yassine): the water belt costs iron too, so it opens later: one plank, one stone and one iron a tile, ring 1, level 3. The piles get iron shoes.

Amended (8 Nov 2026 evening): a plain belt refuses every water tile, river included, so the afternoon's river footbridge is gone; walkers cross a river at its fords only; the water belt goes on any water and carries no walkers.

### Raw and refined, the outside base, the building card (8 Nov 2026 night, Yassine)

- **Raw and refined**: wood and stone buy only the day one kit (belts, junctions, lumber camp, mine, sawmill, mason, wooden wall, the arrow tower's first ammo). Everything else costs planks and blocks. Planks still pay for wood.
- **Stone lasts 1.5 times longer** everywhere, two quarry rocks sit inside every start ring, and the rich stone and the iron sit outside the base toward the rift, so a forward camp near the spawn is worth building and defending.
- **The rift moves further away**: Mountain hold grows longer toward the rift, with open ground between the base and the rift for a second base.
- **More enemies** now that the catapult is in: wave counts from night 3 grow by half.
- **The catapult crushes the small and dents the big**: a rock does its full 40 to anything with 60 health or less, then its damage shrinks with the target's full health (40 times 60 over the target's max health, never under 4). Arrows stay flat, so the arrow tower is the big game tower and the catapult the crowd tower.
- **The building card**: a click on a building opens a floating card in the look of the review pages: pictures instead of words (the item icons, not "wood"), one number per line, the rate it makes and the rate it needs per minute, its hoppers, its range and damage, so any two buildings compare by numbers; details behind hover. On a tower, picture buttons pick what it aims at: highest health, lowest health, first toward the core, flyers first, nearest.

Amended (8 Nov night, Yassine): the saw cut reads as two half logs (flat split faces inward), never two smaller bundles, and at the end they pop into planks.

### The catapult's rock takes its time (8 Nov 2026 night, Yassine, playing the 21:38 build)

The rock hit too fast. It now flies at 7 m a second in a high arc (apex about a quarter of the throw's length), lands where it was aimed and hurts on landing, so a long throw hangs in the air a few seconds and a quick runner may slip out from under it. The fire and ice pots fly the same way.

### No enemy is ever stuck (8 Nov 2026 night, Yassine, two shield husks boxed in by trees on the river bank)

The colossus rule becomes every enemy's rule. An enemy that has not moved for 3 s looks for a new road; with none, it walks straight to the nearest road tile, passing through whatever boxed it in (a tree, a rock, a bank), and carries on; a spawn never lands in a pocket with no road to the core. Proven by a sweep: every enemy kind from every rift on every map reaches the core or dies, no stall over 3 s.

### Every building shows what is cooking (8 Nov 2026 night, Yassine, at the barracks)

The building card shows what the building has taken in (each item icon with its count in the hopper) and what it is making right now: the picture of the thing being made (a plank, a block, an archer) with a progress ring filling round it, and, when nothing cooks, the icons it still waits for ("needs 5 iron"). The barracks says which unit it is making and why not when it is idle.

### A wall shields the hero (8 Nov 2026 night, Yassine)

A melee enemy on the far side of a standing wall piece cannot hit the hero (or a unit) behind it; its blow lands on the wall. Only an enemy on the hero's side of the wall, or one with reach over it (a boss, the archer's arrows, a flyer, the dragon's breath), can touch him.

### The overflow junction (8 Nov 2026 night, Yassine)

A third member of the Belts group: the overflow junction. Belts come in on any side as with the junction; it gives everything to its front (the side its arrow faces, R turns it) and only when the front belt has no room does it hand the item to another output. So a line can feed a tower first and spill the rest to the storehouse. Costs what a junction costs; the ghost shows the front arrow in gold.

### Two-kind makers take in on three sides (8 Nov 2026 night, after Yassine's combiner stalled a second time)

The combiner, the forge and the kiln take belts at the back and on both flanks, and give out at the front only. One-kind makers (sawmill, mason, pot maker) keep back in, front out. The ghost shows three red arrows and one blue.

### Gates reinforce like walls (8 Nov 2026 night, Yassine)

A gate steps up like a wall piece: wooden gate to plank gate for the plank gate's price, plank gate to stone gate for the stone gate's price, through the same Reinforce button and the box selection, keeping its share of health. Today the three gates were separate kinds with no step between them.

### The pyromancer comes with the barracks (8 Nov 2026, evening)

The pyromancer unit unlocks at ring 2, the same ring as the barracks, not ring 3. Yassine's ring 2 game took a lot of coal into the barracks and no fire mage came out; a unit the player can feed must be one the player can get. Content sets "ring": 2 on the pyromancer row. Sim replays his log to confirm nothing else held the barracks (unit cap of 5, output full).

### One arrow for a runner (8 Nov 2026, evening)

The hero's arrow kills the small skeleton (the runner, 30 hp) in one shot. The bow goes from 10 to 20 damage and the runner becomes weak to pierce (x1.5) like it is to physical, fire and frost. A bat (20 hp) also falls to one arrow; the bone archer (40 hp) takes two. The sword already killed a runner in one hit. Hunter's bow in the ember tree doubles the arrow to 40.

### Mountain hold is the whole game (8 Nov 2026, late evening)

The Play map, Mountain hold, unlocks every ring: maxRing goes from 2 to 3, so the ring 3 enemies, towers, items and units all appear there. Yassine found the barracks could never make a fire mage on it because the map dropped ring 3 rows; the same lock would have hidden the frost spire and the bone colossus. Content checks that every ring 3 item a tower or building costs has a node on the map, outside the base like the rich stone, and adds the missing ones.

Also from his last game: enemies stuck near the end at the river ford, the small bridge. The no-enemy-stuck rule and the enemy sweep cover the ford crossing.

### The full year, a hard winter, and waves that keep growing (8 Nov 2026, late evening)

The game runs the full length: four seasons of three nights, twelve nights in all, in the order summer, autumn, winter, spring. Winter is the hard one: days at 0.6, nights at 1.5, trees regrow at a quarter speed, the lakes freeze, units and belts move at 0.7. Autumn is a little short and slow (0.9), spring is long and green (regrow 1.5). Mountain hold lists its waves to night 12 with five bosses (bone hound night 3, rift ox 5, rift mother 7, bone dragon 9, skull colossus 12) and golems from night 7. Every night the rift sends about a quarter more, and every enemy is 6 percent stronger per night (nightlyStrength 1.06: hp and damage times 1.06 to the power of night minus 1, so night 12 is about 1.9 times night 1). First light keeps 1.0.

Mountain hold got the silver node it lacked for ring 3 (silver_far, past the ford near the rift). Content f3da004 and 6693c4b.

### A barracks test map (8 Nov 2026, late evening)

Yassine asked for a small map to try the barracks. content/maps/barracks.json: 50 by 50, core level 3, everything prebuilt and fed: a barracks with belts from a lumber camp, an iron mine, a quarry mine and a coal mine, so it cooks archer, knight and fire mage in turn from the first minute. One rift with light waves gives the units work. Launched with make play-barracks (the Mac app with -map maps/barracks.json).

### The barracks takes turns (9 Nov 2026, night)

Among the units whose inputs are all in its hopper, the barracks makes the one it made least recently, so a player who feeds wood and iron, iron and stone, and coal gets archers, knights and fire mages in turn. Before this it always picked the strongest ready recipe, and on the barracks test map the fire mage beat the archer every time. Makers (sawmill, forge, combiner) keep the strongest-first pick. A prebuilt maker or barracks with "fill" starts with what its recipes need (sim fcef569).

### A building never sits on a belt (9 Nov 2026, morning)

Yassine placed a sawmill across the stone belt that ran from the mine to the combiner. The belt under it vanished, the upstream half ended in the sawmill (which refuses stone, so it backed up) and the combiner starved: the sawmill "stole" the line. Then he could not draw a new belt round the sawmill. Two rules:

1. A building never sits on a belt. The ghost goes red with "A belt is in the way, take it down first" (reason belt_in_the_way). The old "building over belts" removal is gone.
2. A cut belt can be redrawn: a new belt starts from the open end of a cut belt, bends round the building and ends onto any tile of the other half or a building's in side, joining it. Every refused drag shows its reason, never a silent no.

### Rebuilding over ruins (9 Nov 2026, morning)

Yassine's wrecked forward base (eight ruined arrow towers, four ruined junctions) refused a belt drag with "No way through, even round the obstacles", and the box over it offered Reinforce and Take down but no Rebuild. Rules: a belt drawn over ruined belt pieces or junctions rebuilds them in place as part of the line, at the piece's price, a junction coming back a junction; a ruined building still blocks a belt like the building did, and the reason names it; a box selection with ruins in it gets a Rebuild button for all of them at once.

### Too far walks the hero there (9 Nov 2026, morning)

A box over his wrecked forward base read "Rebuild: too far: walk closer" while the hero stood in the main base. The hero still builds within his range, but a button refused for distance is never dead: it reads "Rebuild 2 (walk 60 m)" and a click sends the hero to the nearest point in range, then does the action on arrival. Any new order to the hero on the way drops it. Same for Take down, Reinforce and Repair.

### The golden belt test (9 Nov 2026, morning)

Yassine's idea: give him endless resources on a test map, he builds belt networks in weird shapes into several storehouses, and the numbers that land in each storehouse become the test, so a later change that breaks a belt rule shows up as a wrong count at a known minute. Built on the play log: a flat test bed map (every node in a row, no nights, everything unlocked), an Endless pile switch on the admin panel, and make belt-golden, which replays a play log and records what every storehouse and maker holds each minute (bless once), then fails naming the storehouse, item and minute that drift. One storehouse per trick (a bend by a junction, an overflow, two junctions, a water belt, a forge chain) so a failure names the trick. When a rule changes on purpose, re-bless.

### Side joins work, and a building splices into a belt line (9 Nov 2026, 11:00)

Two screenshots from Yassine's play overturn two rules. His lumber camp belt ended on the side of the main belt and the logs stopped there: a belt ending on the side of another belt now joins it, no merge needed, fair share with the traffic already on it (the 5 Nov "no side joins" rule is withdrawn). And he put a sawmill on the belt line between the camp and the core and got "A belt is in the way" four times: a building placed on a belt line splices into it when the belt passes in at one of its in sides and out at its out side; the pieces under it are refunded, upstream feeds it, its output continues downstream. Only a belt that would cross the building sideways (his stone belt under the morning's sawmill) is refused, with words that name the building; a line carrying something the building does not take is a warning, not a refusal. His words: "add tests for that for god sake", so both rules land with tests, and his golden belt test covers them from then on.

The barracks test map was right all along: at 70 s all three units were out, standing on one rally spot with the fire mage hiding the other two. Units arriving at a rally point now spread a little apart, as moved units do, and picture runs go by the game's own tick.

Lesson for the design desk, from Yassine's "why do you remove things that work?": a bug report is fixed by narrowing the bad case, never by removing the behaviour the player relied on. The morning's sawmill stealing a stone line called for "refuse a sideways crossing", not "no building on belts".

### The catapult reloads in 5 s (9 Nov 2026, 13:35)

Yassine: "the catapult should have 5 sec of reload time". One rock every five seconds (shotsPerSecond 0.2, was 0.5), both for stone and fire pots. The arm winds back slowly over the wait and the next rock is loaded, so the reload reads on the machine.

Lead shot (Yassine, same minute): an ember tech, Lead shot, makes the catapult aim where the swarm will be when the rock lands (flight time from the distance, the target's spot along its road at its speed). Without it the catapult aims at where the target stands and misses runners.

### Units take the right click (9 Nov 2026, 13:40)

Yassine: "I can't see the pyromancer and I can't move it because the hero moves instead." His log has 48 hero moves and no unit order. With a unit selected, a right click on the ground moves the selected units and the hero stays; the hero takes the right click only when no unit is selected. A left click on a unit selects it and opens its small panel. The barracks panel says how many units it has out with a Find button that pans to the rally point, and units show as dots on the minimap, so a fire mage is never lost.

## Units you can command, 10 Nov 2026

Yassine wants unit control like Age of Mythology, kept very simple:

- Select the hero and units together and move them as one group. Right click moves the selection; left click on an enemy with units or a tower selected makes them attack that one.
- Double click a unit or building selects every one of the same kind on the screen.
- Ctrl plus a number key 1 to 9 saves the selection as that group; the number key alone selects it again.
- A then a click is attack-move: the units walk to the point and fight anything they meet on the way.
- Units and the hero have a voice: a short line when selected, when ordered to move, when ordered to attack. Very simple, one or two lines each.

## Enemy archers, the shield husk and the small ones, 10 Nov 2026

- Enemy archers are a good counter to the mage and may stay strong, but their building damage becomes a skill: "fire arrow", a shot that hits a building hard, every 5 s. Between fire arrows they shoot units normally, and they do little to knights because of the armour.
- The shield husk (the enemy armour tank) is weak to fire: the fire burns its shield away and with it the block. So the mage burns the tank but must avoid the archers.
- The small monsters only deal damage at the end of an attack wind-up, never just by standing next to something. Right now touching is a hit, which is too strong.
- The flyers must dive, hit and hurt as designed. Today they roam, tangle with belts and barely hurt.

## The valley map, 10 Nov 2026

The starting map doubles in size with more resources. The enemies walk a valley floor and we build above it on both sides, tower defence style. Two rifts, two entries, two walls, so the attack can come from the left or the right. Croquis in docs/maps-croquis.html, Yassine picks one.

## The necromancer, 10 Nov 2026

A new boss. Lots of hit points, hard to kill without the holy tower (weak to holy, tough against the rest). Every 15 s it raises every dead body in a circle around him (a radius like the hero's, shown on the ground): enemies that died leave a corpse, and the necromancer's call stands them up again as the same enemy. Killing the necromancer first is the answer, and the holy tower is the tool.

## The glowing side, the valley pick and the look pass, 10 Nov 2026

- Valley map: croquis B (twin valleys, central ridge). The lakes sit on the outer side of each valley and push the enemy road toward the ridge, so ridge towers reach them.
- SHIFT you feel: at dusk one rift glows and only that side attacks tonight. Boss nights open both. The player moves hero, units and ammo across.
- The day has a risk: the more valuable a resource (silver, iron, coal), the closer it sits to a rift. The horde passes nearby, and a few roamers (snakes, flyers and the like) wander around the rifts by day.
- Units stay few, cap 8. They are the flexible counter at night and a flexible guard by day. Expeditions come later.
- Towers starving, beyond the flag: an ammo rack on the tower that visibly empties, the tower head drooping when dry, a dry click when it tries to shoot, a pulse on the minimap.
- Look pass, all of it: hits that land (white flash, small knockback, bodies that stay, camera shake on bosses), night as a mood (torches, tower light cones, darker fog, glowing rift), buildings that work (saw spinning, forge glow, smoke, visibly stopped when starved), seasons you see (snow on roofs, orange leaves, frozen lake sheen), real height in the valley (cliffs and ramps).

## Voice picks, 10 Nov 2026

From docs/sound/voices.html: knight K1, archer A3, pyromancer Y1, hero H1. All Kokoro voices, so the Mac speech files leave the game and the licence risk goes with them.

## New sound picks, 10 Nov 2026

From docs/sound/new-sounds.html: fire arrow F1, shield burns S0, necromancer raise R1, necromancer death N2, rift waking W3, empty tower E2. Sawmill row G refused: the sawmill is a machine turning a disc, so a hand saw does not fit; new candidates must sound like a spinning blade cutting wood. Forge O and fire C not picked yet.

## Ground texture and map detail, 10 Nov 2026

Yassine wants the floor textured so it looks more real, the valley's depth easy to read, and as much map detail as we can add. Reference: the Tandem board ground (/Users/yassineboujida/workspace/personal/tandem), which he liked. Plan: textured ground by zone (grass on high ground, worn dirt on the valley road, rock on cliffs, mud and reeds at the lake shore), darker and cooler shading on the valley floor with a shadow line under the cliffs, and scatter detail (grass tufts, flowers, pebbles, boulders, stumps, bushes, reeds, bones near the rifts).

## Snow in winter, 10 Nov 2026

In winter snow lies on buildings, trees, walls, rocks and the detail props, not only on the ground.

## Quiet working sounds and alerts, 10 Nov 2026

- Sawmill sound G1 (water driven blade), not too noisy, and heard only when the camera hovers over the building. Same rule for most ambient noises: local, quiet, under the camera.
- Alert when enemies are spotted: a voice ("Enemy spotted" or "Incoming").
- Alert when we are under attack: a voice plus a point on the minimap where it happens.

## Dead soil round the rifts, 10 Nov 2026

Around each rift the ground is dead soil, like the blight in Warcraft 3: dark, cracked, purple tinged earth with dead trees and bones, no grass or flowers. We are the nature side: green, alive ground around the Hearthfire. The edge between the two is ragged, not a clean circle.

## Alert line picks, 10 Nov 2026

Enemy spotted: S0, S1 and S2, all three, varied ("Enemy spotted!", "Incoming!", "They're coming!"). Under attack: U0 ("We are under attack!").

## Makers that make sense, 10 Nov 2026

Yassine saw a maker with a full output keep taking inputs and keep producing on top of the output. Rules now:

- A maker holds a small stock: up to 10 of each input and up to 10 of its output (content field, 5 to 10). When the output is full it stops making. When the inputs are full it refuses more from the belt, so the belt backs up. Nothing is ever made on top of a full output, and the out animation never plays for an item that did not leave.
- A maker with several recipes (the barracks) accepts every input any recipe needs and stocks each one. A material shared by several recipes stays in one common stock; a recipe takes it when its other materials are there.
- The barracks queues up to 5 units waiting to come out (also bounded by the unit cap), then blocks its inputs.
- Clicking a maker shows a rectangle per thing it makes: the item picture with the progress bar over it, the stocks in and out, and why it is stopped.

## The ground itself, and the dead soil as the enemy's home, 10 Nov 2026

- The floor itself is textured, not only decorated: gradients and patches of colour across the grass, the valley floor and the shores, never one flat colour.
- The dead soil fades as a gradient: darkest at the rift, thinning out into living ground at its edge.
- Monsters standing on dead soil survive the day (off it, dawn still burns them). Tonight's horde gathers on the dead soil during the day, in sight, and marches at dusk. The player sees what is coming and may raid it, at a risk.

## The rift warden goes; the underworld idea (not built), 10 Nov 2026

- The rift warden is removed: no guard in front of the rifts, and no closing a rift by killing it. The game is won by surviving the nights.
- Idea for later, explicitly NOT to build now: conquer a rift during the day and enter it. The map shifts to the underworld, a similar map but much harder with fewer resources, and the two worlds could be connected. This is where SHIFT is heading (two worlds, expeditions with the units). Keep rifts as places, not just spawn points, so this stays possible.

## The necromancer, bigger, 10 Nov 2026

- His raise circle is much bigger, about a screen across (radius 20 m).
- Every minute he summons a boss, one at a time, starting with the weakest (hound, ox, mother, dragon, skull colossus). That is the urgency to kill him.
- The night does not end while he lives.

## Attack-move key, 10 Nov 2026

A stays a camera key (WASD). Attack-move is M, then a click (F and G are bar keys: junction and gate; M was the only free letter).

## Start menu, save and resume, a fast start, 11 Nov 2026

- The game opens on a start menu, fast, without loading a map first. Entries for now: Campaign (the valley, twelve nights), Endless, Continue (resume the last save), and a Tests group (barracks, testbed, equilibrium, Mountain hold, First light).
- Save and resume: the game saves on its own at each dawn and on quit; Continue resumes it. One slot for now.
- `make play` must reach the menu in a few seconds. Measure where the start time goes first.

## Polish the early game first, 11 Nov 2026

- Focus: the early game, up to the catapult and iron arrows. That is how far most jam players get. No more necromancer balancing for now (he stays as built).
- The hero shoots faster: 1.6 arrows a second (was 1.0), same damage.
- Yassine wants more things in the game now that the base works (to be detailed with him).

## The valley is fully visible, 11 Nov 2026

The campaign's first map (the valley) starts with the whole map revealed: no dark fog, the rifts, roads, lakes and resources all seen from minute one. Later maps may keep the fog.

## The valley as a canyon, 11 Nov 2026

Yassine's screenshot shows the cliff as a low, straight, flat grey band. He wants a real canyon, like the Algarve cliffs in Portugal: much higher, natural, not a ruler line. Target: cliffs about 8 m high, golden ochre sandstone in layered bands (lighter top, rust and cream strata, darker foot), an irregular edge with bays and noses, rock stacks and fallen boulders at the foot, a strip of scree and sand where cliff meets floor, grass overhanging the top. Lake shores get the same natural, uneven line.

## The valley at half size, 11 Nov 2026

Played, the valley is too big. It goes to half its size in each direction (100 by 130 tiles, Mountain hold's size), same layout: two rifts, two valleys with their lakes, the ridge, two gates.

## Pausing a building, and refined pays double, 11 Nov 2026

- Any producing building (camp, mine, refiner, combiner, barracks) can be paused and resumed by the player. Paused, it takes no inputs and makes nothing, and shows it.
- A refined material is worth twice its raw one when paying a cost: something that costs 10 wood can be paid with 5 planks (same for blocks against stone). The pile's raw material is spent first unless there is not enough.

## Recall the hero, dismiss a unit, 11 Nov 2026

After his hero vanished or got stuck on the valley: the hero panel gets a Recall button that brings the hero back to the Hearthfire after a few seconds (the same as dying and coming back, without the wait penalty), usable any time. A selected unit gets Dismiss, which removes it and frees its place under the cap. These are the player's way out of any stuck spot; the stuck spots themselves still get fixed.

## Counts as number plus picture, 11 Nov 2026

Anywhere the player takes a quick look at amounts (what a building is missing, stocks, costs, the barracks), show "3/10" next to the item's picture, not a sentence. Colours: red when there is not enough, green once there is enough for one batch or one unit, amber when full, the normal colour otherwise. Words stay only in tooltips.

## Tech boosts show on the building, 11 Nov 2026

A tech that boosts a building shows on that building: a small badge on its card (and over the building when selected), one per boost, with a tooltip naming the tech and its effect ("Sharp saws: 20 percent faster"). The card's rate per minute shows the boosted number.

## Focus orders and the enemy card, 11 Nov 2026

- A selected group (units, towers, the hero, or a mix) gets a "Focus first" choice: which kind of enemy they shoot before the others (for example archers first, the boss first, flyers first, nearest). It stays until changed.
- The hero can be told to focus one enemy: with the hero selected, a click on an enemy makes him attack that one until it dies.
- Clicking an enemy with nothing selected opens its card: name, health, damage, speed, what it resists, what it is weak to, its special and its cooldown.

## Pickers never move, 11 Nov 2026

The unloader's item picker (and the storehouse load menu, and any list of items the player clicks) keeps every item at a fixed place: all the known items always shown, a zero shown as 0 and greyed, grouped by kind of resource (raw, refined, arrows and ammo, other). Nothing shifts when an amount goes from 0 to 1.

## No tower light cones, 11 Nov 2026

The light cones on towers at night are removed (Yassine: a bad addition, they muddied the night). Torches on gates and walls and the glowing rift stay.

## Sound picks, second pass, 11 Nov 2026

From docs/sound/new-sounds.html: fire arrow F2 (was F1), shield burns S2 (was S0), necromancer raise R1 and death N2 unchanged, forge O0, working fire C2. Sawmill stays G1, rift W3, empty tower E2.

## 11 Nov 2026, evening: enemy archers get a real look, a real shot and a counter

Asked by Yassine while playing the 16:49 build.

- **Look:** the bone archer is as good looking as the bosses: white bone with some blue on it (cloth, glow or bow string).
- **Skeleton:** the archer sits on the default human skeleton (the same bones as our human units), so it inherits every human animation out of the box: walk, bow draw and release, hit, death.
- **Bow shot:** a visible draw and release animation on every shot.
- **Fire arrow:** the arrow is visible on the bow with a flame at its tip, and the archer holds the draw for about 3 seconds before letting go, so the player has time to see it coming. The 3 seconds is a sim rule (a wind-up), not only a picture.
- **Death:** the archer has a dying animation (it has none today).
- **Counter:** one tower must counter archers. Today none does and archers kill most towers. Default until he says otherwise: the arrow tower outranges the archer, so archers die on the way in. No new tower unless the numbers show this cannot work.
- **Necromancer, same treatment** (added by Yassine minutes later): the necromancer also sits on the default human skeleton so it inherits the human animations (walk, cast, hit, death), with a proper dying animation and the boss level look.
- **Counter, settled on the numbers (11 Nov, content's table):** the arrow tower already outranges the archer (18 m against about 10 m). The real causes were that towers shoot the runners in front and never the archers behind, and that the fire arrow does 80% of the damage (6 archers kill a wood tower in 2 s). Fix, no new tower: (1) a tower shoots first the enemy that is shooting at it, (2) fire arrow damage to buildings 60 down to 30. Archer range stays 10 m for now.
- **Hero bow (11 Nov, evening):** the hero visibly holds a bow and shoots with it: draw, release, arrow leaving the bow. Today it shows none of that. Same bow and same draw work as the enemy archer, done once and shared.
- **Reload then shoot (11 Nov, evening):** every bow user (hero, our archers, enemy archers) shows a proper cycle on each shot: take an arrow, put it on the string, draw, release. It may be fast but it must be visible. Reuse a free animation if one exists on the human rig before making one.
- **Crossbow is fine (11 Nov, evening):** if the free pack only has a crossbow, bow users carry a crossbow. Use the pack's own crossbow model and its own aim, shoot and reload animations rather than building a bow.
- **Standing is not walking (11 Nov, evening):** our characters (hero and units) play the walk while standing still. Standing plays the pack's idle animation; walk plays only while moving.

- **Bug, catapult starves with stone in hand** (reported 11 Nov, evening, build 17:52): the catapult tower receives stone but says it has no ammo and does not shoot. Routed to shift-sim to find the cause and add a test (built, stone delivered, enemy in range, must fire). Fix narrow.
- **Bug, cannot pick an enemy for the hero** (11 Nov, evening, build 17:52): he expects to click one enemy and have the hero attack that one. Routed to shift-ui (click and button) and shift-sim (single enemy focus). The focus row stays.
- **Bug, hero climbs down the canyon** (same build): the canyon is a wall for anything on foot, the hero included. Routed to shift-sim to find why the hero passes.
- **Bug, monsters drawn red in plain view** (11 Nov, evening, build 17:52): the red see-through outline must only show where an enemy is hidden behind something. Routed to shift-world.
- **Report, towers red and blocked beside a full belt** (screenshot 21:36): shift-sim reads his save to say why each tower refuses the belt.
- **Hero tools and melee** (11 Nov, evening): he must not mine with the crossbow: a tool in hand while gathering. In melee mode he holds an axe or sword (whatever KayKit ships) and a swing hits every enemy in a zone in front of him. World shows the weapon, sim makes melee hit an arc, feel draws the swing. Crossbow stays for bow mode.
- **Bug, arrows start at ground level from high ground** (11 Nov, evening, build 17:52): a shot from the plateau must leave from the shooter and land on the target at their real heights. Routed to shift-feel (world if the arrow is drawn there).
- **Voice alert only on a real attack** (11 Nov, evening): the voice says they are coming once, when a wave launches its attack, not when enemies are only visible on the map. One lone zombie never triggers the alert. Routed to shift-sound.
- **Frozen lake is a road for enemies** (11 Nov, evening): when the lake freezes, enemies cross the ice instead of still hitting the walls on their old route. Routed to shift-sim.
- **Bug, golem hits the plateau from below** (11 Nov, evening, shot 21:52): melee must not reach across a cliff. An enemy on low ground walks to a ramp to hit things on high ground. Arrows and towers still shoot across levels. Routed to shift-sim.
- **Health bar on every enemy** (11 Nov, evening): some mobs, the golem for one, show no health. Every hurt enemy shows a bar. Routed to shift-world.
- **Under attack said once per attack** (same): once the attack has started the alert never repeats until we are no longer attacked (calm for a while), then it may speak again. Routed to shift-world.
- **Golem must not one shot the hero** (11 Nov, evening, night 7): no single normal enemy hit kills a full health hero. Golem hit on the hero to about 40 percent of his health, building damage unchanged. Routed to shift-content.

## 11 Nov 2026, night: height, one rule set

Asked by Yassine after an evening of height bugs (hero seems to climb down the canyon, golem hits the base from below, arrows leave from floor level, monsters red in plain view, golem health bar hidden). Root cause of all of them: height existed in two places that did not agree, and most rules did not know about it at all. The rule book (sim) knew height only for walking. Fighting, splash, spawning and knockback ignored it. The picture (world) had its own height lookup with a bumpy cliff edge up to 1.5 m off the real one.

### The idea in one line

There are floors, like in a building. Every 2 m ground cell is on floor 0 (low ground) or on a plateau (6 m up). A ramp is the staircase. The rule book owns that map, everybody else reads it, nobody guesses.

### Rule 1: one truth

- The sim's grid says for each cell: which floor, and whether it is a ramp. That is the only source.
- The world's ground height (Ground.At) must give exactly that floor for every spot a body can stand. The drawn cliff edge sits on the cell border. Bumps and rough rock are decoration only: at most 0.3 m, and they never change which floor a spot belongs to.
- On a ramp the height goes up smoothly from bottom to top, no steps.
- Feel, sound and UI never look up the ground themselves. They read the drawn body (its position, its box). So bars, marks, rings, outlines, clicks and arrows follow automatically.

### Rule 2: who may change floor

| Who | How |
|---|---|
| Hero, our units, walkers, golem, bosses, hounds | Only by a ramp |
| Flyers (bat, kite) and ghosts | Freely |
| Knockback, leap, spawn, summon, respawn | Always land on the same floor they started from, on a free cell |

Found while writing this: content says the golem "climbs": true, so it walks straight up cliffs with no animation. That is why he saw golems climb. Decision here: off. Nothing on foot climbs. If a climber is wanted later it needs a visible climb that takes time.

### Rule 3: what reaches across a cliff

| Action | Across a cliff? |
|---|---|
| Melee hit (enemy on building, enemy on unit or hero, hero sword, unit melee) | No. Same floor only, or both on the same ramp. The attacker walks to the ramp |
| Choosing a melee target | By walking distance, not by straight line, so nobody stands under a cliff swinging at the air |
| Arrows, bolts, fire arrows, towers, catapult | Yes. Flies in a straight slope from the weapon to the body |
| Splash (catapult rock, any area damage), hero sword zone | Same floor as the impact point only |
| Auras and "near" effects (Hearthfire heal, call units, hero aura) | Same floor only |
| Buildings, belts, walls | A footprint sits on one floor. Belts and walls do not cross a cliff (belts go by the ramp) |
| Sight and fog | Unchanged, height does not block sight |

No high ground bonus for now (no extra range or damage from above). It can be added later as one number.

### Rule 4: proof, so this never comes back

1. Sim, one test table "nothing crosses a cliff": for every enemy kind and every action above (walk, melee on building, melee on unit, splash, knockback, spawn), on the real valley map, a cliff with no ramp in between means no effect. Any new enemy kind is covered automatically because the table loops over content.
2. World, one check "the picture agrees with the rules": for every grid cell, the drawn height at its centre and just inside each of its four edges equals its floor (ramps: between the two). Runs with the bridge check, so a build cannot ship if they disagree.
3. One "cliff scene" picture set before every handover that touched height: hero, a golem and an archer on each side of a cliff and on the ramp, a shot going up, a shot going down, a melee attempt across.

### Who does what

- shift-sim: floor checks in melee, target choice, splash, auras, knockback, leap, spawn, summon. Expose one helper (same floor or joined by ramp) and use it everywhere. The test table.
- shift-world: Ground.At from the sim grid, rim on the cell border, smooth ramps, the agreement check, the cliff scene.
- shift-content: golem "climbs" off.
- shift-feel, shift-ui, shift-sound: read the drawn body only.

## 11 Nov 2026, night: audit, build the general thing once

Asked by Yassine: "we are running in circle fixing small things that shouldn't be there in the first place". Tonight's bugs sorted by their real cause. Each cause gets one general mechanism, so the whole family of bugs cannot happen again, and a new creature or building works without anyone remembering a list.

| Tonight's bugs | Real cause | The general mechanism |
|---|---|---|
| Golem health bar inside its body, clicks miss big or flying enemies, target mark, arrows from the wrong height, red outline in plain view | Every overlay worked out "where is this creature" by itself, with a default that only fits small walkers | **One body box.** Every drawn creature reports its box (feet, top, centre) once. Health bar, click, mark, ring, arrow start and end, outline all read that box. A new creature gets all of them for free |
| Hero seems to climb, golem hits from below, golem walks up cliffs | Height in two places, and most rules ignored it | **One floor map** (section above) |
| Golem one shots the hero, golem flagged as climber, key read for arrows only | Numbers and flags typed by hand, nothing checks them, each attack reads content its own way | **Content checker** run before every build: no normal enemy hit above 50 percent of hero health on any night, no climber that does not fly, every tower's ammo can be made and delivered, every enemy has icon, model, death. Plus **one damage function** in sim that every attack goes through |
| "No ammo" on a fed catapult, towers red beside a full belt and nobody can say why | A thing that does nothing does not say why | **Every idle thing names its reason.** One reason code for every building, tower and unit (no ammo, wrong ammo, holding fire, blocked output, no target in reach, no path). The card and the light show it in words |
| Voice repeating, alert on one zombie | Alerts were timers fired per event | **Alerts are states** (calm, marching, under attack): speak on change only. One small alert manager for every future alert |
| Mining with the crossbow, walking while standing, knife beside the bow | What is in the hand and which animation plays were decided in code, case by case | **One table: what he is doing gives what he holds and how he moves** (standing, walking, mining, chopping, bow, sword, dead). A new action is a new row |
| Bug logs that do not replay, saves that need the old version to load | The game and the test tool run the rules on two different engines; builds are not stamped | **Stamp every build and save** with the rules version, and replay inside the game itself |
| Most of the above found by Yassine while playing | We check what we changed, not everything | **Parade check** before every handover: a scene that walks every enemy, unit and tower through walk, hit, get hit, die, on flat ground and at a cliff, and fails if any has no health bar above its head, cannot be clicked, or has no reason shown when idle. Pictures of it reviewed before `make play` |

Order, by how much play time each saves: body box, floor map, parade check, idle reasons, content checker, alert states (done tonight), hand table, build stamp.

Rule for all sessions from now: when a bug is reported, first ask "which family is this", fix the family where one of the mechanisms above covers it, and add the case to the parade or the checker so it stays fixed.

Approved in full by Yassine on 12 Nov morning ("I agree with all"): every mechanism of this audit is to be built. First priority he set: animated models drawn in one go like the runners (measured 12 Nov: 150 bone archers 49 fps and 4176 draw calls, 300 runners 102 fps and 503), keeping reload, aim, shot and fire arrow hold on every archer.

## 12 Nov 2026: decisions

- No more estimates asked or reported (Yassine).
- Weapon faces the target: go. Legs face the walk, torso and crossbow twist to the target up to 80 degrees, then strafe, then walk backward. Hero, our archer units and the animated models near the camera.
- Enemies stop to fire, as now.
- Frozen lake stays winter only.
- Waves: no night more than about 1.5 times the one before (nights 2 and 5 doubled).
- Everything mentioned in the audit and since is to be built.
- **Bug, sword mode shows empty hands** (12 Nov, build 09:13): after Tab the hero holds nothing. Routed to shift-world; goes into the hand table and the parade check.
- **Hole in the pre-built walls** (12 Nov, build 09:13, near his last tower): find and close it. New headless test asked by Yassine: with only the walls standing, a walker from each side tries to reach the base, going round first and breaking a wall only as second choice; reaching the base without breaking anything means a hole and the test fails. For every map.
- **Belts attach to things beside them** (12 Nov, build 09:13, live save lines 224 to 251): next to a junction at (5.5,33.5) he laid the same short belt four times in four shapes, removed pieces in between and ended with a detour. He asks to review the belt building and attach rules: unrelated belts must be able to run side by side, even past an input or output. Routed to shift-sim: replay, then one general rule (a belt joins only what it is drawn into or out of, never what sits beside it), with tests.
- **Proofs by numbers, not pictures** (Yassine, 12 Nov): picture tests are slow and token expensive. The parade check becomes headless: small purpose made test maps (cliff with a ramp, frozen lake with a fence, walled ring, flat arena), a scripted scene with an expected outcome, checks done in code with pass or fail lines. Animation too: bone angles and clip names at event times (weapon points at the target at the shot, backward legs when the target is behind, no foot sliding, joints inside their limits, reload then aim then shot once per cycle). Pictures only when a look is new or changed, compared by script against a kept reference so only changes are opened.

## 12 Nov 2026: the guided start (Yassine's design)

Two short guided games, then the normal game. In the guided games the screen shows only what the step needs, highlights it, and only that can be clicked.

### Rule of the guided games

- Only the control needed for the current step is visible and lit (at first the build bar shows just Gather with the lumber camp). Everything else is hidden, not greyed.
- Only the lit thing accepts a click. In the world, the place to build is marked on the ground and only that place accepts the building.
- One short sentence per step says what to do and why. The next step starts when the thing actually works, not on a timer.
- No day timer. The night comes when the last step is done.

### Guided game 1: wood, belts, planks, first wave

| Step | He does | He learns |
|---|---|---|
| 1 | Clicks Gather, lumber camp (the only button shown) | Where things are built from |
| 2 | Places it at the marked spot among trees | More trees around is better: they have time to grow back |
| 3 | Watches it cut, then stop | A building with nowhere to send its goods stops. The light on it says so |
| 4 | Draws a belt from the camp to the Hearthfire (there is no storehouse yet, it costs 80 planks; the fire keeps what arrives) | Belts carry goods; draw from the giver to the taker |
| 5 | Builds a second lumber camp and joins its belt to the first belt | The junction (the router) joins belts |
| 6 | Builds a sawmill on the line | Wood becomes planks. The sawmill takes 2 wood, which is why 2 camps: one camp would leave it waiting |
| 7 | Reads the lights | Green works, amber is slow, red is stopped, and the card says why |
| 8 | Builds an arrow tower and sends planks to it | Towers must be fed |
| 9 | Night falls, a first small wave | Boom |

### Guided game 2: stone and better arrows

Starts from a ready made base, not from what he built: 2 lumber camps, 1 sawmill, their belts, a tower.

| Step | He does | He learns |
|---|---|---|
| 1 | Feeds the Hearthfire to raise its level | Levels unlock buildings |
| 2 | Builds a mine on stone | A second resource |
| 3 | Builds a combiner: a plank plus a stone gives a stone arrow | Recipes with two inputs |
| 4 | Builds towers and feeds them stone arrows | Better ammo |
| 5 | Night falls when 3 towers hold stone arrows; a bigger wave | A wave that needs what he just built. If it is too much for him, it breaks the barrier, not the game |

### After that

The normal game, as it is today.

### Who does what

- shift-ui: the spotlight (show only the step's control, light it, block other clicks), the step sentence, the step list.
- shift-sim: a guided script (steps, what each step allows, the condition that ends it, night on the last step), the ready made base for game 2, soft fail on the wave.
- shift-world: the mark on the ground where to build, the highlight on the thing to look at.
- shift-content: the two small guided maps, the ready made base, the two waves, every sentence.

### The hero in the guided start (Yassine, same day)

The hero must be explained too. In guided game 1 the tower is built on the right side and the first wave comes from the right, where the tower handles it. Then a surprise group comes from the left, where there is no tower: the step lights the hero and says to send him there and fight. He learns to move the hero, that the hero shoots by himself in range, and Tab for the axe. The left group is small enough for the hero alone.

Checked against the game by shift-content (12 Nov): the sawmill takes 2 wood for 1 plank (a camp makes 30 wood a minute, the sawmill eats 60, hence 2 camps); mine and combiner unlock at level 2, which is 30 wood fed to the fire. Waves: game 1 is 6 runners from the right then 5 from the left for the hero; game 2 is 30 runners in 3 groups (a stone arrow kills in one shot, a plank shot takes 4). The older First Night tutorial stays in the data until the guided games are proven.

### Guided start, changes by Yassine (12 Nov, afternoon)

- **Order of game 1**: the sawmill comes right after the FIRST lumber camp. It runs slow and its light says so. The step then tells him where to click (the sawmill) to read "2 wood for 1 plank", and explains the lights (green works, amber slow, red stopped). Only then: "you need 2 camps", the second camp, the junction, its belt.
- **How a mission is shown**: when a step starts, its sentence appears big in the middle of the screen so it is seen. Then it glides, shrinking, to its place at the top left under the top bar and stays there as the current mission, like a quest log. A step with a count shows it, for example "Build 3 towers 0/3", and ticks up as he builds. A finished mission is ticked before the next one appears.
- One action per step stays the rule.

### Guided start, first play by Yassine (12 Nov, 23:15): what was wrong

- The camp step forced one spot. He wants any group of trees. While holding the camp, the trees in its reach blink slowly, and the ghost shows trees in reach against trees needed for them to grow back before all are cut ("Trees in reach 5 / 4 needed"). Later steps follow where he really built.
- The ghost said "No trees in reach" on a camp standing among trees: a wrong reason. The words on screen must be the rules' real reason.
- The gold frame on the Gather button was drawn beside it on his retina screen.
- Only one small gold square marked the spot, lost among red and green rings.
- A guided game showed the night count and day clock though it has no timer.
- Proven by his screenshots: the game opens sharp at 3456 x 2234.

Lesson: all of these were visible in one look at the real game on his screen. The number checks ran on a test double of the interface and on a bot that never holds a ghost. From now on a new screen is not called ready until its checks run in the real app at his resolution, and one picture of each new step has been looked at.

### Guided start: free building (Yassine, 12 Nov, 23:25). This replaces the forced spots and lines above.

"Let me build whatever I want. You block so I can't do anything if it's not exactly the way you want."

- A guided step names a kind of action and the result that completes it. It never names a place or a route. Any trees, any belt route, a junction or a side join: his choice, as in the normal game.
- Nothing is refused for being in the wrong place. Only tools the step does not need are hidden from the bar.
- Steps complete on results: wood arrives at the fire, the sawmill makes planks, the sawmill turns green, planks reach a tower, 3 towers hold stone arrows.
- Hints are gentle and can be ignored: trees in reach blink while he holds a camp, an arrow sits over the building a step talks about.
- No "watch it cut, then stop" step: it lasted a second or two and could not be read. The belt mission says why instead: the wood must go somewhere.
- A success stays on screen long enough to be read (the tick at least 2.5 s; no mission leaves in under 3 s).
- **Exit button** (Yassine, 12 Nov): the start menu and the pause menu get "Exit game". Routed to shift-ui.

### Sweep ordered by Yassine (12 Nov, late): the screen must never guess

Two wrong messages in ten minutes of play ("No trees in reach", "That is a wall of trees") came from the screen showing its own guess where the rules had the answer, after an audit that was meant to stop this family. The audit named idle reasons; nobody swept the rest. Ordered now, one complete sweep per session, listing every instance by file and line and fixing it or adding a failing check:

- UI: text, colour, numbers and previews computed by the interface where the rules decide; marks placed by formula; defaults shown as facts; numbers typed into text; checks that only run on the stand-in game.
- World: anything drawn from its own lookups where the rules give the value; "nearest thing" guesses; bridge fields dropped or defaulted; old fallbacks beside the single source.
- Sim: refusals that return before filling what the screen shows; a Check that judges something other than what was sent; reasons shared by two causes; refusals that cannot say where.
- Content: every sentence that states a number or rule checked against the data.
- **No enemy route shown at dusk** (Yassine, 13 Nov): "we can already see from the monsters gathering". Dropped.

## 13 Nov 2026: the bot tournament (Yassine)

He wants several kinds of player as bots, many seeded games each, and truthful numbers on how far each gets and why, shown on a page with visuals.

- One bot with a personality made of dials, so combinations can run: walls (none, a bit, a lot, always the strongest unlocked, a longer wall across the frozen lake in winter), many plain towers against few strong ones, ammo tier (planks only, stone arrows by the combiner, best available), tower mix, economy against defence, hero role, tech path, units.
- His correction on placement: towers stand where they shoot the road from safety, on high ground above it when the map has it, not on the road where they get attacked.
- The newcomer bot adds a bit of the strongest walls.
- Measured per game and per night: the night lost or won, winter reached and passed, Hearthfire damage, damage and kills by source (hero, each tower, each ammo, units), losses and rebuild cost, resources made, spent and wasted, minutes towers starved, tech bought, hero deaths.
- Page: docs/bot-tournament.html, rebuilt from the data file after each run.
- His idea, not built, to judge with these numbers: masteries in the tech tree (a hero who becomes a tank and swings all around, a works path that makes faster, a towers path with stronger turrets).
- **Replay viewer** (Yassine, 13 Nov): about 20 bot games picked from the tournament (the ones that go far, or win in different ways) can be watched from a "Replays" entry on the menu: speed 1 to 10, pause, jump back and forward, jump to a night. Sim picks and saves the games with keyframes, world builds the replay mode (the games are produced on the same engine as the viewer so they replay exactly), ui the list and the transport bar.

### Tournament, first result and Yassine's orders (13 Nov)

First run: 7200 games, none won, furthest night 6, most bots dead by night 3. His verdict: the bots play wrongly. Orders:

- Night 1 must cost nothing: the hero on one side and two or three towers on the other handle it. A bot whose Hearthfire is hit on night 1 is playing wrong (hero not fighting, towers misplaced or unfed, no building at night). Fix the play first.
- A bot that plays like him: economy first (about 6 lumber camps, 3 sawmills, a mason, 2 then 4 stone mines, a combiner for stone arrows, catapults on stone); at least 10 arrow towers a side on the canyon edge in two lines fed by one trunk belt with junctions; three layers of walls, plank then stone, short where the lake and canyon narrow the way; the arrow belt runs on past the towers into a store so arrows pile up by day, and an unloader at the combiner's output pours the stock back so the belt is flooded when the attack comes.
- Goal: find a personality that reaches winter. Small rounds of 40 games per personality, improve, rerun.
- Hero numbers: damage taken, damage dealt by arrows and by sword, deaths.
- **Tower default stays "nearest"** (Yassine, 13 Nov): the player sets archers first himself; the bots set it as a player would.

## 13 Nov 2026: hero melee, who hits first (Yassine)

- Today enemies seem to hit the hero from too far as soon as they are close. To check: every enemy's melee reach and how it is measured against the hero's sword reach.
- The mechanic he wants for the sword: if the hero faces an enemy and swings, the enemies in his arc are hit first and do not hit him; a runner dies to one swing. He is hit when an enemy is behind him or outside the arc, or while the sword is on cooldown. So he can kite: swing, run back while it recharges, turn, swing again.
- Heavy enemies are not stopped by a swing. Enemy archers stay strong against him.
- Balance direction: small enemies many and weak (the catapult kills them in groups); the others stronger, so the catapult is not the answer to everything.
- A page drawing every range and reach to scale: docs/ranges.html
- **What ends a game is the breach** (Yassine, 13 Nov): if an ox breaks the wall and runners then walk in, the ox ended the game. The tournament names the cause of loss by who opened the way (wall damage by kind, time from breach to the first hit on the fire, enemies alive at the breach), not by who landed the last hits.
- He does not believe night 2 losses for bots on stone arrows; he reviews replays of the 3 best and 3 worst games of the top 3 personalities.
- **Replays recorded by the tournament itself** (Yassine, 13 Nov): the tournament records its best 3 and worst 3 games per bot as a portable stream of what the screen draws, and the viewer plays it back like a film with no simulation (any speed, instant jumps, exact). This replaces re-playing seeds inside the game, which was slow and not the same game because the two engines round differently.

## 13 Nov 2026: one record of a game, event sourced (Yassine)

"It makes no sense that we keep the state of everything at every time. We should record the minimum and be able to rebuild everything... like event sourcing and building a read model at a certain time."

- Source of truth: the player's commands, with the seed and the versions. A whole game is a few kilobytes.
- Checkpoints: a snapshot now and then (each dusk and dawn), only so a jump does not replay from the start. They must be readable on both engines (our own field by field format).
- Derived events: what the rules emit (A did 40 damage to B, spawned, died, built, item made, breach). Kept as a stream for statistics and marks; stored as tables (Parquet) for analysis.
- The picture at time T is a read model rebuilt from those. It is not stored.
- Condition: both engines must compute the same game from the same commands. Proof today: 30 games on both, 19 end on the same night, none is the same game; they part on movement numbers. Finding that root cause is first. Until then the film (the screen state per frame, 75 MB for a night 7 game) is a fallback only.
- Also ordered: try Unity's other compiler (IL2CPP) for speed, and a fair comparison of 10 games at once on each engine.

### Engine split: root cause and proof (13 Nov)

- Root cause: Unity's Mono keeps float sums and products at double precision in registers and rounds only when stored; .NET and IL2CPP round every operation as written. The games part at tick 27 by one unit in the last place of one enemy position; Mono ignores --optimize=float32.
- Proof on the same 30 games (Mono app against headless .NET): 19 end on the same night, none is the same game.
- IL2CPP build of the Mac player: 10 of 10 games (yassine, valley, seeds 1 to 10) end on the same tick and hash as .NET.
- Speed, the same 10 games, 10 at once: .NET 36.8 s, IL2CPP 84 s, Mono 325 s.
- Portable save (format 4): a state written headless on .NET loads to the same hash on both apps; IL2CPP then plays 600 ticks to the same hash as .NET, Mono drifts.
- So with IL2CPP as the shipping build, one record serves saves, replays and tournament games: commands plus portable checkpoints. Waiting on Yassine's yes to make IL2CPP the normal build (a build takes about 4 minutes against 20 seconds).
- **Decision (Yassine, 13 Nov): the game ships on IL2CPP.** Same results as the tournament, rules 3.9 times faster. Cost: a build takes about 4 minutes. The Mono build stays only as a side target for comparison.
- The explainer page docs/how-the-game-runs.html is his notebook of what he learns during the project; each lesson is added there.

## 13 Nov: work goes by release (Yassine)

Decision: we stop rebuilding the game after each fix. Reports are queued, workers fix them in files, and the game is rebuilt only at a big milestone. Workers may still run headless checks; no `make mac` until the release is called.

### Queue for the next release

- Window starts small then jumps to full screen, and the picture is not sharp. Seen in the log of his 16:54 run: the app boots at 960 x 540, then goes full screen with a surface of 3456 x 2168 while the screen is 3456 x 2234. Wanted: full screen at the true screen size from the very first frame, nothing small first. Owner: shift-world.
- Flames on burning units were never drawn (marks set before the marks layer existed). Fixed in files by shift-world, waits for the release build.
- Replay viewer: seek to the end fix, in files, waits for the release build.
- Screen, his wording: "something that makes sense and works all the time. At each resize, it should check the resolution and fix it." The frame cap routine compares the size and mode with what macOS gives every frame and fixes any difference. Root cause of the soft picture: the notch, full screen is 3456 x 2168 and we forced 2234. Owner: shift-world.
- Replays list: rows did not show which game is which (20 rows "yassine on valley: night 4"). Each row shows the seed, the night and the reason it was picked, playable games first. Owner: shift-ui. Stale replays from an older version were moved to the Trash on 13 Nov.
- Music: "The type is perfect, just more". More tracks of the same style for day and night, rotating. Owner: shift-sound.

## 13 Nov evening: the bot that plays like Yassine must plan (his review of the replays)

What he saw in the yassine bot's games and rejects:
- It collects wood through the hero. Wanted: lumberjacks and sawmills feeding the storage or the main base by belts; the hero only helps at the very start.
- It treats towers like belts (chains resources through them). Towers are not belts. It must learn to lay good belt routes.
- It builds walls and a router in the middle of nowhere, with no use.
- Its towers are badly placed, far from the best spots to shoot.

What he wants, in his words: "an algo that would properly understand resources. I want it to play like in chess and guessing what's next."
- Collect the needed wood first (lumberjacks and hero), then hook lumberjacks to sawmills, not raw wood to the storage: planks make everything cheaper, give more ammo and are the base of many things.
- With 2 or 3 sawmills it must know how many planks it gets per minute, so what it can build and own before the end of day 1.
- Tower and wall placement learned from where the enemies come: simulate the wave, find where the best wall is and where towers shoot the most.

Design sent to shift-sim (planner bot, personality "planner", the yassine dials stay as a comparison):
1. Look ahead with the real game. The sim plays a 20 minute game in about 7 seconds and its state can be copied. At each decision point the bot copies the state, tries a handful of candidate plans, plays each forward to dusk (economy) or through the night (defence), and keeps the best. Same idea as a chess engine, using the game's own rules as the board.
2. Economy by rates read from content: wood per minute per lumber camp, planks per minute per sawmill, costs. The plan is a build order with a forecast (planks owned at dusk of day 1), and the forecast is checked against the played result.
3. Belts: a building site is chosen to make the total belt length short (camp to sawmill to storage or towers), routes from the game's own RouteBelt, towers fed from junctions, never chained through each other.
4. Traffic map for defence: play the coming wave with no defence on a copy and count how many enemies cross each tile. Walls go on the narrowest cut of that traffic between the spawns and the fire. Towers go where the most enemy seconds fall inside their range, high ground first. Candidates are then compared by playing the night.
5. Every placement needs a purpose: a wall must sit on the traffic map, a splitter must feed two users, or it is not built.
Measured against yassine and newcomer on the valley: nights reached, planks at dusk of day 1, belt tiles per item delivered, tower damage per tower, walls never touched.

Added by Yassine the same evening:
- The bot's hero cuts the trees its own lumberjacks are working, leaving them with nothing. The hero must never gather inside a lumber camp's reach.
- Its towers are not set beside a router or belt. A tower spot is only valid if a belt or junction can feed it cheaply.
- Order of thought he wants: first find the best place for the wall (the shortest wall that closes the enemies' path). Enemies stop at the wall, so towers get to shoot longer: the score of a tower spot is the time enemies spend inside its range, counted with the wall in place (trajectory plus the wait at the wall). Towers must reach the wall and be out of danger: up on the canyon, not on the ground. The whole map can be scored that way once.
- Helpers that check automatically, all the time: a tower that is empty, a tower or building connected to nothing. The game already knows these (idle reasons, no_output, HoldFire): the bot must read them and repair.
- Production is built as whole blocks (camps, sawmill and every belt leg routed before anything is placed) and proven by playing a copy one minute forward; a block that does not deliver is repaired once from the game's own reasons or moved. His words: "He has 3 sawmill but badly connected."
- Several layers of walls, and the bot rebuilds its walls every day.
- Economy cap for the bot: at most 8 lumber camps and 4 sawmills, "more than enough planks".
- Every building's status is the bot's feedback: it reads each idle reason and repairs.
- His suspicion: placing something beside an existing belt or building makes the old things re-link ("adding new stuff next to another might cause previous things to move, which I believe broke many things"). The bot compares links before and after each placement and undoes one that changed anything old. The cases found are also reported as possible game rule problems for a human player.
- The bot prefers protected building sites: a wall between the building and the monsters.
- No idle workers: an idle producer means something is wrong and blocking; the bot clears the cause or re-sites the building.

### Queue for the next release, added 13 Nov evening

- Refused clicks are kept (Yassine: yes). A side table beside the run log, never in the command record: tick, what was tried, where, and the reason shown to the player. Both kinds: clicks the screen blocked (red ghost) and commands the rules refused. Purpose: see where a player struggles. Owners: shift-world (bridge, run log), shift-ui (the blocked clicks).
- mac_smoke.py now saves and restores his window settings (it left a 960 x 540 window before his launch). Fixed in files.
- Belt out of a building (Yassine, playing the 18:51 build, valley seed 2): the ghost showed the belt entering the building, the built piece came out straight and not connected. His run log shows the struggle: the same belt piece at (-5.5, -50.5) side 2 placed 6 times and removed 5 times between ticks 475 and 899, beside his second lumber camp at (-7, -51). Two things:
  1. Bug: what is built must be exactly what the ghost showed.
  2. Design he wants: "if I press on a building, we clearly have a feedback it did click there, like green zone around it to distinguish easy from the others and then I drag to connect to an existing belt or not and it draws it properly going out the building connecting the best way it can. It's ok if I click next to it that it doesn't automatically connect it in, otherwise it might lead to error sometimes." So: press on a building = that building lights up green as the belt's start; drag = a belt drawn out of the building by the best route to where the drag ends (joining a belt there if it ends on one); a press beside a building starts a plain belt that does not join the building by itself.
- Sounds asked by Yassine: an enemy hit by an arrow, an enemy hit by the sword, and the sword's swing. Owner: shift-sound, choice page first.

## 13 Nov evening: quick builds to iterate, the exact engine only for replays (Yassine)

Decision: to iterate fast we build the game in quick mode on the old engine (Mono, `make quick`, played with `make play-quick`). The exact engine (IL2CPP, `make mac`) is built only when replays matter for the tournament. In the quick build tournament replays are greyed.

The belt gesture is the same at both ends: what he said for the start (press on a building, it lights green, drag) is true for the end. When the drag ends on a building, that building lights green and the belt is drawn into it by the best route.
- Drawing a belt from or over an existing belt must always work (Yassine, shot /Users/yassineboujida/Desktop/hollowtide-shots/hollowtide-2026-11-13-20-33-16.png : a drag started on his existing belt at (11.5, -34.5) going up is all red with "That is a wall of trees"). His words: "when I start from an existing belt, it tells me red, I should be always able to overwrite a belt to straighten it or anything". Rule: a belt drawn over belt tiles replaces them (direction and bends as newly drawn). Only tiles that truly cannot hold a belt are red, the rest of the line is placed up to there or shown placeable. The words "That is a wall of trees" were already rejected on 12 Nov and are still shown. His run log shows the struggle: PlaceBelt from (11.5, -34.5) upward 4 times between ticks 8237 and 8974.
- Belt shapes got worse (Yassine, shots hollowtide-2026-11-13-20-41-10.png and -20-41-13.png in /Users/yassineboujida/Desktop/hollowtide-shots ): "it doesn't build the belt like it should. In the nice way it used to." In the shot a belt from the iron forge makes a useless U beside the trunk and the next try is refused with "Crosses your belt, use a junction". His log around ticks 17561 to 17775: four Removes, PlaceBelt (3.5,-9.5) (3.5,-6.5) (5.5,-6.5), then a junction at (3.5,-9.5). Wanted: the belt drawn the nice way again, joining the trunk cleanly where the drag ends. Find what changed since the build where it was nice (9 to 11 Nov) and restore that behaviour.
- Belt drawing rule (Yassine): "the build of the belt should follow as close to what I do with the mouse, if that's impossible then only propose a different route". The line follows the pointer's path tile by tile. Another route is proposed only when the path he drew cannot be built.
- A junction refused on a belt (Yassine: "I can't build the router", shot hollowtide-2026-11-13-20-48-03.png): a junction placed on a belt tile beside a building is red with "Something is in the way. Feeds the belt, fed by the building". Wanted: a junction can be placed on any belt tile of his, the belts and the building beside it stay linked as they were. The words are two messages glued together and say nothing useful. Seen in the same shot: the "Tonight:" line is wider than the screen and is cut on the right; the sky above the map is black.
- Building at night (Yassine): "The zone of building of the hero during the night should be very small, like his range of bow". At night the hero's build zone shrinks to about his bow range around him; by day it stays as it is.
- Kiln with nothing coming out (Yassine, shot hollowtide-2026-11-13-20-54-11.png): crystal kiln at (1.5, 19.5), placed at tick 28588 with rotation 180, output 10 of 10, "Idle: no way out", while a belt lies right under its output arrow. The card also says "nothing to fire" (tower words on a maker) and shows "Output full" beside "7/min".

## 13 Nov evening: deposits and mines (Yassine)

- Several mines can dig the same deposit (already true: each digs its full rate). Decision: at most 4 mines per deposit.
- For now every mined deposit is unlimited (stone too). Trees keep their amount.
- Clicking a resource shows what is left in it, like a health bar: trees and rocks show units left, a deposit that never runs out shows it is unlimited.
- Selecting several units (Yassine): show their picture first, one per kind with the count, name small; "visuals instead of reading".
- Hero click on an enemy still walks (Yassine, 13 Nov, reported first on 11 Nov): "When I click on a mob with the hero, it is still a click on the floor and not to target it". His game: 147 HeroMove, 0 AttackTarget over 6 nights. A right click on a seen enemy must order the hero to attack it, selected or not, with an attack cursor before the click.
- Night 7 big enemies (Yassine, shot hollowtide-2026-11-13-21-06-34.png): "they are buggy and too tanky". Five or six big enemies stand packed on one spot at the foot of the cliff by his second wall. shift-sim replays his game to say what they do and gives the numbers; the balance call is his.
- Winter roofs (Yassine): "why during the winter all building have a roof. I don't like that". Buildings keep their normal look in winter; no cap that hides what they are.
- Belt drag, second pass (Yassine on the 21:15 quick build): following every tile overfits, above all when going backward to erase. His idea: "keep the last turn as true and then you see what we try to do next". Built as committed corners plus one live leg: the leg from the last corner to the pointer is straight or one L; a corner is committed only after 2 tiles on the new axis; a one tile wobble is ignored; going back shrinks the leg and passing behind the last corner removes it.
- Winter look, second word (Yassine): "all the buildings and unit with some snow residuals on them to show it's winter". Patches of snow on the up facing parts (roofs, ledges, tower tops, shoulders, heads), about a third covered, the thing's own colours visible between them. Not a slab.
- Wall up a cliff (Yassine, shot hollowtide-2026-11-13-22-37-22.png): he had to continue a wall from the low ground up onto the high ground "otherwise we can pass", and the joining piece is drawn as a slab tilted up the cliff: "it looks weird going from the floor up to upstairs". Wanted: a wall ending at a cliff seals against it (no squeeze past), and a piece between two heights is drawn upright, never slanted.
- Mason joined to the belt in front refused with a wrong reason (his refused log, ticks 4428 to 4511: PlaceBelt (3.5,-60.5) to (3.5,-59.5), "Lines run north, south, east or west only"). A line out of a building ending on a belt's side joins it.
- Belt over belt, decided (he hit it again at ticks 12366 and 12412 of his 22:23 game): a line running along existing belt tiles replaces them as drawn. A line cutting one belt tile straight across stays a crossing (router or bridge); that part is my pick, he has not answered it.
- Arrows stuck on a belt with routers (Yassine, quick build, night 6, shot hollowtide-2026-11-13-22-52-44.png): "I set routers all over the place and it won't work, the arrow is stuck there". Unloader "no way out", its belt packed with arrows that do not move, towers at the end of the line red beside the full belt. shift-sim replays his game to find the head of the jam.
- Distance on buttons (Yassine): the live distance shown on a button flickers while the hero runs. Remove the number. Too far = the button is grey; a click on it says clearly "The hero needs to be closer".
- Router on a corner of a belt blocks the line (his own fix at ticks 28636 and 28658 of the 22:23 game: removed the junction, placed a plain piece at (-11.5,-6.5)). A junction on a bend must keep the bend.
- Routers and belts beside them (Yassine): when he adds a router, the belts next to it do not always bend to it and he fixes curves by hand; but he does not always want belts to adapt. His rule: "if the belt isn't properly connected to some other things, it could be attached to the router nearby". So a belt end that is open (feeds nothing, or is fed by nothing) and touches a router joins it; a belt that is already properly connected at that end is left alone.
- Loading a save (Yassine, quick build 23:09): Continue on his night 7 save replayed the whole game because the save's snapshot was refused (PlaceBelt gained two fields), with no way to cancel. Wanted: a snapshot survives added fields; loading shows what it is doing with progress; Escape or a Cancel button returns to the menu; a replay never overwrites the save; a replay that ends differently from the save says so.
- Errors reach the coordinating session by themselves (Yassine): the game writes every error, caught or not, to ~/Library/Logs/hollowtide/errors-inbox.jsonl ; the session reads it at each wake and gets it fixed unprompted. Cause of the day: a draw step threw every frame for a whole game (the landing flash lights destroyed by a restart), unseen until he felt the lag.
- Version on screen (Yassine): "where can I see the version of the game? make it clean in game and in the menu". The start menu and a corner of the game show the build's date, time and kind (quick or full). `make play` opens the newest build since 13 Nov evening (he played the 18:51 build for an hour believing it was the 23:09 one); `make play-full` opens the exact build.
- Full screen: he could not leave it. Cause: today's screen guard forced the mode. The guard now corrects only the size; his choice of window or full screen is kept and remembered.
- Belt lab (Yassine): "Let's have a map empty but with just reprs of the belts working maybe with a mine on one side and storage. that's all". A flat test map with a few deposits on one side and a storehouse on the other, no enemies, free building, a big pile. For him to try belts, and for our belt checks.
- A side join must be visible: joining a lumber camp to the side of a belt changed nothing on the belt's look, though the camp started producing.
- 23:09 quick build, from his logs: every drag was sent as a straight two point line (bends dropped); "No output" when a second maker is dragged onto the start tile of a belt.

## 14 Nov: the night 7 golems, numbers for his call (shift-sim replay of his 13 Nov valley game, tick 38327)

- They were golems, not shield husks. Wall breakers: 140 damage to buildings every 3 s. Two were hitting the last piece of his top wall from both sides, three waited behind for lack of room. Bodies do not overlap in the rules (radius 1, about 2 m apart); the model is drawn bigger than the body, so they look stacked.
- Health 600, 851 at night 7 (wave scaling x1.42). No armour, no shield.
- Immune to physical, pierce, fire and frost. Holy halved, rock x2, lightning x1.5. So stone arrows, iron arrows and the hero's arrows do 0: all 81 of his arrow towers were useless against them, and nothing on screen said so.
- Only one catapult was in range: 80 per hit, one shot every 5 s, about 53 s per golem, about 4.5 minutes for the five. A runner at night 7 has 43 health and dies in 2 arrows.
- Options: (a) immunity to physical and pierce becomes a 75 percent cut (stone arrows 6 per hit, about 140 hits), fire and frost immunity kept; (b) keep the immunity and say it (hover, wave warning); (c) draw the model at its body size or grow the body to the model.
- Open question to Yassine, also 14 Nov: a building feeds a belt tile that touches its giving side (built behind World.BuildingsFeedBeside, off).
- Night build zone, built (sim 84e85c0): 40 tiles round the hero by day as before, 9 tiles at night (the bow's range, hero.json "nightBuildRadius"). Outposts unchanged. Old games keep the day circle at night.
- Wall ending at a cliff: already sealed in the rules (tests added, sim 6267401). Walking enemies never go round walls, they walk straight and break what they meet.

## 14 Nov: Yassine's answers on the decisions page (docs/decisions-2026-11-14.html)

1. A building next to a belt: yes, but only for a belt going the right way. His drawing: "M ----" (the belt starts at the mine and runs away from it) flows by itself. "M |" (a belt passing across in front of the mine) does not connect by itself. If he drags from M onto that crossing belt, the game joins them and corrects the belt's look with a curve.
2. Golems: both (arrows do a quarter damage, fire and frost still immune) and it must be clear: clicking a golem shows what it resists; an arrow that hits it plays an effect on its skin that shows it resists, and a different hit sound, like an arrow breaking.
3. A greyed button clicked when the hero is too far: the message and the hero walks there and does it. And every refusal gets a sound. When the reason is the hero's distance (not a lack of wood or anything else) it has its own feedback: the hero says something like "I am too far", or "I am down, wait for me" when he is dead.
4. A belt drawn straight across another: not understood ("Is it the bridge belt?"); explained again in chat, stays as today until he says.
5. Enemies queueing at a wall: keep the fix.
6. Coal: several mines per deposit is enough, no charcoal burner. His wish for later: higher level buildings should need more complex things to build, or depend on more things.
7. Night build zone of 9 tiles: fine. "Make it the night size for winter": in winter the zone is the night size by day too (my reading, told to him).
8. Belt corner threshold: he asked what a wobble is; explained in chat, stays at 2 tiles.
9. Hero speed 12 m a second: keep.
10. Wooden wall falling in about 15 s to a pack of runners: fine.
- Hit sounds picked by Yassine on docs/sound/combat-sounds.html : A1 (arrow hit), H3 (blade hit), W3 (swing).
- Item 4 answered: "Keep as it is. Do the bridge automatically, router is done by hand." A belt drawn straight across another makes a belt bridge on the crossing tile by itself; a router is always placed by hand.
- Item 8 answered: the 2 tile corner threshold stays, to be tried.

## 14 Nov: the belt principle (Yassine)

"I want a maximum that building new arrangement next to existing belts, router etc doesn't perturbate them. It has to be voluntary to actually change existing things. So others just get around for the new stuff."

Rule above all the belt rules: placing something new never changes what already exists (its links, its direction, its bends, what feeds it) unless the action is aimed at that existing thing: pressed on it, released on it, or drawn over it. Everything else adapts to what is there. The exceptions he asked for himself stay narrow: a loose belt end (connected to nothing at that end) joins a router placed against it; a building feeds a belt that starts at it and runs away from it.
- Refusal sounds picked by Yassine on docs/sound/refusals.html : B4 (the resisted arrow), R4 (the refusal sound), all four "too far" lines, and for "hero down" his words "D0,1,2".
- Look checks on the 11:55 build: the black band past the map edge is the fog sheet painting everything outside the map black, not the sky colour; fixed in files for the next build. Snow patches still unverified (the check never reached winter).

## 14 Nov: old saved games are dropped (Yassine)

"I don't care that old games aren't valid, don't try to fix that please. Just remove the old games once they don't match the version."

A saved game whose sim or content stamp differs from the app is deleted at launch and Continue is not offered. No effort goes into loading old saves in a newer version.
- Reported in play at 14:00: a belt dragged out of a building toward an existing belt lays a straight stub; he wants the best route that joins it, replacing belt on the way. With sim and ui.
- Reported in play 14:00 to 14:10, with sim and ui: (1) a line released on a building stopped short at two trees with no words, then looped around; rule: his path up to the blocker, then the shortest way around to a free input, and words when no route exists. (2) "I would have wanted it to not try to overwrite the existing one but to create one on the side... there are multiple entry to the hearthfire": a building to building line avoids existing belts and goes to another free input; it runs over or joins a belt only when he aims at it. (3) Asked him: one click removes a whole belt line.

## 14 Nov: his builds become tests, and hold to remove a belt line (Yassine)

"I trust you to take note of all the build I try to do, and you can reproduce each of them now on the belt map, see them fail to create in one go what i want and in future version, see them work fine and that would be a headless test to pass."

Every belt gesture he reports becomes a case in a headless suite (layout before, his one gesture, the result he wanted), shown failing on the build he played and passing after the fix. It covers the whole path from press to laid belt (ui route code and sim).

"If I start removing a belt and I stay press, i want it to delete all the belts connected to the belt we are currently removing, no other building or other side of belt."

Remove tool: press and hold on a belt removes every belt tile connected to it, stopping at buildings and routers, which are never removed by it. A short click removes one tile.
- 14 Nov in play: "When I drag from the sawmill to the base, I want to be able to select the end where it would enter... there are 4 entrances and by moving my cursor I should see it moving around." A belt dragged onto a building with several inputs enters by the free input nearest the cursor; the ghost follows the cursor; release lays what the ghost shows.
- 14 Nov in play, shot 14-04-59: runners climbed the left cliff of the right canyon beside his wall, and bodies at the wall overlap the planks ("the wall should have a hit box"). With sim and world.
- 14 Nov in play: "He should stop being stuck by building, he should move away." A building placed or moved onto the hero or his units makes them step out to the nearest free tile; the building is never refused for it.

## 14 Nov: what he draws wins over routers (Yassine)

"The ghost showed it will work where I want and then it did not, it went the other way because the router took priority. The priority is always how i set things up, link a belt to another one. Then if sometimes I did not link it to anything, you can check if a router or house can take it. And still like that, I actually should expressly set my mouse towards it."

A drawn belt flows from press to release, always; no router or building next to it flips or re-aims it. Its ends link to what he pressed on and released on. An end left on open ground joins a router or building only when his mouse was aimed at it. This narrows the morning exception (a loose end joins a router placed against it): the router takes the end as it flows, never reverses it. The preview and the result are one computation.
- Also in play: routers at his arrow towers jam (shot 14-13-09: full belt up to a junction holding 0, four towers empty); "just fix it". Wall piece stretched up the cliff face (shot 14-10-09): world fix b6d216f in files, sim to cut wall legs at the cliff foot.
- 14 Nov in play: "the router rules do not update if i add new belts around. It should." A router re-reads the belts touching it whenever one is laid, removed or replaced: drawn into it is an entry, drawn out of it is an exit. No re-placing needed.

## 14 Nov: the list of his builds to reproduce (HisBuilds)

Yassine: "Please note all the examples and reproduce them. They should pass after your fix." Each line is one case: reproduced headless from his run log, must fail on the build he played (quick 11:55, sim c7d278a) and pass after the fix. Run log for all: ~/Library/Logs/hollowtide/runs/2026-11-14-135512-valley.jsonl (valley seed 4). Cases 1 to 11 are belts and routers, 12 to 16 are other things from the same session and get their own tests.

1. Camp to belt beside it (ticks 1572, 1704): press on the lumber camp, one tile out, turn into the start of an existing line. Wanted: joins with a curve. Got: a one tile stub.
2. Sawmill to combiner past two trees (3106): line released on the combiner, trees on the drawn path. Wanted: his path up to the trees, then around to a free input, in one go. Got: half a belt, no words.
3. Loose end to the combiner 3 tiles away (3248, 3319): Wanted: the short route (what he built by hand at 3680, 3724). Got: refused once, then a loop around two buildings with a doubled back leg.
4. Combiner to Hearthfire with his old line in the same column (3821): Wanted: a new line beside it into another free entry, old line untouched. Got: laid on top of the old line.
5. Sawmill to Hearthfire, choosing the entry: the entry is the free one nearest the cursor, the preview moves with the cursor. One press, four cursor spots, four entries.
6. Routers at the five arrow towers (9742 to 11407, shot 14-13-09): Wanted: the one line feeds every tower. Got: a full belt up to a router holding 0, four towers empty.
7. Router goes stale (same place): belts added or changed around a placed router must be picked up without removing and re-placing it.
8. Drawn direction wins (12299, 12371, 12433): a one tile belt next to routers. Wanted: flows the way he drew it, as the preview showed. Got: flipped by a router.
9. Unloader, one tile out then west into the line (12652 to 12828): Wanted: an L out of the unloader into the belt. Got: a one tile stub, four times.
10. Mine, one tile out then onto a line starting on that tile (15959): Wanted: joins and bends. Got: a stub, then a router by hand.
11. Hold to remove a line (3390 to 3485: 22 single removes): press and hold on a belt removes the connected tiles, stopping at buildings and routers.
12. Lab cases of 13 Nov 23:37 (run 2026-11-13-233736-test-belt-lab): the side lumberjack joining a line, mine to belt.
13. Hero trapped by a moved building (7080, then seven identical walk orders from 7402): he steps out by himself; an order he cannot follow says why.
14. Wall leg into the cliff (9445, shot 14-10-09): the wall stops at the cliff foot, nothing on the face.
15. Runners up the left cliff of the right canyon beside the wall (night 1, shot 14-04-59): no enemy changes height off a ramp.
16. Runner bodies overlapping the plank wall (same shot): bodies stack in front of the wall.
17. Preview red past a second mine (16220): a line from in front of the mine at (8,33) west along y 31.5 past the mine at (5,33) into the forge. Wanted: no red for passing in front of a building he did not aim at; any red says why in words. Got: red from the second mine on, no reason shown.

## 14 Nov: move or copy a group of buildings (Yassine)

"When i select a group of building, I want to be able to E edit so move them all with the belt in between them or copy the same."

With several buildings selected, E picks the group up as one piece (buildings, routers, the belts between them) to place elsewhere; a copy action stamps the same arrangement again at normal cost. After the belt fixes.
18. Zigzag along towers (his wish at the end of the session): "1 tile is annoying all the time but not when I need it... if there is nothing around then it is a long automatic one, but if there is a building nearby, we have to be more precise so we can have the 1 tile bit." A turn locks after 1 tile when the pointer or last corner is within 2 tiles of anything built or blocking (building, tower, router, belt, wall, tree, rock, cliff or water edge), after 2 tiles in open ground; once one 1 tile turn is made in a drag the rest stays precise; resting a quarter second on the side tile also locks it.
19. Mine onto a line first tile, the look (15:10 build, run 2026-11-14-151319-valley tick 7649): the mine feeds now, but the tile it enters is drawn straight. Wanted: when the only thing entering a line first tile comes from the side, that tile is a corner and is drawn as a curve.
20. Two mines side by side (15:10 build, same run, ticks 12924 and 13055, shot 15-24-57): the first mine line ends on the column the second mine line then runs down. Wanted: the first line merges into the second, and a router dropped on the meeting tile is accepted. Got: router refused with "Cannot cross here".

## 14 Nov: routers get a deep review, and smooth logistics (Yassine)

"Sometimes on the router, I see it going right and then teleport to go to the other side of the output router. I think the routers have a lot of problems, send an agent to review deeply them and tell how it works now and how it should work. Also I want the materials to go smoothly on the belt and router like a properly managed logistic."

A read only review agent (Opus) is on the routers: how they work now, the defects, how they should work. Goal for items: continuous motion through belts and routers, even spacing, no jumps, fair and predictable splitting.
21. Drawn line replaced the head of an existing belt (15:10 build, same run, ticks 19938 and 20020): "the ghost went over and overwrote an existing belt. that is exactly what I do not want." Rule tightened: a drawn line replaces existing belt tiles only when the drag was pressed on that belt or released on it to join; running along it with the mouse no longer counts. Otherwise the old belt is an obstacle: bridge across, go around, or stop with words.
22. Unloader feeding a router from a distance (15:10 build, same run, about ticks 19749 to 22300, no shot): nothing may pass between two things not joined by visible belt tiles. Invariant test over every fixture.
23. Router among four catapults does not offer its west side (15:10 build, same run, tick 26973, shot 15-39-47). Wanted: a router offers every side where something can take what it carries (building input, belt flowing away, another router); a side that cannot take says why.

## 14 Nov: performance is tracked always (Yassine)

"Add the logs about memory and cpu usage everywhere so we can track for future etc and always add them. And I want to see in game some numbers somewhere (I can activate or deactivate through some options) to see the actual perfs of important metrics to track. And that you are able afterwards or even during a game to aggregate and draw some beautiful dashboard that gives us the evolution of things and also eventually figure out the root cause of bottlenecks."

Three pieces: (1) every build and tool run writes a perf file beside the run log (frame time, sim step, where the time goes by part, memory, CPU, counts, saves and relinks); (2) an in game panel of the main numbers, off by default, a switch in the options and a key; (3) a dashboard generated from those files, during or after a game, showing how things evolve and naming the likely bottleneck. Reason: his long game of 14 Nov slowed down in winter with the game at 3.1 GB of memory, and nothing was measured.
- 14 Nov evening, on the belts and routers page: "I agree with the approach." The proposed router model is a go (rules level 9): exit chosen once in the middle and kept, continuous motion, exits take turns with full ones skipped, router pairs: first placed feeds the second, a belt between them overrides. Cheap scaling shortcuts first (skip empty or blocked tiles, relink only around a change); lines instead of tiles only if measurements ask for it. He also wants the page to explain the algorithm and the maths, and a measured run from the snapshot of his slow winter game.
24. Units cannot walk on the frozen lake in winter (his winter game, valley; "it is a bug"). By design enemies, the hero and his units all cross the ice. To reproduce: walk orders onto and across each lake in winter, at the freeze tick, and a rally point on ice.

## 14 Nov night: the slowdown measured, and his fix (Yassine)

Measured on his own winter save (tick 33858, day 7, by day): 1290 to 1383 enemies alive on the dead soil round the two rifts, and one function, FindSmash, is 95 percent of the sim step (67.6 of 71.4 ms on .NET): every idle roamer walks every wall, building and belt piece on the map each tick, 1383 x 875 checks. Belts cost 0.03 ms.

"Do we not have that map built that we use for the tower? To check what is around. Can we not reuse something like that?" Decision: structures go into the same kind of bucket map as units and enemies, and FindSmash asks only the squares around the enemy; every other full list scan on a hot path gets the same treatment.

Open, his to decide: the pile itself (monsters on dead soil survive the day and never thin out): march at dusk, a cap per rift, or both. Asked for a stress run: his map, last night wave doubled, cap raised to 4500 (make perf-stress).
25. The slope (19:24 build, valley, ramp near (20,-42)): "the enemies go under, they went under earth somehow. When I build wall on that slope it builds on level 0 (down) and level 1 being up. But we should have something like 0.3." Bodies and wall pieces on a ramp must stand on the drawn slope at their own position, not on the low or the high level.
26. On long belts the preview does not match what is built (19:24 build, run 2026-11-14-192516-valley, likely ticks 6130, 6346, 1023): "what is built is not bad", but what he sees when he lets go must be what is laid, tile for tile. His 6130 line also came out with four 1 tile jogs on a long straight drag.
27. Arrows stuck at a router (19:24 build, router model level 9, run 2026-11-14-192516-valley about tick 19700, shot 19-43-20): a full belt of iron arrows stops at the junction at (10.5,11.5), card "0 of 3 inside", towers beyond empty. To find: dead exits (then the card must say why) or a fault in the new router model.

## 14 Nov night: objects are reused, never created and destroyed while playing (Yassine, restated)

"Did we not say we MUST reuse object always and not create / remove?" Yes: the contract (docs/CONTRACT.md section 2b and docs/PERFORMANCE.md) asks for pools and pooled renderers. The rules code and the world drawing follow it; the feel effects (the item passing through a maker, ammo racks, worker figures) and the placement preview did not, and leaked: drawn objects 362 to 3417 in 23 minutes of his game, frame 34 to 38 ms.

Rule, for every session, checked by the build: while a game runs nothing is created or destroyed per event. Every visual comes from a pool sized once, is hidden when not used, shares its material (colour through a property block), and is drawn instanced where there can be many. The smoke fails if the count of drawn objects or materials keeps growing over three minutes of play.

## 14 Nov night: flame tower against pyromancer, to think about (Yassine)

"The fire towers are useless, they consume 1 coal per shot, and they shoot so fast that they end up empty almost all the time during the night. While a pyromancer cost so cheap and attack non stop and cost nothing after. We need something different. Maybe the flame tower could have a bigger zone when it hits. Pyromancer should cost more than just 2 coal. Maybe 10 or 20 or something like that, let us think about it on the side."

Not decided. shift-content is gathering the numbers (coal per minute, damage per coal for each) and two or three options.
- Case 27 corrected by him: the stuck router is the one at (13.5,17.5), head of the arrow tower column; removing and re-placing it (ticks 19957, 19988) made it work. A stale router under the new model.

## 14 Nov night: window checks run in parallel (Yassine)

The checks that open the game run two or three copies side by side, each with its own log and data folder; only the measuring runs stay alone ("there are not many that need that, they can be isolated, plus usually they fit in 1 core"). The one copy at a time rule of 6 Nov is to be re-examined with the freeze investigation before the first parallel run.

## 14 Nov night: the camera never jumps to the hero by itself (Yassine)

"There is something annoying which always bring me back to the hero while I play or place thing. Stop that. But have the hero icon on the top left maybe so that we can click on him to select him or double click to move to where he is and attach the camera until we move it. We should have a shortcut, maybe h if not taken for the same thing."

The camera moves only when he moves it or asks. Hero portrait top left: click selects, double click centres and follows until he moves the camera. H does the same; Shift+H stays Recall. His sentence about registering a team with Ctrl plus a key was cut off: asked.
- 14 Nov night, after the measured resume (19:57 build: no more growth, but 30 frames a second from 3000 to 5800 draw calls): "go for that opti, draw by batch for all." Everything that can appear many times is drawn in instanced batches with shared materials: building parts, wall pieces, outlines, worker figures. Target under 1000 draw calls and 60 frames a second on his day 5 save.
- 14 Nov night, first batching step measured (walls and posts, build 20:22, his day 5 save): day view 5100 draw calls and 33 ms down to 950 and 16.8 ms; night unchanged (3000 to 5400 calls, 33 ms, graphics chip about 31 ms). Cause found by world: enemies are drawn in one tiny group per kind, pose, animation picture and tint, each three times (body, outline, shadow). His word: "since they do the same attacks and all, we can bake them or smtg right? For all of them I believe." So every enemy kind gets all its poses and animation pictures baked into one data texture, each enemy picks its own through per instance values, one draw call per kind. Enemy shadows stay only if the measurement allows.
- 14 Nov night, on enemy movement (Yassine): "the enemies walk too much in a line and smash themselves against the wall. They should avoid the side walls (the canyon). Maybe the portal should be even wider so that big group of enemy is not there on the map now and they appear as they come out of the portal. I want organized huge groups of enemies. The runners should run a little faster." So: (1) enemies keep off the canyon side walls instead of grinding along them; (2) a wave is not a crowd standing on the map: the portal is wider and the group walks out of it as it comes, in ranks; (3) groups march organized (ranks and files that hold their shape), huge; (4) runners a little faster. This also answers the pile of monsters waiting on dead soil: no waiting crowd on the map.
- 14 Nov night (Yassine): "And you can throw x3 the runners we used to have." Every wave has three times the runners it had.
- 14 Nov night, wall stand-off side effect (me, for Yassine to feel): held 0.4 m off the wall line, a crowd slides along the wall and strikes twice as many pieces at once (30 runners in file: 14 striking against 7, 91 blows in 15 s against 53). One piece alone falls as fast as before. Kept on purpose: it is the older "a crowd spreads to the pieces beside it" rule finally working, and it fits wide organized groups. Walls as a whole take more punishment per second.
- 15 Nov, after the batching (60 pictures a second on his day 5 save, all effects on): he sees no enemy shadows ("I do not see any enemies shadows btw"), and on the four times a thing is drawn (depth picture for soft corner shading, shadow picture, colours, outline): "I want to see each level alone and combinations etc so I can compare cause I am not understanding 100% what we are talking about." So the F4 panel gets live on/off buttons for each drawing effect in any combination, and "show only this pass" views, with the frame cost beside them. No effect is removed before he has compared.
- 15 Nov, rule for level 12 from his words of 14 Nov night (replaces the 10 Nov "the horde gathers by day"): no wave gathers on the map by day; a wave comes out at dusk through the wide portal, group by group, each group a block of ranks as wide as the portal that walks out row by row. Night leftovers at dawn shelter on the dead soil up to a cap per rift (100 by default), the rest burn; the sheltered ones march first at the next dusk. His day 5 save keeps its already gathered night 6 wave; from day 6 nothing gathers.
- 15 Nov, saves across versions (me, narrowing his 14 Nov rule "just remove the old games once they do not match the version"): a save from another sim, content or map version is now kept and offered when its saved state resumes on the current sim (old states resume under today's rules since sim ea301b3); it is deleted only when the resume fails, with a line saying why. Reason: his live day 5 game would otherwise have been deleted by the build that brings the enemy groups, after he was told it survives.
- 15 Nov, his build 28 (Yassine): "when a belt is passing near the output of a mine or building, and it is not connected to it, it is considered it and it outputs there. That is not what we want." Rule, rules level 13: a building feeds a belt only when the belt was drawn out of it, or when the belt begins in front of its output and runs straight away; a belt that arrives from elsewhere and turns away in front of the output is passing by and gets nothing. The same holds for inputs. Case 28 of his builds: his tick 13180 belt from the unloader turning west in front of the right sawmill.

- 15 Nov, the jam map (Yassine, in conversation): one new small map for the jam, different from the valley, that shows a bit of everything and that a newcomer solves or nearly solves on the first try; the game must be not too hard and quick to play. Shape agreed: (0) the game opens at night with everything already built (a lumberjack feeding a tower, some walls, one mage), the player only moves the hero and sees monsters hit the walls and the towers kill them; (1) day 1 already has mines and the combiner, wood very near and stone a little further so a longer belt is needed, and handling the hero well helps survive the night; (2) more walls (no soldiers yet) and more towers with stone arrows, one side held by the new towers, the other by hero plus mage; (3) catapult, and the ballista mast as the tower made for flyers; (4) the ox is the final boss. A small fire breathing boss with low health comes before the final boss, to push the player from wooden walls to stone walls.
- 15 Nov, wood and plank merged (Yassine: "go for 1, merge wood and plank to wood only"): "collecting wood to then only deal with plank is useless". There is no plank item any more, only wood. The lumberjack gives wood and wood does everything the plank did (walls, arrows, ballista bolts, costs, repairs). The sawmill goes away. The ladder is wood, then stone, then iron. No wood only first level.
- 15 Nov, balance (Yassine): reduce the number of runners a bit, "we barely have time to build during the day"; the day is not made longer. The enemy with a shield must be bigger so it is clearly seen.
- 15 Nov, Blender and Higgsfield for fancier 3D: parked by him for now.
- 15 Nov, map drawings: he asked for Codex (GPT image) to draw strategic layouts under our constraints, plus a theme and elements that make the map immersive and beautiful. Brief and drawings in docs/map/jam-sketches, driver docs/tools/codex_map_sketch.py
- 15 Nov, jam map layout: four drawings shown, I recommended layout 4 (autumn monastery on cliffs, short west road, long south east road ending in a straight stretch for the ox, giant stone saint), layout 1 (tidal hollow) second. He answered "go"; taken as go on layout 4. Drawing docs/map/jam-sketches/4-free-choice.png
- 16 Nov, jam map follow ups (Yassine): (1) length about 22 min is ok, "but we have to make the first 5 min amazing and understandable". (2) The Hearthfire becomes something different: a tall wooden main base that receives all the belts and stores, with several evolutions. (3) Wave sizes are enough for round 1; the opening attack lasts 1 min unless the hero comes and clears it fast. (4) Tutorial must explain the hero bow versus axe shift, showing where to press and the shortcut; same for the belt: show where the button is and a short drawn belt, with the B key shown being pressed. (5) Wave counts must be easy to set: in a config file read at restart, or in the game, where he sees the next round and changes the values. (6) The admin panel is too long: group it into chapters he can open or close.
- 16 Nov, main base (Yassine: "I like the idea"; "the fire can remain at the top or not be there at all, I do not really give a damn about that fire"): the Hearthfire keeps its rules (it already takes belts into the shared pile and has 5 levels bought with Grow) and gets a new look: a tall wooden main base with visible belt openings, one look per level (hut, hall, hall on stone base, tower, keep). Name unchanged until he gives one.
- 16 Nov, the jam game has no end (Yassine, design talk, "just a proposal, do not act on it, let us design"): "the game should not have an end. What I want is that the waves go increasingly powerful, demanding more and more resources to survive it". His proposal: first a wave from one side; the next from both sides, so the hero is used; then both sides from then on. After the 2nd wave a nerfed ox comes and destroys a set of wall, which leads the hero there, "so then they will understand how scary it can become". The next evening a slightly stronger ox on one side and a nerfed dragon on the other. This replaces "surviving night 4 wins" once he confirms.
- 16 Nov, wave designer page (Yassine, asked): a visual page listing every enemy as a card (hover: its stats plus the picture of the tower, ammo or hero weapon that kills it fastest; his examples: the hero axe and the catapult against runners because they come in groups, stone arrows one shot them while wood arrows need 2 or 3), and a grid with the waves as rows and the two rifts as columns where he places cards (the same card in several cells), with a proposal filled in that he can modify and save. shift-sound builds it, shift-content gives the counters table.
- 16 Nov, old games (Yassine: "Forget the old games plz"): games and saves from before the wood merge are no longer supported or chased. A pre merge save is refused with a clear line. Replays of his old games leave the build smoke test (they kept two builds red today); the smoke checks only the live content. Sim keeps its existing old game tests on the frozen content as they are, nobody extends them. This replaces the 15 Nov save rule for pre merge saves.
- 16 Nov, placeholders (Yassine: "placeholder should be ?"): anything without its own real picture shows a clear question mark tile, in the game and on pages, never another thing's picture. Found on the wave designer: the bosses showed the runner picture because the icon renderer had no boss case.
- 16 Nov, capacity (Yassine): "building and testing can take a max of capacity now that we have discovered the source of lag and freeze". No throttling of builds and tests. Kept: one Unity run at a time, the app is not replaced while he plays.
- 16 Nov, tuning waves by playing (Yassine): "I would like to play a game that I can easily wind back and change the next wave based on the design. I want to play, then see how I perform during the night, tweak the numbers and try the night again. Once I am happy with that wave, I go build the next day, try the next wave... Can we have it as dynamic as possible? Like both getting their numbers from a common db?" Built as: the sim keeps a snapshot at each dusk and a Replay this night command restores it with the wave from the designer page; a night result (base hp lost, time, kills by defence, what got through) is shown in the game and on the page per attempt; game and page share files in live/ at the repo root (status, results, command) plus the design file for the waves; a Save by day applies that evening with no restart; a lost night offers a replay in this mode.
- 16 Nov, measured counters worth knowing for the waves: a shield husk cannot be killed from the front by arrows, bow, sword, knight or archer, only fire works (flame tower, pyromancer); the ox charge kills the hero and a knight before they swing, so towers with stone arrows or the bow; the hero sword kills the ember drake in 19 s; a lone catapult kills 5 or 6 runners of 10 before they break it.
- 16 Nov, priority (Yassine): "Do not load test for now, we will take care of that later. For now let us polish". No perf or load runs until he says; belt scaling parked; workers spend their time on what he sees and touches while playing the abbey.
- 16 Nov, launcher (Yassine: "Just make it default to allow parallel"): a hidden test copy no longer blocks make play; make play-abbey goes straight into the abbey and, from the next build, continues its save.
- 16 Nov, pictures not words in the UI (Yassine): "Stop with the text, have it as backup / tooltip hover". On the hero box he wants the two weapons as pictures, both shown like an on/off switch, the unused one greyed and the used one in colour with a highlight; "same for anything similar". Every choice or on/off control becomes icon tiles with the chosen one lit; words and shortcuts live in the tooltip.
- 16 Nov, shortcuts (Yassine, agreed with my take): two keys for every buildable thing, the group number then the item number (1 then 1 the belt, 1 then 2 the junction), instead of one letter per thing. B stays for the belt and Tab for the weapon.
- 16 Nov, overflow junction (from his live abbey game): on a selected overflow the first way he set with R must show as the same yellow arrow as when placing, the other ways blue ("the yellow says that", no hollow arrows, not always visible). Bug found: a belt laid beside a junction after the junction was placed is not linked (card says "Idle: no way out"); removing and rebuilding the junction links it. Fix asked: any belt change beside a junction makes it work out its links again.
- 16 Nov, tutorials (Yassine): "let us complete the tutorial, I saw from the second one that you say collect 30 wood but we already have 100+ which is stupid. So make it smarter. One tutorial = one level teaching and we should have one about just manipulating the hero." Steps never ask for what is already done or owned; each tutorial teaches what one base level brings; a first tutorial teaches only the hero.
- 16 Nov, endless abbey confirmed (Yassine): he designs the waves by hand "up to the first winter. After winter, it grows by itself and we will have a leaderboard for the game jam. So we can host it in dynamodb or something low". No win in the abbey; the score is the nights survived. The growth rule after the last hand made night is content's afterLastNight (counts and strength growing, bosses in turn), tunable on the wave page. Leaderboard hosting not chosen yet.
- 16 Nov, leaderboard, DESIGN ONLY, nothing built (Yassine: "Only design for now"): he asked whether to take an email at the end of a run and confirm it, worried about a flood of fake entries. My proposal, not yet accepted: no email (it does not stop a flood, needs a mail service, is personal data under EU rules, and raters skip it); the game makes a hidden random id per machine, the player types only a name, one line per machine with its best score (nights survived, tie break on seconds in the last night and base hp at the last dawn); the server limits sends per address, hands out a ticket at run start and refuses a score that is too fast for its ticket, filters rude names; if the board is down the game carries on. Hosting open: Cloudflare (my pick, like Marmita) or DynamoDB on AWS. Seasons for his wave design: 3 nights each, summer 1 to 3, autumn 4 to 6, winter 7 to 9, growth from night 10; reaching the end of winter is about 45 minutes of play.
- 16 Nov, abbey paced by resource chapters (Yassine, "That sounds good" to my table; this reverses his morning call that level 1 already has mines and the combiner): wood only lasts one or two waves (opening, nights 1 and 2), then stone unlocks more things and counters (nights 3 to 5), then iron and coal (from night 6). The price to level up is high. Things that cost stone also cost wood where it makes sense. Shield husks only after the flame tower can exist. Four resources on the abbey: wood, stone, iron, coal; lapis, copper and silver after winter.
- 16 Nov, units and the rift, DESIGN TALK, nothing decided: he is unsure how units should work. Ideas of his: barracks that produce units as items come in, units attack by themselves, the rift has fixed defences; a night junction that only passes items at night so materials are not wasted; attack the rift with the hero and the army when ready; or waves always coming with the night much bigger and units clashing with them in a constant battle; conquering the rift as another way to win.
- 16 Nov, units and day enemies (Yassine, answering my objection): "if enemy arrive by day and we have automatic unit being built and sent one right away will counter that. So no need to pay attention to the attack." So enemies by day are acceptable when soldiers are made and sent automatically; the cost is resources, not attention. Not yet ordered as a build. First step he ordered: "prepare similar turret as we have but bone style. With the blue like the bosses", the enemy's fixed defences at a rift, art only for now.
- 16 Nov (Yassine): the admin panel gets pictures and tooltips too; the tutorial must tell that the hero can collect wood or mine by hand.
- 16 Nov, monster forms (Yassine): "On their soil, the monsters should be like during the night. Bigger, scarier (for now just show them slightly bigger). During the day instead of burning, they should be normal size, a bit less speed and dmg etc. just to see a delta vs the night. And we should have a full moon night every now and then where monsters are even a little stronger. And the blood moon which we already have I think. We should see a red aura around them or red eyes or something to distinguish. Of course all should be built before and have the blender mcp so you see what you build. And everything baked so that we save in graphics." Note: no blood moon existed in content or sim; it is new. Leftovers no longer burn at dawn.
- 16 Nov, belts overwrite, never join (Yassine, from his abbey game where a long line dragged onto another line's turning tile joined it): "Don't join, overwrite the turning one with a straight one. Like I said, the rule is that the new belt I build takes over whatever exists. It's up to the player to add the junction here." This replaces the 13 Nov side join rule: items pass between two lines only through a junction, overflow or router he places.
- 16 Nov (Yassine): the lumber camp costs 45 wood ("otherwise too easy to build so many"); a building shows its theoretical rate at full speed, not the live count; prices, hp and damage are edited in the content files and picked up at restart with no build.
- 16 Nov evening, from his abbey play (Yassine): the night ends when its wave is cleared, not after a set time, with 5 minutes as the cap ("I'd rather spot bugs and blocked char", so reaching the cap is reported as a finding with what was left and where; shield husks take damage from behind so they are killable). The day is 2 minutes, day and night lengths stay in content/seasons.json. One unit of ammo gives 3 shots (was 10 to 30), per ammo in buildings.json as shotsPerItem. The ballista is available from the stone chapter (level 2). The lumber camp costs 45 wood. Abbey map: a buildable plateau inside the south road's hook reached only by its ramp, the west rift further from the gate, more and richer stone, map slightly bigger. End of night panel: damage dealt per defence with its share of the total, and the hero must not show as Other.
- 16 Nov late (Yassine): level 2 costs 200 wood, not 300. "Also we should have attacks during the day." The rift never stops: "waves of monsters do not stop coming from the rift, during the day and the night. But the night they are scarier", and the game must explain that. It must also explain that the mage can be moved to defend the first wave. Day attacks are now ordered as a build (small day waves in the day form, the night wave stays the big one).
- 16 Nov late, height is a wall (Yassine, after the plateau was closed with rocks): "My point is never in the game can a unit go from floor 0 to floor 1 without the ramp ... it should act like a wall." A general rule on every map, not a fix for the abbey: the edge between two tiles of different floor level cannot be crossed by anything that walks, except along a ramp from its foot to its top. Rocks around a plateau are decoration only. My default: flyers (bats) ignore it.
- 16 Nov late, wood and stone depth (Yassine): level 1 is "pretty much just stacking up wood to pass it. And that is sad." Planks may come back "not to replace wood but to do some things with it". Direction: "the factory will give us resources to spend by upgrading / building and then manufacture the ammo and carry them to the front, where it is needed", with several options for the player. Liked: a stake field or trap, used once, impales a few enemies (a kind of shield), with counters (an enemy archer burns it with a fire arrow, shield enemies push it along and smash it against our wall, units or buildings); a brazier fed wood or charcoal with different effects, small range because turning night monsters to the weak form is very strong; a fletcher making arrows from planks. Chains should grow Anno style (simple sums early, then 2 of this, 3 of that, 1 of the last; 3 ore mines). Not decided: the full tree. Codex asked for more ideas on wood, stone and wood plus stone.
- 17 Nov, from his play of the 00:00 build (Yassine): day attack size "is ok". The mage should start slightly closer to the wall to fight all the monsters on it. The plateau is too steep: "The plateau can be less high and also the slope can start way before to be less steep." The selection highlight must take the size of the building by itself (the main base showed a tiny green area).
- 17 Nov (Yassine): one unit of ammo gives 6 shots, wood and every other ammo ("Make the wood give 6 arrows. same for the others"). Was 3 since 16 Nov.
- 17 Nov, from his night 3 (Yassine): enemy archers should shoot the walls too; they do too much damage, "nerf them a little", "even the hero dies super quick with the archers".
- 17 Nov (Yassine): the ballista must be available from level 1 ("to shoot things that fly more easily"); replaces the 16 Nov "from stone time". The tutorial must teach telling a tower what to focus: "focusing archer is super important, same with flying".
- 17 Nov, pace and wood age (Yassine): he wants gameplay with wood alone up to night 3 or 4 ("it has to have substance"): ballista, trap, volley tower and arrow towers. The stake trap is for big runner swarms like the volley tower, not for archers or shield husks; archers are answered by a lookout or simply an arrow tower told to focus them. One arrow maker should feed a good number of towers firing non stop. Towers should fall back to wood by themselves when better arrows run out. To speed the game up: wood 2 or 3 times faster and belts a little faster, all as numbers he tweaks himself (first set ordered: lumber camp 1 wood a second, belts 2.5 m a second). The ox charge tramples its own allies on the way to the wall, killing and pushing them aside.
- 17 Nov (Yassine): the level up needs planks ("It could need planks yes"). Planks return as an item made from wood by a sawmill at level 1, not replacing wood. Level 2 should come around night 3, not on day 1 at the faster wood pace.
- 17 Nov (Yassine): a tower whose store is full lets the item pass on down the belt ("B, so we can loop back to a storage"). Towers already hold every ammo they can use and fire the best one, falling back to wood by themselves.
- 17 Nov (Yassine): the build bar must not be a hand written list, "have a group based logic" (groups from the content file). A tower shows its range when clicked or hovered. The ballista is the anti air tower: a huge crossbow, twice the arrow tower one, built in Blender; it shoots slow, one shots bats and the other flyers, and its bolt pierces up to 5 enemies in a line, "so it eliminates swarm quite well".
- 17 Nov (Yassine): the ballista reloads slowly, "like 3s", and fires a big wooden arrow with a piercing animation. Alerts: "We should have better alert when another wall is attacked and the player did not pay attention", by direction, working on all maps with nothing hardcoded; and before a night that brings attacks from a new side (the abbey south wall on night 2), tell the player where the enemy is coming from (south, west...).
- 17 Nov (Yassine): range rings also for units and for buildings with a reach. Sound: "I CAN NOT HEAR the runner hitting the wall. It should be obvious."
- 17 Nov, smart belt bricks (Yassine): wood is not made useless by planks; he rejected arrows from planks as a plain upgrade ("the wood becomes useless again"). Idea he likes: a longer chain (planks into sticks, stone into points, sticks plus points into arrows), harder to make but one factory feeds about 10 towers. He wants "smart bricks": very simple tools like the junction or a priority junction, maybe logic gates (OR, AND), that let players solve supply problems themselves, "so I can trigger people imagination and problem solving". The case to solve: one belt past several towers carrying arrows and wood; while arrows are enough, wood flows on to storage instead of clogging; when arrows run short or are not enough for every tower, wood tops up. Options he raised: stacked belts carrying two kinds, two belts per tower. Codex asked for ways to solve it. Not decided.
- 17 Nov (Yassine) on the smart bricks: no to the tower reserve rule ("I do not like the 1"); the sorter "could have its thing"; "The lever idea is not bad": a manual lever that switches the wood belt between going to storage and merging into the arrow belt, like railway points. Design asked as a drawing on the belt page, nothing built yet.
- 17 Nov, hero and building (Yassine): placing something out of range should make the hero run closer and build it. "The range of the hero to build should be huge as it is during the day. Then as the night goes on it goes lower. Down to what we have now for the night. Starting from the winter." My reading: day range big; at night it shrinks through the night down to today night value, and that shrinking only starts with the first winter. Repair counts as building and works anywhere in the hero range. The tutorial mentions that walls can be repaired after an attack.
- 17 Nov, ordered into the game (Yassine): the lever switch ("The hero should come and click the lever yes"), the volley tower, and the arrow making chain (planks into sticks, rock into stone points, stick plus point into a bundle of arrows, one combiner feeding about 10 towers). The catapult stays at the stone level and gets weaker.
- 17 Nov (Yassine): level goal at the top right shows one bar per material with the numbers inside. Belt pieces replace each other in place: "Priority junction can replace junction or vice versa, no need to remove and then add".
- 17 Nov (Yassine) on the Blender models: "The ballista great job. I want similar level of detail now for the volley and even redo the normal tower. Also the catapult should evolve." The ballista is the bar for the volley tower, the arrow tower and the catapult; the catapult reads as what the volley tower grows into at the stone level.
- 17 Nov, tower upgrades (Yassine): on top of ammo, towers are upgraded with planks, stone and iron to levels 2 and 3, giving new specs, more hp and immunities (fire). His example: a level 2 catapult throws 3 rocks, each doing the ammo damage. Agreed: the look changes with the level, and towers are upgraded one at a time. Ordered as proposed: arrow tower L2 two targets, L3 range and triple first shot; volley L2 bigger, L3 double volley with slow; ballista L2 faster reload, L3 pierce 8 and ground line; catapult L2 three rocks, L3 five rolling rocks; all L2 half more hp, L3 double hp and cannot burn.
- 17 Nov (Yassine): "Remove the fire and frost tower. we will not use them. the harpoon too. Crystal kiln too, fire pots too. Let us just have one special, the electricity, and let us lead with that." Enemies make way: "if a boss try to pass the others leave their way. Same for tanks or any frontline really."
- 17 Nov, tower looks per level (Yassine): level 1 full wood; level 2 wood plus stone, mainly stone besides the crossbow or what makes sense; level 3 iron for the most part plus stone for the turret, most of the wood disappears unless it is logical to have it there.
- 17 Nov (Yassine): also "remove: the holy tower and fire arrows". Towers left: arrow, volley, ballista, catapult, and the electricity tower as the one special.
- 17 Nov (Yassine): when a zone tower shoots (catapult, volley), show the zone where it will land, "but have it light".
- 17 Nov (Yassine): "No ghosts for now ... I want to keep the game simple and have as much of the fun stuff during the first levels, that is why I wanted all these different types of towers." Ghost removed. The lightning tower moves to base level 3 (my call from his words, he can undo). Rewinding to any reached night from the wave page is ordered.
- 17 Nov evening (Yassine, playing): asks for the volley tower and the trap in his game. The stake trap is now ordered (planks, up to 4 tiles wide, 8 charges, burns to an enemy fire arrow, pushed by a shield husk). Order of work: volley tower first, then stake trap, then play from any night, right of way, lever switch, tower levels.
- 17 Nov evening (Yassine, playing): enemy archers stuck hitting stone walls they cannot destroy "should leave stone walls alone and attack the turrets with their fire. Or wood traps or wooden walls. or units."
- 17 Nov evening (Yassine): "the armoured husk should not be completely invincible / immune. But just very tanky, lot of hp and resistance but they can be taken down." No enemy is fully immune to our towers; full blocks become strong resistances.
- 17 Nov evening (Yassine): every action on a selected building card has a shortcut shown on the button itself, "Like Rebuild (R)".
- 17 Nov evening (Yassine): the mini boss was blocked behind a line of small mobs (right of way moved up). Enemy archer projectiles are not visible (bug). Archers "should also be able to take down the stone walls but less fast, with their fire arrows" (corrects the earlier note: stone is hurt slowly and comes last in their targets).
- 17 Nov evening (Yassine): big monsters (golem, shield husk) "do slightly more dmg to walls", are resistant not immune, and the shield husk has a weakness at the back. Dead bodies are removed within about 3 s with a death animation (the 10 Nov 60 s bodies rule is gone). Card actions show their shortcut keys.
- 17 Nov evening (Yassine): "the ox should be a little smarter and try to smash walls that actually lead to the main base, not residuals of walls."
- 17 Nov evening (Yassine): card shortcuts are letters only; the number keys always belong to the build bar ("I said letter for building and I guess hero / units"). The hero card took 1 to 6 and blocked the bar: bug.
- 17 Nov evening (Yassine), enemy archer targets, final order: traps, then units, then turrets, then wooden walls only; they ignore stone walls unless stone is the only thing in their way. The lever switch is moved to the front of the work.
- 17 Nov night (Yassine), after his game froze on a rules error while laying a belt: "Do we not have a catch all for these kind of cases? tell me about the error cause first time it happens." A bad order is refused and the game keeps running; any break shows a plain message in the game; the errors inbox is read at every turn and the cause reported to him first.
- 2026-11-17 (late): Belt logic is small blocks that each do one thing, composed into circuits (his Minecraft reference). Switch and lever removed. Kept: junction (fair share), overflow junction (front first, rest when full). New: gate (open or closed, one click, no hero walk) and filter (one chosen item passes, the rest are refused like a full exit). His case: arrows through an overflow junction to towers then storage; wood through an overflow junction whose front goes through a gate into the tower line. Later idea, not ordered: a watcher block that opens a gate touching it when the belt beside it runs empty, then an inverter. No per-exit settings card (my three-settings proposal rejected as too complex). Prices from his 21:12 run landed (content c6fec11e); tower upgrades about ten times dearer (af62f246). Rules 31: no attack on foot from dead soil, rock or a floor change stops a ground shot.
- 2026-11-17 (late): Watcher ordered with the gate and filter ("do the gate, filter and watcher"). It faces a belt tile and is ON when that tile has been empty for emptySeconds (3). Signals by touch, no wires: a gate touching an ON watcher is open, touching only OFF watchers closed, touching none manual. Later ideas: inverter, gauge on a store, clock.
- 2026-11-17 (late): Filter corrected by him: "like a transistor". It sits on a belt, the belt carries on straight for everything, and the chosen item is turned out the side marked by a yellow arrow. Side missing or full: the chosen item goes straight on too, the line never jams.
- 2026-11-18: Two tiers of build proof (his call, he hand tests a lot): QUICK by default (compile, build, a smoke of under a minute: starts, abbey loads from his folder, sim fast forward with no fault, table lookups), stamps the build as "quick"; FULL (all pictured scenes) only on request, before sharing a build or about once a day. Smoke scenes fast forward and stop when their check is met.
- 2026-11-18: The jam game has 3 base levels (his call). Ember pace accepted to try: 1 per base level from level 2, plus 2 per night survived, plus 1 for the first boss killed. Tech tree goes to four branches with forks (Hero green, Towers blue, Economy yellow, Fortress red), proposal in docs/tech-tree-ideas-codex.md, he is reviewing node by node; nothing ordered yet. Monsters carried by belts: he finds it fun, not for this game for now. R = restore (repair and rebuild in one press). A boss uses 1 trap charge. Build prices cut 40 percent after his 01:28 game; stick and point makers at level 2; volley tower and ballista take stone arrows.
- 2026-11-18: He approved the ballista levels picture (wood, stone with wooden mechanism, iron on stone). The ammo shown on a tower and the missile in flight must switch with the ammo in use. Tower fork is by tower family (arrows, siege, lightning) with a family finisher; Combined Arms dropped; day or night ammo boost is double output for the same input. Budget back: everything in docs/queue-2026-11-18.md and docs/tech-tree.md ordered.
- 2026-11-18: Main base redrawn as a tall beacon tower (concept C in docs/art/main-base). Doors are garage doors that roll up from bottom to top when a belt connects, with a piece of belt built into the base so the two join visibly. Three looks, small at base level 1, bigger at 2 and 3. He suggests the number of doors grows with the level (open: is it a real limit on belts or only a look). Arrow tower, missiles, belt block models, stick and point makers built by feel; missiles recoloured (wood red feathers, stone white, iron teal).
- 2026-11-18: Main base, his brief for round 2: doors are plain panels sliding up and down, no visible mechanism, big (the belt plus about 2 m above it, so the ground floor is tall). Level 1 is already a small tower, in wood; level 2 one more storey, stone and wood; level 3 one more, stone, wood and iron, with a roof and a few small towers like a castle. Time played shown on the top bar and stopped on pause; pause freezes belts. First versions of runner, bat and husk models asked, pictures only.
- 2026-11-18: He approved the looks of the ballista, the volley tower and the redone arrow tower at their three levels.
- 2026-11-18: Abbey map, friendlier for beginners (his words): the west rift further from the base so monsters are seen coming, like the south; more open buildable ground on the west so towers are not in a single line; the south plateau slightly wider with a forest close to it. No rift closer than the south one.
- 2026-11-18: Main base round 3 (his words after seeing it in the game): doorways arched at the top, only 3 doors per side so they are separated, inside an open door only the belt going in shows (no view through to the other sides). So belts link to the base only at its doors (sim rule from a content list). Belts to be remodelled at high detail by feel: "I want them to look good".
- 2026-11-18: He set a beauty bar with two screenshots of another game ("I do not want to copy everything but I would like to reach that level of beauty"): chunky bevelled shapes, warm wood and cream stone, glowing lanterns, soft light and shadows. Ordered: belts round 2 as thick plank decks with fanned turns ("a little more realistic like the ones I sent"), our own trees whose leaves turn yellow then orange and fall as winter comes, a light and colour pass by world. Main base round 3 with arched doors and 3 doors per side is in the game; belts link only at doors (rules 36), a belt dragged to a wall ends on the nearest door.
- 2026-11-18: Difficulty: easy mode has only 1 rift active, normal mode both. The sun moves through the day to a sunset, and a sunrise follows the night.
- 2026-11-18: UI beauty pass asked (reference: a building card and bottom bar from another game, for the level of polish, not to copy): a floating bottom bar of rounded tiles with 3D rendered icons, cards with a title plate, Recipes, Input and Output with rates per minute and amounts held, a progress bar with seconds; one icon style everywhere. Abbey south plateau 12 m wide (6 towers). Easy mode = south rift only from night 0, borrowing the west rows on nights 0 and 1.
- 2026-11-18: Easy and normal mode dropped the same evening (his idea): one rule for everyone, the left (west) rift stays closed until the first winter has finished, then it starts; before that only the other rift is active. West side of the abbey gets a plateau to build on safely like the south (monsters cannot climb it, ramp behind the gate). Belts carry no direction arrows: plain wood planks with a slight natural gradient. Tree leaves turn gradually and differently per tree: from about 5 percent, yellow and orange mixed, the chance a tree has any growing toward winter.
- 2026-11-18: Waves, his decision: copy the west rows of his nights 1 and 2 onto the south, keep the rest of the south as it is, and the west rift starts after the first winter finishes with its own rows shifted to begin then. Seasons are 3 nights each, so the first winter ends after night 9.
- 2026-11-18: The hero has one ring: his aura and his bow range are the same, 12 m, drawn as a thin circle line with nothing inside (the small selection ring stays). Towers boosted by the aura show it: a line on their card and a small animation, because he did not know the boost existed.
- 2026-11-18: The second (west) rift is parked: "I will bother about the second rift later, let us focus on the south rift, up to the first winter." South plays nights 0 to 9 (the west nights 0 and 1 copied onto it); the west stays closed, its waves kept aside.
- 2026-11-18: Main base round 4 (his words with a reference picture): no extra full storey under the tower; the tower stands on the ground with the doors in its foot, stepped and narrowing tier by tier, pale stone between warm timber, lanterns, the fire as its crown; levels add tiers. Hero aura and bow 12 m landed; south waves written, west parked and silent.
- 2026-11-18: He accepted the main base round 4 (stepped tower on the ground, low foot, footprint stays 6 by 6, doors slide down). Stake traps get a facing: an arrow while placing and R to turn them. Abbey start set (mage, fed tower, lumber camp) faces the south road; each rift carries a side word (south, west).
- 2026-11-18: "Agree with all the pictures I have seen": approved the redone walls (palisade, plank wall, stone wall, with hurt, burning and ruined looks), the belt items (flat arrow packets), the season trees, the plank belts with no arrows. Follow ups ordered: ruined walls stay and R rebuilds them; a plank wall as the middle wall level. Crowd at a narrow wall: calm queue only (option A), no crowd pressure. Ox rule: with its charge ready an ox charges any wall or gate within range, the road only chooses which (rules 38).
- 2026-11-18: Walls are one chain upgraded in place: wooden palisade, plank wall, stone wall, and at base level 3 a reinforced wall (stone with iron, costing iron). Any level can be built directly; steps can be skipped by paying the target price.
- 2026-11-18: Walls final: four levels in order with no skipping (wooden wall, plank wall at base level 1, stone wall, Ironbound wall at base level 3). An upgrade costs the same as building that level: each level has one step price, a direct build pays every step up to it. Walls are expensive on purpose ("they are savers"). Step prices per tile set by design: 10 wood, 6 planks, 4 blocks, 3 iron and 2 blocks.
- 2026-11-18: The moving sun is dropped ("not smooth, forget the shadows moving"): fixed sun direction, only sunrise and sunset colours, the minimum. He accepted the main base in the game and the boosted towers under the hero ring. Stake traps go back to wood colour.
- 2026-11-18: He beat every wave with 4 turrets. Waves to be rewritten so he barely survives with that defence, with his ladder: night 0 runners only and few; each day shows a small taste of what exists and what comes next; each night adds numbers (+50 runners a night or more) and now and then a new kind (bats, then archers); then a stronger ox (one rift), the dragon the next night, then both, then non stop waves with mini bosses. Monster hp doubled (ox held at 2000). Wooden walls should fall to about 10 fire arrows. Buildings must be repairable. Towers take ammo from a stopped belt. The ox never charges a wall it has already passed.
- 2026-11-18 (late, after playing the new ladder): "the game is not fun". (1) Archers hit the wall again even when it is stone; they must go bother the towers instead. Rule: archers only shoot walls they can burn (wooden, plank); against stone or Ironbound they ignore the wall and shoot towers and buildings in reach, walking round by a hole as before. (2) Tanky monsters are boring: slow to kill and harmless once the damage dealers are dead. Shield husks are replaced by ram carriers: same resistance, they go for walls and break stone walls well, the counter to stone. His other idea, a giant skeleton with a big club that is also good against stone walls, is kept as a mini boss candidate.
- 2026-11-18 (late) Spice, his picks, each monster must ask a different question. (1) Bats become real saboteurs: they fly to what is least guarded (belts, makers, buildings outside tower cover). (2) Shield husk stays and protects the pack: it raises its shield and a light blue see through dome appears; arrows do not hurt what stands inside; the others try to stay inside, the dome holds a limited number and the extra ones just charge; the ballista is the answer and can hit through or break it. (3) Armour needing the right ammo: no change, damage numbers already do it. (4) Runners in a crowd: once enough of them push on the same wall they pile up, climb each other and go over the wall. (5) Exploders: reuse the bat with TNT strapped on it, it flies in and blows up. (6) A slow skeleton catapult that outranges the towers. (7) Flank party: not picked. (8) Monsters still alive late in the night enrage. The ram carrier is its own monster beside the shield husk (it no longer replaces it).
- 2026-11-18 (late) Ram carrier: two monsters carry the ram together, one each side. The blow is a real move: they step back slightly, swing the ram back, then run in and drive it into the wall.
- 2026-11-18 (late) Ballista: it shoots ground monsters too, the same way it shoots flyers today. It is the only tower whose shots pierce the shield husk dome.
- 2026-11-18 (late) Ballista deals poorly against runners and archers. Principle he asked for: every tower and every monster has clear strengths and weaknesses, so each of ours has a counter among theirs and each of theirs has a counter among ours. Matrix proposed in chat, waits for his yes.
- 2026-11-18 (late) Counter matrix agreed as the base (towers: strong and weak against; monsters: what each beats of ours and our answer). One source of truth: the content JSON files hold every value and every strong or weak line; the game (cards, the Book) and the HTML pages (cast, wave designer) load them from there. No hand written copy of a number or a counter anywhere else.
- 2026-11-18 (late) Correction on the exploder: he never asked for a "TNT bat". The exploder is the old stand-in unit (the round dark red creature we used as the bat before the real bat model existed), NOT the bat, with TNT strapped around it. The real bat stays the bat. - Same night: his Mac went black then restarted while a side build and test runs ran beside his game (system screen program killed by the watchdog at 23:29:32, kernel panic 23:31; same panic as 13 Nov 17:04). Side builds while he plays are on hold until he decides.
- 2026-11-18 (late) Skeleton catapult: validated as it is for now. Improvement queued: he would have wanted it designed fully in bones, round shapes for most parts. Builds while he plays: allowed again, with measurements written to a file during every build and test run so the next crash tells us its cause. GitHub pushes carry on as before.
- 2026-11-18 (late) Bone catapult (version 2): "very good". Colour change: the parts that are brown become white (bone), and the parts that are white become blue, the same blue as the bosses. Then it replaces version 1 in the game.
- 2026-11-18 (late) Bone catapult, next pass: darker borders or edges so the white parts can be seen; slightly rounder; give it some air (less packed, more open space between bones); remove the big block at the front, he does not like it.
- 2026-11-18 (late) Exploder runs on the ground only. Bone catapult third pass accepted (he likes the new design; the borders look a bit weird to him). Enrage is replaced by the full moon: some nights are full moon nights, and on those the monsters are enraged for the whole night. A wolf howl at dusk tells the player a full moon night is coming.
- 2026-11-18 (late) Bone catapult and its crew: thin outline (1 pixel) in the game.
- 2026-11-19 (night, he goes to sleep and hands over): finish everything in the queues, compact each session once its work is done, and leave a build with most spotted bugs fixed. Headless tests for everything possible, proving each unit and each building acts as it should. Build bar: too much text overlaps and displays wrong; show only the pictures, the price shows on hover, never written plainly on the button. Every tower and building must have its picture (the gate, the volley tower and other new ones have none). The hero picture is from the back: use the face. For units use a face close up, not a long distance picture.
- 2026-11-19 (night) The exploders laugh with a funny voice just before they explode.
- 2026-11-19 (night) Sounds: he is ok with all the proposed sounds (ram carrier, bone catapult, dome, runner pile, wolf howls). Exploder laughs: use all three, picked at random each time.
- 2026-11-19 (night) Resuming a game shows a loading screen until the game has caught up to the saved state; he must not see the catch up.
- 2026-11-19 (night) Wave design: waves are composed attacks, not counts. Examples he gave: runners first so they use up the traps; shield husks sheltering archers who go for the ballista; shields sheltering the exploders. Method: take the defences he built in his own games and search, headless with no hero, for the smallest set of monsters that gets past them; that tells us what is ideal. The hero coming to help is a different thing, it is what the player adds on top. Idea kept: challenges of that kind.
- 2026-11-19 (night, after playing 01:11) Runner pile, his design: today they gather at one spot of the wall, then teleport or fly and some pass over; wrong. Wanted: (1) runners blocked by a wall attack it wherever they can, any part of the wall is fine, so they spread along its whole length instead of all going to the same place. (2) They line up in rows in front of the wall: row 1 touches the wall, row 2 stands behind row 1, and so on. (3) Only once the wall is covered along its length and the crowd is 3 or 4 rows thick at a spot do the runners of row 3 or 4 climb over rows 1 and 2 and get over the wall there. So stacking up on one part of the wall is what creates the problem. (4) The climb is drawn as a real climb over the backs of the rows in front, never a teleport or a flight.
- 2026-11-19 (night) A sound plays when a skeleton steps on the head of its ally while climbing the pile.
- 2026-11-19 (night) The head step sound is a springy "boing, boing", one boing per step.
- 2026-11-19 (night) Runner pile: 3 rows are enough to climb every wall except the Ironbound one, which can never be climbed. The Ironbound wall must look a little taller than the others so that is clear.
- 2026-11-19 (night) The exploder comes well before night 10, that was too late. Waves may now introduce up to 2 new kinds per day or night.
- 2026-11-19 (night) Wave order: the dragon comes before the ox, because the dragon is the threat to wood, and wood comes first.
- 2026-11-19 (night) Fire elementals and ice elementals are out of the waves for now.
- 2026-11-19 (night) Exploder blast: the camera trembles and there is a big boom. He will pick the boom from candidates.
- 2026-11-19 (night) Ironbound wall: another 25 percent taller than the first raised version.
- 2026-11-19 (night) Gates are no longer placed from the build bar. He clicks a wall, and on its card chooses to turn that part into a gate; the gate is created starting from that point, at the wall level it is made from. Like Age of Mythology: a gate is something a wall becomes, not something you place.
- 2026-11-19 (night) Taller Ironbound wall approved. It gets a passive shown on its card: it blocks runners. At an Ironbound wall the runners still climb over their friends, and are then stopped by the wall: we see them go up the pile and fail to get over.
- 2026-11-19 (night) Exploder boom: he picked F3 (cannonball on a wall) and N0 (the found Chunky explosion, as heard in the moment). Both are used, one at random per blast.
- 2026-11-19 (night) Bonk and slide at the Ironbound wall: he picked B0 (wood knock, then a slide whistle falling).
- 2026-11-19 (night) The hero card at the bottom left is too big: the name "Hero" much smaller, what he carries on his back removed or far smaller, and the "what to attack first" row smaller too.
- 2026-11-19 (night) Ballista: on the ground its bolt hits one target only, it does not pierce. On flying things it impales: the bolt goes through the flyers in its line. It still passes through a shield dome to hit one monster inside, and still deals poorly to runners and archers.
- 2026-11-19 (night) Refining buildings (sawmill, makers, forge): their animation assumes the material comes in through the middle, but belts can arrive from any side, and we usually do not see the right material going through. He asks for flexible ins and outs, with the building more closed and looking more like the main base. Direction: a closed workshop with a small hatch on any side a belt touches (it opens like the base doors), the real item seen going in and the real product coming out, and the working part shown where it does not depend on the side (through a window, on the roof). Sawmill first, as pictures.
- 2026-11-19 (night, playing the 02:05 build, night 2) Runners hit a wall that has a hole beside it instead of going through the hole; they must pass through a gap when there is one, and only pile on a wall that really blocks them. Archers did it right and passed. But archers must also attack the towers, maybe even first.
- 2026-11-19 (night, playing) The dragon is terrible: it must easily burn every wooden wall in about 10 seconds, and the traps too, anything made of wood. Every building and construction gets a material characteristic (wood, stone, iron) in content, and fire damage is based on it.
- 2026-11-19 (night, playing) Again: selecting towers as a group and selecting one tower do not show the same focus list nor the same pictures. Everything aligns on the single tower card: one focus list, one set of pictures, everywhere.
- 2026-11-19 (night, playing) Bug: the skeleton catapults do nothing or wander off instead of attacking his walls and towers. To fix.
- 2026-11-19 (night, playing) Selecting an enemy must show its range circle around it. The skeleton catapults seem to shoot like arrows, not like a catapult (he is not fully sure): their shot must be a lobbed rock.
- 2026-11-19 (night, after playing to night 6 on the 02:05 build) His defence held up to night 6. Mix the shield husks with the ram carriers more. The shield dome a little bigger. Too many enemies all at once jam each other and most get stuck: send fewer at the same time. Runners that climbed the wall and then run back to stay under the shield is a bad mechanic: once over or committed, they go on.
- 2026-11-19 (night) Correction: on click, a selected enemy gets a selection circle at its feet so he knows which one it is in the crowd. Its range ring is a separate thing and may show on hover.
- 2026-11-19 (night) The skeleton catapult throws a real skull, if possible the same skull the runners have for a head.
- 2026-11-19 (night) Shield husk reworked: a taller bone creature with a shield. It raises its shield up to trigger the protective field. The shield is blue like their eyes. Brief to Blender in his words: something really scary, awesome and beautiful.
- 2026-11-19 (night) Shield husk rework, his reference for the feeling: a skeleton giant, like the undead giants of Game of Thrones. A mood to reach with our own design, not a copy.
- 2026-11-19 (night) New: the skeleton catapults can throw whole runners. The runner flies, lands wherever it lands, deals damage on landing, takes 50 percent damage itself, and starts attacking from where it is.
- 2026-11-19 (night) Abbey map: move the rift to the bottom right of the map so it is no longer near the base.
- 2026-11-19 (night) Thrown runner sounds: the yell is A0 (cartoon waaah) and A1 (slide whistle up then down), one at random; the landing is all three C (thump, bone clatter, oof), one at random.
- 2026-11-19 (night) Shield giant approved. Give it a weapon: it needs only one hand to raise the shield; in the other it holds a big club made of bones and smashes walls with it. The dome is drawn bigger so it covers the giant (about 4.5 m), my pick, he did not object.
- 2026-11-19 (night) How to test waves on any map without his saves: take the map, place towers more or less the way he had them, some walls like his, fill the towers with stone arrow ammo, and keep the hero around for his aura and his hits. Focus as he sets it: ballista on the strongest (a lot of life), volley on the weakest (low life), arrow towers on boss or archers (archers), hero on archers first then the boss. If the base is lost, say by how much: if one or two oxen killed it he would probably have handled them by hand with the hero; if a lot of monsters ended up there, maybe not.
- 2026-11-19 (night) Giant: the hand must go around the club; as drawn it is nonsense.
- 2026-11-19 (early morning) An alert when bats approach sneakily (they go for what the towers do not cover).
- 2026-11-19 (early morning) The flyer alert reads "Aerial attack spotted", no place named. Refiners: either the main base way (hatches on any side, complex per building) or impose where a belt can connect; undecided.
- 2026-11-19 (morning) He accepts all my picks: the giant hand; the ember drake own model, but the dragon must be BIG so we see it; the Codex monsters Beltback, Bone Clogger, Doorstop and Hush Bell; the ox charges buildings too; the blood moon is dropped; archers keep shooting up at the plateau; refiners get a fixed input side and a fixed output side shown by an arrow and turned with R (the closed workshop look is parked). New: when a boss is coming, an alert names which boss and tells the player to be ready.
- 2026-11-19 (morning) Air alert sound: A1 ("Flyers incoming!"), A2 ("Eyes on the sky!") and C0 (the found bat screech).
- 2026-11-19 (morning) The blood moon stays: it comes on the last night of winter. Correction to my "dropped".
- 2026-11-19 (morning) Of the Codex monsters, only the Bone Clogger is approved: it throws skulls onto the belts as junk that blocks the cargo; a filter turns them aside. Beltback, Doorstop and Hush Bell stay on hold.
- 2026-11-19 (morning) The ember drake is dropped: all the enemies are white skeletons, so the dragon is the BONE dragon. Add wings to it, make it look like a scary dragon, make it bigger, and use that one everywhere a dragon comes.
- 2026-11-19 (morning) New flyer: small flying versions of the white winged dragon, that come and attack with the bats at some point.
- 2026-11-19 (morning, playing) Bug: the placing ghost on a slope shows inside the floor.
- 2026-11-19 (morning, playing) Archers have too much life: nerf it. Night 2 sends too many for a new player: reduce a bit (fine for him, a newcomer would be overwhelmed); maybe just lower their lives.
- 2026-11-19 (morning, playing) Archers: maybe nerf their range a bit too, so more of his towers can hit them.
- 2026-11-19 (morning) The winged bone dragon at 8 m is approved ("Ok for the dragon").
- 2026-11-19 (morning) Bone dragon: the wings bigger.
- 2026-11-19 (morning, playing) Night 4 is a fun attack, but not 4 shield giants: fewer. The plateau must be wider, or another way found to place more towers: there is not enough room.
- 2026-11-19 (morning, playing) Since the hero has to go out to kill the catapults: not too many of them, and a catapult dies in 2 hits of his axe.
- 2026-11-19 (morning, playing) The thrown runner must fly a clean parabola; the trajectory looks a little weird today.
- 2026-11-19 (morning, playing) The catapults attack from so far that the night goes stale: they never reach the towers and, even if they destroy everything in range, they cannot win. Something must end that.
- 2026-11-19 (morning, playing) Arrow production should be x3.
- 2026-11-19 (morning, playing) Arrow production x3 is per combiner.
- 2026-11-19 (morning, playing) The volley tower refuses iron arrows. Rule: every tower takes every type of arrow.
- 2026-11-19 (morning) Iron arrows must be better than stone arrows, and a craft gives the same number of arrows whatever the material. Open question he raised: should every arrow go through the extra steps (stick and head, combined), or stay simple (iron + wood, stone + wood); is it right to make the factory more complex while the fighting is already complicated.
- 2026-11-19 (midday) Towers must not eat raw materials at all, except wood for the early game.
- 2026-11-19 (midday, playing) Night 1 is a little long and very repetitive: once the first 2 or 3 waves are survived, sending the same again changes nothing. A night must not repeat the same group over and over.
- 2026-11-19 (midday, playing) His opening in this game: a volley tower and a ballista side by side at the south approach, fed from the lumber camps. He finds that a good setup for a beginner: a ballista plus a volley tower are more than enough for night 1, which can then send runners and bats. Before the first night the game should tell the player what to build to survive it, and the volley tower must be built (required). Then we get rid of the mage.
- 2026-11-19 (midday) Opening for a new player, his order: first a small economy (4 lumber camps in all and 1 sawmill); let it accumulate; then ask them to build a volley tower and a ballista and link them by belt, placed so they cover the first wall, or at least the ground the monsters run on (their path to the main base), and holding ammo; only then send the first night. After that they find their way with the advice texts, which also tell them the main base levels up to unlock new materials.
- 2026-11-19 (midday) Corrections: he does NOT want the cap of about 45 runners at once. Runners must come many, many: their number is what makes them a threat. He only wanted nights 1 and 2 not to be too much for a beginner. Night 1: fine if the 3 basic towers hold it, but the wall must end low on life.
- 2026-11-19 (midday) During the first day of preparation, for a beginner, runners come one by one, non stop, just to show the path they take and to let the player see the tower shooting.
- 2026-11-19 12:04 The Mac froze again (screen stuck, then the mouse, game sound still playing), he reset it at 12:06. Recorder: a side build was in its shader step beside his running game, memory normal (about 50 percent free, no swap), GPU 60 to 68 percent; he had just pressed Esc and gone back to the start menu. Same pattern as 18 Nov 23:29. Builds and test runs beside his open game are on hold again until he decides.
- 2026-11-19 (midday) The start menu must load nothing: a static picture, a still screen, with no big map running underneath.
- 2026-11-19 (afternoon, playing) The starting lumber camp that already feeds a tower must also have an overflow junction sending the rest to the base, and the help must say so: an overflow can be used to give one lane priority; once that lane is full, what remains is stored in the base.
- 2026-11-19 (afternoon, playing) The player must learn the arrow colours: red is In, blue is Out, yellow is priority.
- 2026-11-19 (afternoon, playing) The bats in the game are still the old stand-in, not the new bat that was designed. He expects the new bat: export and wire it.
- 2026-11-19 (afternoon, playing) Bug: the top left reads "Night 1" during day 1. By day it must say the day.
- 2026-11-19 (afternoon, playing) Arrows that land on the ground and dead bodies should stay for a while (30 seconds or more) so the field becomes a battlefield. Best way to be chosen.
- 2026-11-19 (afternoon, playing) Bug: the main base card shows the level up amounts as 0 / 300 and 0 / 150 while the top right bar shows 300 / 300 and 100 / 150. It worked before.
- 2026-11-19 (afternoon, playing) Teach repair after the first night: repair the damage if there is any.
- 2026-11-19 (afternoon, playing) Abbey map: the ground to the left (west) of the first south wall is all blocked; it must be open so he can build on that side too, with a small forest there. He will also draw what he wants in the map designer page.
- 2026-11-19 (afternoon) His map drawing is an idea, not a blueprint: make it sensible and natural looking. The aim is more places for towers, so the monsters can be pushed harder.
- 2026-11-19 (afternoon) Menu music: F2, Willow and the Light (Kevin MacLeod).
- 2026-11-19 (afternoon) His complaint: the new bat lost what the old bat had (flying over rock), "why are we rebuilding the same things over and over". Rule: one shared path for every enemy whatever draws its body (height over rock, click box, bars, circle, body, cleanup), with one check over all kinds.
- 2026-11-19 (13:11, playing) A belt cannot teleport resources across a height change. A belt handles at most a small height (about the bridge level); more would need an elevator, not now: just do not route belts that way. The start set belt crosses the new raised ground and drops to the tower: wrong. He will build the start he wants in his game; his buildings as he placed them become the new start set.
- 2026-11-19 (playing) The ghost on a slope is still wrong. Fix it.
- 2026-11-19 (playing) The first day quest list is ugly and tells everything at once. New opening: one step at a time, in the new card design (not the old list). No day timer on the very first day. Steps: (1) the tower needs wood to shoot, shown with the wood icon (hover like every other icon), not the word; (2) show the existing lumber camp that collects wood and ask to click it to see its card; (3) we need more wood to grow the base: propose 3 spots, highlighted in gold, where a lumber camp could go (maybe more starting wood so the first 2 camps and their belts can be built at once); (4) click, drag and drop to the base while drawing the belt path; belts can cross.
- 2026-11-19 (playing) The night must not start until the player has things in place: no opening night, the first night comes when the opening steps are done.
- 2026-11-19 (playing) Arrow towers are quite useless next to the others: improve them, shoot faster and a little stronger.
- 2026-11-19 (playing) The new west plateau: a continuous border, no bumps, so it is easier to build on.
- 2026-11-19 (playing) Remove every decorative fir (sapin). Remove the small rocks on the floor that pave the path and ring the mountains; make it extra space instead. Any new decoration must be something else, not those.
- 2026-11-19 (playing) Make the volley tower zone slightly smaller.
- 2026-11-19 (playing) More woods (real trees) on the right plateau, some on the middle one, and more on the left one too.
- 2026-11-19 (playing) Night 1: only 1 dog (hound), so a beginner can kill it.
- 2026-11-19 (playing) The start he wants: the starting tower on the plateau, near the gate, fed with wood by a lumber camp. One lumber camp feeds through an overflow to storage, and one lumber camp only feeds the tower, so it goes inactive when the tower is full.
- 2026-11-19 (playing the new opening) Step 2 asks to click the lumber camp but a tree hides it: move the tree away from it (or let him edit terrain from the admin panel). Steps flash by unread: building one lumber camp must not be a step. One step: build 2 lumber camps, 3 in total is fine.
- 2026-11-19 (playing the new opening) The opening must also teach the junction belt.
- 2026-11-19 (playing the new opening) Belt step: show an animation, a gold ghost of the right belt being drawn from the lumber camp to the base, one piece at a time.
- 2026-11-19 (playing) Dead bats stay in the air instead of falling to the floor. Fix.
- 2026-11-19 (afternoon) DECIDED: the tutorial is separate from the game. All the opening knowledge moves to the tutorial: junction (taught), overflow shown as an example only (not a lesson step), different ammo giving different damage. The plain game has no steps.
- 2026-11-19 (afternoon) Focus on the tutorial now. The abbey is a normal game that starts during the day, on day 1 (normal clock, no steps, no opening night).
- 2026-11-19 (playing, 13:49 build with the new map) The map has problems: the ground is no longer flat, the monsters path looks curved; the drawn trace of the path must sit in the middle of the path, not follow where the monsters will walk; on the plateaus a lot of grass hangs over the cliff, which it should not.
- 2026-11-19 (15:54, playing 15:48) Rocks are still drawn on and beside the ramp and at the cliff foot: he asked for them gone, remove all of them. The ramp slope is far too steep: take more space and make the slope longer and gentle.
- 2026-11-19 (15:59, playing) Again: the belt ghost on slopes is wrong, and the built belt on the ramp looks wrong too (stepped, floating pieces).
- 2026-11-19 (playing) Night 3 last wave is useless: exploders blow a wall and then nothing happens. Pattern wanted: runners tank first, explosion, runners plus archers, explosion, runners, and so on. A breaker is always followed by something that uses the breach.
- 2026-11-19 (playing, night 4) The dragon is too big: make it 2 to 3 times smaller. It also did nothing.
- 2026-11-19 (playing, night 4) Remove the moon in the top right that follows the camera.
- 2026-11-19 (playing) The volley tower should be expensive: wood plus planks.
- 2026-11-19 (playing) The arrow tower is the cheap one: about 30 wood.
- 2026-11-19 (playing) DECIDED volley: keep 12 arrows, each deals far less (a third of an arrow tower arrow or even lower, it is absurdly strong), and the price goes up. Prices follow measured damage per tower per night, anchored on the arrow tower at 30 wood, specialist at about 0.8 of its ratio.
- 2026-11-19 (playing) ORDERED: the arrow tower gets an upgrade paid in planks first: it looks like the wooden one but slightly different, fires faster and a bit harder. (First step of an upgrade line.)
- 2026-11-19 (playing) DECIDED: the arrow tower is the marksman: less damage but from afar, the answer to flyers, archers, exploders. The ballista still impales but at short distance (range cut).
- 2026-11-19 (playing) Tower prices: no 100+ wood for the other towers (volley, ballista stay under 100 wood). Still nerf the volley a little. Ballista: far shorter reach, strong up close. Arrow tower: from far. The arrow tower upgrade is just the one upgrade with planks.
- 2026-11-19 (playing) DECIDED: materials gate the start. With 0 planks only belts, sawmill, lumber camp and arrow tower can be built (wood only); everything else needs a bit of planks and shows greyed until then. Even the gate and others use some planks; level 2 things use a bit of stone.
- 2026-11-19 (playing) Volley: smaller range, smaller hit zone, damage stays good for crowds at 3 per arrow.
- 2026-11-19 (playing) ORDERED: a test map. Lines of monsters (a lane of 10 runners, a lane of 10 archers, a lane of 10 tanks, and so on) cross from left to right, new ones every 20 s; they pop in and disappear. He can build without limit. Monster lanes are low, his lanes are high, alternating: one his, one monsters, one his, one monsters, until every monster kind has a lane.
- 2026-11-19 (playing) Bar: greyed means unlocked but cannot be bought. What the level above offers is no longer shown on the bar, so there is no confusion.
- 2026-11-19 (playing) Range map: one strip of his per monster lane, pairs far enough apart that a tower only reaches its own lane. It can be big. No decoration, a functional map.
- 2026-11-19 (playing) Range map: three lanes (pairs) per monster kind: 3 runner lanes, 3 archer lanes, and so on.
- 2026-11-19 (playing) He balances the towers himself on the Range map. We stop tuning tower numbers.
- 2026-11-19 (playing) A paused game still uses the GPU heavily. Make pause (and an unfocused window) cheap.
- 2026-11-19 (playing) Pause must not maintain anything: everything just stops where it was, like a debug mode.
- 2026-11-19 (evening) Range map: unlimited building and unlimited arrows (towers never run dry there).
- 2026-11-19 (evening, on the Range) Volley: damage back to what it was before. Ballista: a little more damage so it one shots a runner.
- 2026-11-19 (evening, on the Range) Volley hit zone back to 2.2.
- 2026-11-19 (evening, on the Range) Range prebuilt: 2 towers on each strip, arrow towers on the left column, volleys in the middle, ballistas on the last; a wall across the volley lanes, because volleys hardly hit moving targets.
- 2026-11-19 (evening) Starting the game takes far too long and the window goes not responding. It should not do much at start. Fix.
- 2026-11-19 (evening) Every load (the Range, any game) shows a loading picture while it catches up, whatever picture.
- 2026-11-19 (evening, on the Range) On the Range the monsters must not attack the towers, they just run past.
- 2026-11-19 (evening, on the Range) Selecting a group of monsters should show them as a group, each with its face and life, so he can pick the one losing life. The ram should not have a shield. Surprise: an arrow tower managed to kill a shielded one.
- 2026-11-19 (evening) ORDERED: an independent code audit (Fable 5.2, read only) focused on model, concepts and modules: what is good, what is wrong, a target folder and module structure so adding a monster or a map is easy, and so parts can be exported to a new game. A visual, concise page for him, explained like to a Data Engineer.
- 2026-11-19 (evening) DECIDED: the Shield giant is itself shielded while its dome is up (not only the others under it). The ballista should focus them.
- 2026-11-19 (evening) DECIDED: a catapult rock cracks a shield dome for about 3 seconds (everything can hit during that), and the catapult takes 5 s to reload. The lightning tower ignores domes (far away, maybe not in the demo).
- 2026-11-19 (19:01, on the Range) Bug: the volley aims where the monster wants to go; when a wall blocks it the shot lands past the wall.
- 2026-11-19 (evening) He went through the whole Range: the balance between the three towers is good as it stands. Keep it as a headless test. They can cost more or less the same since they have different uses. Roles: the ballista is the one that destroys bosses and tanks; the arrow tower is good against a boss and excellent against a single target; the volley is terrible unless a big group of runners would overwhelm a wall.
- 2026-11-19 (evening) DECIDED on the audit: before any refactor, shift-audit writes as many meaningful tests as possible covering what the existing code does (no trivial ones), all passing; plus tests that prove the new target is done and clean, which do not pass today. Then all other work pauses (once the last batch is pushed) and shift-audit refactors; the code must still run, and the regression tests plus the new target tests must pass.
- 2026-11-19 (evening) After the refactor the worker sessions are cleared and started from scratch (not compacted). His complaint to fix for good: things scattered and repeated despite his asking for no repetition, similar things together, and never fearing a refactor instead of patching.
- 2026-11-19 (evening) Tower prices, his pick: arrow tower 40 wood; volley 30 wood + 6 planks; ballista 30 wood + 6 planks.
- 2026-11-19 (evening) DECIDED, to shift-audit: the FULL target before the deadline (no split): all 20 target checks due before 1 Dec, including one drawing pipeline, monster specifics out of the rules core, and the engine, game and content pack shape.
- 2026-11-19 (19:25) FREEZE: all workers stopped after their last batch (pushed). Only shift-audit changes the repo until the refactor is done.
- 2026-11-19 (evening) He allows shift-audit to run builds and any tests while he plays (standing grant; side folder, no swap while his game is open).
- 2026-11-19 (evening) DECIDED: the game is named "Feed the Towers". Hollowtide stays as the internal code name for now; what the player sees is renamed.
- 2026-11-19 (evening, to shift-audit) Recorded nights set aside in retired/ (nothing deleted). Maps kept: abbey, valley, range, mountain hold and the three guided ones; the others set aside. The Campaign button and campaign related things go. He confirmed himself that shift-audit may build and test while he plays.
- 2026-11-19 (evening, to shift-audit) Replays stays on the menu. Endless and its map go. Menu: Continue, Play, Tutorial, Range, Replays, Exit.
- 19 Nov, late (his words in shift-audit tab, relayed by shift-audit): junction costs 2 wood, no plank. Build bar greys the whole tile, picture and name of what cannot be paid, no red text. Every thing (monster, building, unit, item) follows one written contract checked at commit (docs/tools/architecture/things.schema.json, make things). Monster icons by default a front three-quarter portrait like the unit icons. content/his-bases restored (the abbey map maker reads them).
- 19 Nov, late (his words): the abbey ramps cut INSIDE the plateaus look unnatural and he does not like them. Worse, they leave strips of buildable plateau beside the ramp only 2 tiles wide, too small for a tower plus the belt that feeds it (needs 3). Decision: ramps go outside the plateau (a long gentle slope running out onto the low ground, plateau rim left whole), and no map may leave a buildable strip narrower than 3 tiles: a check over every map refuses it. Work given to the new session feed-the-towers-map.
- 20 Nov, night (my call under his order to finish the whole refactor, asked him several times without answer; he can reverse the label): Reinforce (stone, iron) becomes tiers of the same Upgrade ladder as the tower tiers. One Upgrade button, same prices, same effects, same order as today. One mechanism in content, rules and screens (target B3).
- 20 Nov, night, correction of the line above (shift-audit was right): only the MECHANISM becomes one ladder now. What he sees stays exactly as today (Reinforce and Upgrade buttons, same words, same prices) until he answers the one button question himself.
- 20 Nov (his words: "Agreed with all"): add a layer rules test (references only point one way: rules core, game rules, bridge, drawing and screens), a reviewer on every diff before push, C# warnings as errors, a test first for each new behaviour with coverage that may not drop, a short why note before any new shared mechanism, and the data model drawn in Mermaid from things.schema.json, regenerated only when the schema changed. Composition over inheritance for game things (rows plus opt in behaviour blocks), not class trees.
- 20 Nov (his words): ramps go back to a LOWER slope (the belts worked fine on the old gentle ones), and belts must draw right on ANY slope (fix the cause, not this ramp). The dirt road is centred. Monsters walk a little more toward the centre instead of the shortest road, so it reads more like tower defence. Pause: fine if the GPU is near 0 (a paused game draws no new picture since 19 Nov). Ram head reaching the wall: fix it.
- 20 Nov (his words, "that is too much"): tutorial wood step planksWait asks 20 planks, not 80.
- 20 Nov (his words): nothing is built on a ramp tile, but belts may run on ramps. Yes to: a light code compile beside a running test, one button for Reinforce and Upgrade, building the stocky hero concept (docs/art/hero-concept/hero_turnaround.png), renaming Hollowtide in code only after the jam. West ramp straight into the clearing: he decides after seeing the new build. PARKED until balancing: night size adapting to the player, his idea is to ask the player at dawn whether the next night should be a little harder or a little easier.
- 20 Nov (his words: "If the player has nothing else to do than waiting for planks, then it should only have 3 planks passing, cause the rest will follow"): a tutorial step whose only ask is to wait passes as soon as 3 items have arrived. planksWait: 3 planks, not 20.
- 20 Nov (his words: "instead of not building on slope, we could have a cost a little more and adapt the floor right? Like we do with villa built on a slope"): REPLACES the no-building-on-ramps rule. A building may stand on ramp tiles: it sits on a flat floor at the height of its highest ground corner, a plinth (stone or timber base) fills down to the slope, and it costs a little more (one surcharge value in content, default 20 percent of its price rounded up, he tunes it). Belts on ramps as before. Also: the selection and build highlight must follow the ground on a slope instead of a flat square, same height function as the belts.
- 20 Nov (his pick on the board): the abbey west ramp moves straight north into the clearing; the start camp belt and the start tower move with it (his saved bases are inputs and stay as they are; say which ones change).
- 20 Nov (his words on the board, build on ramps): the base under a building on a ramp is STONE and the slope surcharge is paid in stone (open: what happens before stone is unlocked, asked on the board). The build ghost shows its cost above it; the ghost keeps the building's own colours, lighter and see-through with a soft pulse, instead of green; red only when it cannot be built. Proof pictures show the building finished, not under construction.
- 20 Nov: refactor verified done (26 of 26 checks, all proof scenes green, safety tests accounted for). Freeze lifted. The six old shift-* workers closed (his decision, 19 Nov). Team: shift-audit (engine, checks, builds), feed-the-towers-core (rules), -map (maps and content rows), -world (drawing), -screens (screens); an art session opens for the hero. His review board for every project: http://127.0.0.1:8796/ (board command).
- 20 Nov (his pick B on the board): buildings on ramps need stone: the base is stone and the slope surcharge is paid in stone, so nothing is built on a ramp before stone is unlocked (level 2). Belts on ramps stay allowed at every level. The refusal says why ("needs stone, unlocked at level 2").
- 20 Nov (his words on the board): walls look small next to the monsters: every wall 30 percent taller at least, keeping their order (iron the tallest).
- 20 Nov (his review of the card): building cards show icons first and details on hover: ammo as a line of icons with amounts (full name and damage on hover), the ammo for the next shot highlighted; strong and weak against readable (icons, words in a tooltip); a Repair button always present, greyed at full life, priced by the missing share of life times what the building cost (build plus upgrades); the Upgrade button shows the next tower picture, "Upgrade to <name>", and on hover each number now, the gain in green and the result. Same layout for every building card.
- 20 Nov (his pick on the board): taking a building down gives back its build price plus every upgrade paid, at the same share as the build price today.
- 20 Nov (his pick A on the board): walls block low shots: a tower on the ground cannot shoot through a wall in front of it; a tower on a plateau (or tall enough) shoots over; high ground gives a small reach bonus. Numbers (how tall shoots over, the bonus) start small and are content values he tunes.
- 21 Nov (his words: "Try it but for now I don't want you to balance with it but have some bots that play the game well enough, that you can see go through the nights. And also some others but verify they make sense"): bots first, no balancing yet. A strong bot found by base search (play, keep the best, nudge, repeat) that gets through the nights, watchable as replays; a lazy and an average bot checked to play like a person would. Reinforcement learning set aside for the jam.
- 21 Nov (his words on tower-sight: "the tower is normally high enough to shoot above the wall right? It should, if not, then maybe the turret should be higher or we should have a wall exception. Cause that is the whole game"): towers shoot over walls. Every tower row is marked as shooting over walls (the overWalls flag), and every tower is drawn with its shooting point above the tallest wall; walls still block monsters, not shots from towers. High ground keeps its reach bonus.
- 21 Nov, correction (his words: "the tower's height is fixed. I think turret should be allowed to shoot always besides when there is a cliff in front of them that prevent them from shooting. But other than that, they shoot through trees, players' walls and other turrets. Don't make it too realistic"): towers keep their drawn height. A tower sees everything in reach except what a cliff hides from it (a tower below a cliff cannot shoot up past the cliff edge). Walls, trees, buildings and other towers never block. The high ground reach bonus stays.
- 2026-11-21: Night size grows slowly (his word on night6-jump: "that delta from day 5 and 6 is not normal ... reduce so it grows slowly in difficulty and combination"). Each night a bit bigger than the last and adds one new mix of monsters at a time, no jump like 110 to 1000. His strong bot bar is not only night 1: a strong player loses no fire life on any early night.
- 2026-11-21: Go for the hero (the stocky concept, docs/art/hero-concept/hero_turnaround.png, an art session builds it) and for the leaderboard with everything that writes to it (his words: "for now locally but prepare because in the future that will be hosted on s3 or smtg with dynamodb maybe for the data? Or all on cloudflare but public for the leaderboard"). Built now: the end of run screen, the score of a run, a local leaderboard, a run summary saved per game, all behind one store that a hosted one replaces later without touching the screens. Hosting picked later on the leaderboard card.
- 2026-11-21: Leaderboard hosting: Cloudflare (his pick on the leaderboard card): a Worker and its D1 database beside the game on Pages, the public board on the same address. Built locally first.
- 2026-11-21 (evening) Bots, his word on night6-jump: "improve each part, make it smarter so it gets good at the game. Go through iterations up until it goes up to the winter. Don't stop before." The strong bot keeps iterating until it reaches winter on the abbey (night 7) and holds through it (night 9), by better play, never by changing the game's numbers. On the side, a Codex session (codex-bot) codes its own bot starting from the best strong plan, in its own files.
- 2026-11-21 (evening) Hero weapons, his word on hero-weapons: "Make them bigger if necessary. Especially the axe and a two edge axe." Read as yes, before the jam: the hero's weapons follow the concept (hero_weapons.png) and are drawn bigger than life in his hands; the axe is a double headed axe (a blade on both sides), the biggest of them.
- 2026-11-21 (evening) Bots, no luck (his word on night6-jump after "nights 1 to 7 on 7 of 10 seeds": "I don't want luck"). The bar counts every seed: a bot meets it only when every game played reaches winter and holds through night 9, with no fire life lost on nights 1 to 3. A plan that wins on some seeds and falls on others is not done; the failing seeds are where the next fix comes from. Played on at least 10 seeds, including seeds the search never saw.
- 2026-11-21 (evening) Nothing passes through solid things (his word on hero: "The crossbow is entering the floor btw. Can we have some physics like that checked? Like the bat passing inside the mountains? Things like that"). A check, not a one-off fix: a proof run measures, frame by frame, every drawn body, weapon and carried item against the ground height and the solid terrain (mountains, cliffs, rock), and fails on anything sunk into the floor or inside a mountain. Flyers that cross mountains fly above their top, never through them. Each failure comes with a picture of the spot.
- 2026-11-21 (evening) Bot bar settled (his word on night6-jump): "That's ok if it loses against the necromancer. Just prepare the best game for replay." Night 9 (the necromancer) may be lost; the bar is every seed holding through night 8 with no fire life lost on nights 1 to 3, which the strong bot meets on 12 of 12. Its best game goes into Replays for him to watch.
- 2026-11-21 (evening) Board comments minimal (his words, board comment e05267652d on the general card): "I want the comments you add in the ticket to be minimal. Once everything is done, you give me a quick summary... a bullet point of important things, don't talk about intermediary results that won't change anything... add one comment, don't blabla about everything... Concise plz." Every session: a card gets one note when the work is done, a few bullets; start, ping and stop stay as status lines.
- 2026-11-22 Rules bot (his design, in chat): "make it rules based already". The bot reads the map and every wave from the start and plays by rules (lumber camps in the tree zones, sawmills balanced to later plank needs, towers overlapping the monsters' path, counters per wave: focus archers, ballista on highest hp, volley before the walls for runners, many walls for the ox, stone walls and stone towers beside them, a hero that kites and melees before the last wall, stone arrows by combiner with a gate, overflow and unloader). The search tunes its dials, first on the abbey, then on several maps so one bot learns from all. Full rules in docs/briefs/BRIEF-rules-bot.md.
- 2026-11-22 One throwaway folder (his words, in chat): "We should have kind of a tmp folder where you add always these kinds of stuff there. And if one day we remove it, doesn't change a thing. + added to gitignore". Every playtest capture, picture run, tool output, build scratch and obj folder goes under one tmp/ folder at the repo root, ignored by git; deleting it never breaks anything. Leftovers in the tree today are moved there or committed if worth keeping.
- 2026-11-22 Bot building rules, each with a test (his words, in chat, after watching the strong bot replay): "he is building lumber jack outside of the base, OR at range of archers. That's no good too. He should prefer protected and out of range of archers. But if really no other choices than ok. For each rule I give like that you should have some tests checking on that." and "he is building balista when first waves are about runners, terrible choice unless there are tanks, it should be volley". Every bot (strong plan, rules bot, any future one): a lumber camp goes inside the walls and outside archer range when such a spot exists; against runner waves it builds volley, ballista only when tanks come. Each rule he gives becomes a check that plays the bot and fails on a break, so a search can never trade a rule away for a score. Also: in the replay the resources do not show.
- 2026-11-22 Bots use few belts (his words, in chat): "the bot should optimise one belt. Here it's using many when he could use just 1 or at least just a few." Camps and makers feed one shared main belt (or a few) into the base instead of one belt each; a check counts the bot's belt lines and belt pieces per item delivered and fails when it grows past a ceiling.
- 2026-11-22 Runners march with the big ones (his words, in chat): "during a wave, the runners should be part with the tank and ox, not running in front always. I think we could have sometimes a first rush wave but then we should have a lot of runners at the same time as the other monsters. So the runner's speed of the group with the tank or boss should adapt to their speed. But once it attacks, it should run wild yes. Once we are close to the base". A wave may send runners in a group with a tank, an ox or a boss: the group walks at the speed of its slowest member, and the runners break off and charge at their own speed once close to the base (or when the group attacks). Pure rush waves of runners alone stay possible, as an opening wave now and then.
- 2026-11-22 Monsters let each other pass (his words, in chat, with a replay screenshot of night 9 where archers in a line block the ram): "We should have some logic between front line and backline to let pass also. But not sure how can one report it is stuck". Monsters that stop to shoot (archers) never wall off the ones that must reach the walls (ram, melee): the back line steps aside or lets them through. A stuck watch in the rules notes any monster that makes no progress for a while although a way is open, and every bot game and test fails on one, with the spot and the tick.
- 2026-11-22 Runner rush after the breakers (his words, in chat): "Or the rush runner wave could even be after you've already sent the ox etc, so it destroys the defenses first and then the runners's rush arrives". A wave may also send its runner rush late, timed after the ox and tanks have reached the walls, so the runners pour through what the big ones broke. Three shapes then: runners first (an opening rush), runners with the big ones (escort), runners after the big ones (follow-up rush).
- 2026-11-22 Stone becomes a must from night 7 or 8 (his words, in chat): "after some nights, for example from nights 7 or 8, I want the move to stone to be mandatory. Like if you have any wood defense, even the one that this bot had, it should be all burnt and not deal enough dmg with wood ammo. So that stone arrows are needed. We can either nerf wood and increase stone arrow to make a big diff. and also in terms of defense upgrade, by having multiple small dragons protected by tanks so that they destroy wooden related stuff. Also the bot should protect their belts and value them a little more than just build thousands of them". Two levers: wood arrows weaker and stone arrows much stronger, so late monsters shrug off wood ammo; and from night 7 waves bring several small fire dragons (drakelings, drakes) escorted by tanks, whose fire burns wood walls, wood towers and belts while stone stands. A wood-only base, even the strong bot's, must fall by night 8; a check proves it. Bots then move to stone in time, and guard and value their belts.
- 2026-11-22 Necromancer meteor (his words, in chat): "The necromancer should throw fire ball (designed by blender with all the nice effects plz, pro level). It should fire one every 7 seconds, loading and building up one takes time but it's a growing ball, kind of a meteor, taking stone and building a fireball (like a dragon ball genkidama). He shouldn't go hitting the walls. The hero should be the one that deals most dmg to him." The necromancer stays back from the walls and bombards: every 7 seconds a meteor grows above it, stones pulled from the ground into a burning ball, then thrown. Our own look, made in Blender at a finished level (glow, fire trail, sparks, impact). Towers hurt it little and the hero most, so the hero is the one who kills it.
- 2026-11-22 Bots respect tree regrowth and camps per grove (his words, in chat): "the strong bot didn't pay attention to the tree regrow and to the max amount of lumberjack around a place". A bot never puts more lumber camps on a grove than its trees can feed while they regrow, and spaces its cutting so the trees come back; a rule with a test like the others.
- 2026-11-22 Level 1 high ground gets a slope and a west way in (his words, in chat, with F12 shot hollowtide-2026-11-22-16-33-32.png): "you took off some rocks which is ok but then now you can make it the slope also of the high ground. And on the west side, have it so I can go from the slope to in front of the base and go to the wall instead of having to go around with the hero". Where the rocks were cleared, the high ground's edge becomes a walkable slope; on the west side that slope leads down to the front of the base and its wall.
- 2026-11-22 Melee cannot strike up a cliff (his words, in chat): "The ox manages to charge turret that are way higher. It shouldn't and that's a general thing for mele attacking higher points". A monster that fights in close combat can only hit what it can walk up to: a tower or building on higher ground, with no ramp to it, is out of its reach. Ranged monsters and flyers keep their reach.
- 2026-11-22 Aura, night repair, archers (his words, in chat): "Hero aura should only increase attack speed of turret by 10%. Also repair or rebuild during the day should be same but during the night 10 to 15 times slower. And the bots should know about it and use it. For archer just have more of the arrow turret ahead to snipe them with the focus on archer". Rules: the hero aura only makes towers fire 10 percent faster (was 50), nothing else. Repair and rebuild keep their day speed and are 10 to 15 times slower at night. Bots repair by day and know night repair is slow. Against enemy archers, bots place extra arrow towers forward, set to shoot archers first.
- 2026-11-22 Ramp sides follow normal physics (his words, in chat): "It can step off a ramp side if close enough so it's not too high. Make it respect normal physics bro. SAme for the belts, like 1 i guess". Rule 20 (nobody leaves a ramp over its side) becomes a height rule: walking off a ramp side, or a belt leaving it, is allowed where the height step is at most 1 m, never more.
- 2026-11-22 Bots think in concepts (his words, in chat): "I want the logic of the bots to be built so that It understand concepts and each concept is a function. So for example I want it to understand upgrade, so you probably have a flag that makes it goes through the loop that tries to upgrade when it can or when it should. Same for the knowledge of certain turret type, or upgrade to stone arrow. Like some important thing. The knowledge of junction overflow etc". Each piece of game knowledge (upgrade, which tower for which monster, stone arrows, junctions and overflows, repair, belts) is one named function the bot runs in its loop, switched on by a flag in its file, each with its own test.
- 2026-11-22 Why concepts (his words, in chat): "So that we can have a bot that can play in many different ways and I can test the gameplay for someone who doesn't understand a certain concept". A bot file can switch any concept off, so a bot plays like a player who does not know it (for example no upgrades, or no overflow), and the result shows what the game asks of that player.
- 2026-11-22 Grey leftover floor on every map (his words, in chat): "yes all". Where rocks were removed, the bare grey floor becomes buildable field on every map (abbey, first, mountain-hold and any other), and the map check refuses the leftover everywhere.
- 2026-11-22 Learning bot, side quest (his words, in chat): "make a session build a bot that starts from the rules and reinforce learn somehow to then learn to play the game better and better. You have all night. He should control the hero and build things and try things out". A separate session (feed-the-towers-learner) builds a bot that knows only the rules and the commands a player has, controls the hero, builds and tries things, and improves by reinforcement learning from its own games. It never changes content to win.
- 2026-11-23 Three bots side by side (his words, in chat): "I want you to go for both, the brut force one and the hierarchical reinforcement learning. And also the strong bot. I want a report on each and maybe see replay for each". Three bots are kept: the brute force learner (learns from plain player actions), the concept learner (hierarchical reinforcement learning: it learns a chooser that weighs the 16 bot concepts by the situation), and the strong plan bot. Each gets a report (nights held per map, and for the concept learner which concept weighs most when) and its best and worst game as films in his Replays menu.
- 2026-11-23 Concepts page with their impact in numbers (his words, in chat): "And also an html explaning each concept and how it is implemented. and how it actually result in the game, like the decisions taken ? Is there a way to compute the impact of that decision in numbers ? materials collected used to build smtg important or to repair. How many enemies killed thx to that etc ?". Every bot decision is tagged with the concept that made it. The game credits each building with what it did (enemies killed, damage dealt, damage soaked, health given back by repairs), and each credit goes back to the concept that built, upgraded or repaired it, along with the materials spent. One visual page (docs/bot-concepts.html) explains each concept in plain words, how it is made, the decisions it took in a game, and its numbers.
- 2026-11-23 Learners go to night 9, no lane bot (his words, in chat): "Drop lane bot cause I don't know wtf it's doing there. The layout I mention was an idea of a concept I guess. but it can probably figure one too. I want to know where the brute force + concept learner are doing ? You have to iterate non stop up until they reach game 9. Don't take the total game as a metric, it means shit to me". The lane bot is dropped as a bot and as the bar. His base layout is one concept among others, and a learner may find its own layout. The brute force learner and the concept learner iterate without stopping until they hold to night 9 (my reading of "game 9"). Reports give how far each gets, the night it falls on per game, never a total over games.
- 2026-11-23 Learners have every choice (his words, in chat): "Why doesn't the concept learner doesn't have more things to build ? They should have all the choices". Both learners can choose everything a player can: every building, every tower, every upgrade and every command. Nothing is left out because a hand written plan did not use it.
- 2026-11-23 Learners must reach the last winter night, not win it (his words, in chat): "They don't have to win the last winter night but go up to there". The goal for both learners is to arrive at night 9 (the last winter night: winter is nights 7 to 9), so to hold nights 1 to 8. Losing on night 9 counts as reached.
- 2026-11-23 Every loss of the concept learner is analysed and fed back into the concepts (his words, in chat): "So everytime you see the concept learner loose, please analyse why and feed that back in the code of the concepts. Maybe it did wrong". After each lost game the cause is found (which night, which monsters, what the base lacked, which concept acted wrongly or not at all) and the concept code is corrected, then training goes on. The loop is: play, lose, find why, fix the concept, play again.
- 2026-11-23 Learners use all 12 cores, both at once (his words, in chat): "Perfect, yeah use the 12 cores, so 12 games in parallel, 6 each bots right ?". The brute force learner and the concept learner train at the same time, 6 games side by side each. This is his exception to one heavy run at a time: two learner chunks may share a turn; Unity builds, rules tests, bot runs and pushes still go one at a time and get their turn between chunks.
- 2026-11-23 Learners may not pick the storehouse (his words, in chat): "Oh also prevent them from using storehouse, cause I will probably get rid of that. So they can't select that." The storehouse is taken out of both learners' choices (build and upgrade, and any concept that builds one). The storehouse itself stays in the game until he decides to remove it.
- 2026-11-23 Quick lane for bot fixes (his words, in chat): "Can't we have quick fixes for the bots so we can iterate quicker ? We don't really need all the tests to run for this one beside some specific. Can you optimise that ?". A change that only touches the bots and the learners (tools/headless, tools/learner, tools/concept-learner) runs only the checks that concern bots, and its build does not wait behind the learners' training. The game's own code keeps its full checks.
- 2026-11-23 Every concept fault becomes a small test first (his words, in chat): "when you review why they lost or what they did wrong. I want you to create the same situation but easier for tests purposes (so way less data in it, just the essentials), you build the test, run it with the current version of tbe bot and it fails. Then you build the fix and modify the tests if necessary (but make sure it fails on the previous version) and then once a fix is there, you may deploy and train again. ... i want you to build a series of tests by correcting what the bot does and improve the logic as you go. i suppose ito nly works for the cocnept learner which uses hierarchical reinforcement learning". For each fault found in a lost game of the concept learner: rebuild the situation small (only the essentials), write a test that fails on the current bot, fix the concept, check the test passes and still fails on the version before the fix, then deploy and train again. The tests stay as a growing series that runs on every bot change.
- 2026-11-23 Towers are fed by organised supply lines (his words, in chat): "oh yeah obviously the tower must be fed. But I would organise that well. So one belt should feed many towers and havemultiple lumberjack or combiner at their input. Otherwise it rapidly becomes madness. So not sure how you can conceptualise that idea ?". A tower is always fed, and never by a private belt or a private camp of its own. My proposal for the concept (shift-game-design, not his words): a supply line is one main belt with makers (lumber camps, combiners) feeding its start and towers standing along it, each taking from it. The bot's choices become: start a line, add a maker to a line, add a tower on a line, lengthen a line. A line is in balance when its makers give at least what its towers use. His base recipe (one straight belt with towers on both sides) is one such line.
- 2026-11-23 Concept tests are isolated per concept (his words, in chat): "And isolate the tests of the concept learner I suppose for each concept. You could have some general ones when a combinations of concepts are together. But be smart about that and don't hesitate to ask my help". Each concept has its own small tests, which switch on that concept alone. A few combined tests cover concepts that only make sense together (a line, its makers and its towers). When it is unclear what the right play is in a situation, he is asked.
- 2026-11-23 Supply lines approved, overflow and merged belts to the base (his words, in chat): "I like the supply line idea, and you can have tower on both sides with junctions so that they are all fed by a single belt. Which economise space. Also when during day and tower full, the concept of overflow should kick in and install an overflow belt that routes the materials that are still produced but stuck to the base or merged with a belt that is going to the base. (always merge when you can) A belt building concept where the logic about bringing all the resources to base should understand that 1 belt per use case won't do and you have to merge them based on proximity and speed at which the makers / refiners are outputting ther." Three rules. (1) A supply line has towers on both sides, each taking from the one belt through a junction, to save space. (2) Overflow: by day, when the towers of a line are full and its makers still produce, the bot lays an overflow belt that carries the stuck materials to the base, or better joins a belt already going to the base; always merge when it can. (3) Belts to the base: never one belt per maker or per use; makers and refiners close to each other share one belt, merged by how near they are and how fast they output, so a shared belt is not asked for more than it carries.
- 2026-11-23 Counter decides which towers stand on a line (his words, in chat): "And the concept of conter should kind of tell what towers should be on that lane in the first place". The counter concept (which tower beats which monster) says which tower kinds a supply line should carry, from the monsters that will walk past it, before the towers are built, not only as a late answer.
- 2026-11-23 Where each tower stands, and the wall concept (his words, in chat): "For example, the closest the tower is from the rift probably should be an arrow tower because they can shoot danger from afar (archers). Adn closer to a wall should be volley cause they need enemies to stack. The balista also and closer to the cliff cause their range is bad and they should focus tanks. Wall concept should wall strategically based on the tower positions. and enemy coming. Wood are ok to slow enemies. Stone once there will be fire. Iron as soon as you can cause it protects well against most things. But you have to have towers shooting otherwise the wall only slow". Tower places on a line: arrow towers nearest the rift (long range, they pick off archers early); volley towers near a wall (monsters stack there); ballistas near the wall too and close to the cliff edge, because their range is short, aimed at tanks (my reading of "closer to the cliff": right at the edge above where the monsters pass). Walls: placed from where the towers are and which monsters come; a wall only goes where towers shoot at what it holds, since alone it only slows. Wood walls to slow; stone walls from the night fire monsters come; iron (reinforced) walls as soon as the bot can afford them.
- 2026-11-23 Tower places are not hard rules (his words, in chat): "The twoer stand isn't a hard thing but it makes sense when you look at the counter". The places above (arrow towers rift side, volley and ballista by the wall) are examples of what the counter logic gives, not rules to enforce: a place follows from the tower's range and from what it is there to beat. No hard check on them; a learner may place differently.
- 2026-11-23 A tower and its supply are one thing (his words, in chat): "Maybe they should have a concept of arrow + supply together instead of just one or the other. So oyu know really how many towers ready to fight and fighting you have". For both learners, building a tower means building a fed tower: the tower and its ammo supply go together as one choice, never one without the other. And both learners see the count that matters: how many towers are ready to fight (they hold shots) and how many are fighting, not how many towers stand.
- 2026-11-23 Brute force training stopped (his words, in chat): "Ok stop the brute force training. Allocate all the resources to the other bot". The brute force learner stops training; its code, its best way of playing and its replays are kept. The concept learner gets the whole Mac: all 12 cores.
- 2026-11-23 A concept's priority drops once its need is met, and it counts what is on its way (his words, in chat): "once the score is fulfilled i suppose it should go down, or at least if it has an idea of the future because supply takes time to arrive. I don't want it to be stuck or build lumber jack non stop becasue wood might be msising later." A concept's score is driven by how far its need is from being met, and what is already ordered counts as there: a camp under construction, wood on a belt, a maker's coming output. So the bot does not build camp after camp because wood is low right now, and does not sit stuck waiting.
- 2026-11-23 The concept learner becomes a small neural network (his words, in chat): "Since we have < 20 concepts, don't you think a neural network wouldn't be too much ? I want exactly that, to learn combinations of concepts". The concept learner gets a small hidden layer between the situation and the concept scores, so it can learn combinations (a tank coming and wood low; this concept together with that one). The plain weights stay beside it so the advice stays readable.
- 2026-11-23 How much gap is acceptable is learned, not fixed (his words, in chat): "But how do you define need ? For example you might want to have all the wood you need for what you'll use. Say 100 per min. But maybe going low now 80 per min is ok while you make the change to stone arrow which then will make our need in wood way lower ... Like some temporary gap are acceptable but how do you decide this ? They should be weight we train as well no ?". Need is not a fixed line in the code. The bot is given plain measured facts (supply against use now, the same once what is ordered has landed, how long the stock covers the gap) and the weights it trains decide how much gap it accepts and for how long.
- 2026-11-23 The network decides what, scripts and rules decide how; three loops (his words, in chat): "I want it to manage to prioritise what needs to be done. Then for execution, not sure what we should do besides help with script and rules. For example if it says we need more wood, ok so lumber jack is the next action and then where to put it we ahve only a set of trees that are out of archer's reach (that should be a static value of grid on the map) and then the rule of 4 trees max per lumber jack and close enough to where we want should be ok. Then the belt concept kicks in to join it to storage or turret and hten maybe another concept for overflow which are kind of optimisation, non essential but can greatly boost income so I would have different loops and the optimisation one always kicking in and not depending on priority. Priority should be erally having the towers we need for that night supplied and well positioned. Also all the towers should be preferable on height and cover the most walking distance of mnonsters. And walls should appear a lot to slow down or stop in combination with turret. But I expect the neural network to learn those connections as it goes through the game. So allow it to try thing sbut I think we have to box a bit the execution cause it has too much degree of liberty. Maybe some turret can be build around where lumber jacks are just to protect from aerial attacks but AFAIK 1 or 2 were enough". Rules: (1) the network only ranks what needs doing; where and how is boxed by scripts and rules. (2) Lumber camp: only by trees out of the archers' reach, read from a fixed grid of the map; at most 4 trees per camp; as near as possible to where the wood is wanted; then the belt concept joins it to the base or to towers. (3) Optimisation (overflow, merging) is its own loop that always runs and does not wait for priority. (4) The first priority is the towers needed for the coming night, fed and well placed. (5) Towers prefer high ground and the spot that covers the most of the monsters' walk. (6) Walls are used a lot, to slow or stop, always together with towers. (7) One or two towers by the lumber camps against flyers.
- 2026-11-23 The hero is an extra in training (his words, in chat): "Ok so let's take the hero as an extra so the game really learns. Because the hero can carry til night 5 which isn't a win in terms of the bot being smart". The concept learner trains and is tested with the hero not fighting, so nights are held by fed towers and walls. The hero still does his other jobs (building, repairing, carrying). A night held by the hero's kills does not count as the bot being good.
- 2026-11-23 First step: night 1 without the hero (his words, in chat): "For now try to not use the hero, have it learn to add some lumber jack for night 1 + the towers fed. i think 3 towers, one of each is enough. Probably need a sawmill also". The concept learner's first goal is to hold night 1 with no hero fighting. His hint of what that base looks like: a few lumber camps, 3 fed towers, one of each kind (my reading: one of each tower kind that can be built on day 1), and probably a sawmill. A hint to check the scripts against, not a fixed build order.
- 2026-11-23 One night at a time (his words, in chat): "So that should be the proper things for night 1. let's do might 1 by 1". The concept learner is taken up one night at a time: night 1 is settled first (the base above, no hero), then night 2, and so on. He says what the proper base for a night looks like when asked.
