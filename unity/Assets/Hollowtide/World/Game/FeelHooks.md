# Feel hooks

For the feel layer (shift-feel, `World/Feel/`): everything that happens in the world, as C# events you subscribe to from your own MonoBehaviour, plus lookups for transforms and item looks. You never need to edit a shift-world file to add an effect. The code is `World/Game/FeelHooks.cs`.

How it runs: WorldGame raises the events once per frame, on the main thread, after it takes the frame's snapshot. Every position is in world space (Unity metres, y up, the map's x and y become x and z). Ids are the sim's ids, the same ones the UI sees.

Subscribe once, for example in `Awake`, and keep the handler on a static method or check that your object still exists: a new run (Play again, a map switch) rebuilds the world but does not clear the events.

## Events

| Event | Arguments | When |
|---|---|---|
| RunStarted | none | a new world is ready: the first run and every later one (Play again, a map switch). Drop anything keyed by an old id here; ids can repeat. Subscribe before the scene loads to catch the first one |
| BuildingPlaced | id, kind, where | a building went down |
| BeltItemArrived | building id, item, building position | an item came in by belt to a building (a tower's hopper, a refiner, a storehouse) |
| BuildingProduced | building id, item, building position | a building made an item: a lumber camp or mine output, a refiner's product |
| HeroLoaded | item, source id, from, to | one item went onto the hero's back; from is the node or building it came from, to is the hero |
| HeroGatherTick | node id, item, node position | one item gathered by hand from a node: one swing's worth (the sim's HeroGathered) |
| HeroUnloaded | item, target id, from, to | one item left the hero's back; from is the hero, to is the Hearthfire, storehouse, tower or wall |
| HeroStackFull | item | a column on his back is full, so gathering or loading stops (the sim's HeroStackFull) |
| PileAdded | item, count, from, to | the Hearthfire pile grew; from is where the items came from (the hero, a storehouse, a taken-down building, a ruin), to is the fire |
| PileSpent | item, count, from, to | the pile shrank; from is the fire, to is where they went (the new building, belt or wall) |
| NodeDry | node id, item, node position, emptied by | a node ran out; emptied by is a drill's id or the hero's |
| Bounced | target id, projectile kind, where | a hit that did no damage (immune or armoured): the tink, the husk's block |
| ProjectileLanded | shooter id, projectile kind, where, splash radius, effect seconds | any shot came down, hit or miss (shift-world already draws the landing and its ground mark) |
| EnemySpawned | new id, kind, where, parent id | an enemy dropped by another (the rift mother's runners); shift-world draws a purple ring |
| EnemyAtPortal | slot in the snapshot's enemies, kind, where, the portal (PortalPlane) | a new enemy stands at a rift's portal, any wave or admin spawn: start its walk out here. Within a frame of the sim making it; the rift warden and a rift mother's runner dropped near a portal count too |
| TowerFired | tower id, projectile kind, items left, target id, target position | a tower shot; items left is the total in its hoppers after the shot; the target is what it aimed at (turn the archers, the nozzle, the arm toward it) |
| BuildingStallChanged | building id, before, after | why a building is idle changed: "" (working), node_empty, waiting_for_input, output_full, frozen |
| FireBreath | enemy id, the mouth, facing in the sim's degrees (0 east, counter-clockwise from above), half angle in degrees, length in metres | the bone dragon breathes fire, raised on the sim tick it starts. shift-world plays the attack clip |
| ChargeStarted | enemy id, from (the ox now), to (the target point), seconds the run takes | the rift ox charges a wall piece. shift-world plays its gallop |
| ChargeHit | enemy id, where, true when the piece broke outright | the charge lands |
| GroundCrushed | enemy id, its centre, reach in metres, where each unit it killed stood | the skull colossus crushes the ground. shift-world drops its body and draws a dust ring out to the reach |
| TreeTrampled | the tree's node id, where it stood (on the ground) | a boss of size 4 or more trod it down. NodeRemoved removes the tree the same tick; this comes first |
| Destroyed | building or wall id, its kind, where, true when it burnt down | a building or wall piece died, from any cause |
| EnemyLeapt | enemy id, kind, from, where it lands, seconds in the air | the bone hound leaps a wall. shift-world plays its jump on an arc over the wall; the landing sound plays after the air time |
| TowerShot | tower kind (arrow_tower, catapult, flame_tower, frost_tower, tesla_tower, holy_tower), muzzle, direction | the drawn shot leaves an oak tower: in the frame the tower's firing loop releases it, which is the sim's shot. Muzzle is where it leaves in the world (the bolt, the stone at the top of the throw, the fireball, the shard, the coil, the light), direction a unit vector toward the target. The drawn shot starts at the muzzle and joins the sim's path within 3 m |

FeelHooks.Shake(amount) shakes the camera (0 to 0.6). A look check, -feelboss bone_hound (or rift_ox, bone_dragon, skull_colossus), sends one boss out of the rift nearest the hero three seconds in, with the camera on that rift.

Example: a log flies from the hero into the fire.

```csharp
FeelHooks.HeroUnloaded += (item, targetId, from, to) => MyFlyer.Launch(item, from, to);
```

## Lookups

| Lookup | Gives |
|---|---|
| FeelHooks.Hero | the hero's root transform (the body moves with it) |
| FeelHooks.Building(id) | the root transform of a building's model, or null |
| FeelHooks.BuildingHalf(id) | half its width in metres: its footprint is its centre plus and minus this (a 4 by 4 storehouse 2, a 3 by 3 refiner 1.5, a tower 1), 0 if it is not on the map |
| FeelHooks.Node(simNodeId) | the root transform of a resource node (one tree or one boulder, drawn instanced under it), or null |
| FeelHooks.NodeLeft(simNodeId) | how much of the node is left, 0 to 1; 0 if it is not on the map |
| FeelHooks.NodeKind(simNodeId) | the node's kind: woods, stone, an ore; null if it is not on the map |
| FeelHooks.Portals | each open rift's portal plane: Centre on the ground, Out the way monsters walk (a unit vector), Width and Height in world units |
| FeelHooks.Item(name) | the item's look: Mesh, Material, Scale, Lift (its height above a belt), Turn (its resting rotation) |

## Clips

A character animation reaches a build only if it is listed in `World/Core/Clips.cs`. Name a clip as `Clips.WalkA`, not as text, so a clip that is not kept is a compile error. Not every model has every clip: `Clips.IdleB` and `Clips.RunC` exist only on the skeletons, for example.

## Burning

FeelHooks.Burning is one line per thing on fire, rebuilt every frame just before the events, so read it from Update. Each line has Id, Thing (0 wall piece, 1 building, 2 belt tile), Pos (its centre in the world), HalfWidth (metres) and SecondsLeft. shift-feel draws the flames from it; shift-world draws none.

## Worksites

FeelHooks.Worksites is one line per extractor and refiner, rebuilt every frame just before the events, so read it from Update. Each line has BuildingId, Kind (lumber_camp, forge...), Node (the sim id of the node it works now, 0 for none), Progress (0 to 1 toward its next item), Stall ("" means working, else node_empty, waiting_for_input, output_full, frozen), Wrecked and Rising (a frame still going up, no work yet; a thing coming down keeps working and stays false).

## Stores

FeelHooks.Stores is one line per tower and storehouse, rebuilt every frame just before the events, so read it from Update and do not keep the lines. Each line has BuildingId, Kind, Wrecked and Ammo: for a tower one AmmoLine per ammo it holds (Item, Shots, MaxShots), for a storehouse none.

FeelHooks.TowerRoof(buildingId) is a tower's roof height in metres above its root, 0 for anything else. FeelHooks.PileTotal is everything in the Hearthfire pile, added up, and FeelHooks.PileOf("arrow") is how many of one item it holds (0 for an unknown name). FeelHooks.GameSpeed is the game's speed now: 0 when paused, else 1, 2 or 3.

## Taking over a look

FeelHooks.NodesDrawnByFeel is a set of node ids: add one and the world stops drawing that tree or boulder, so you can draw a cut tree in its place. It empties when a new run starts.

FeelHooks.BuildingLooks maps a building kind to a function that makes its look under the root transform it is given. The world tries it first, for placed buildings and previews. It lasts across runs, so fill it once. The bar icons do not read it: they keep CampLook.

Art in Art/Feel goes into the art table like Art/Models, so `WorldKit.Model` and `ArtTable.Model` find it by file name.

## What shift-world already draws

So nothing is drawn twice:
- The hero's two carried columns, and items hopping on and off them one at a time (HeroLook, in World/Game).
- Belt items gliding on belts.
- The wood pile beside the Hearthfire, as logs growing with the wood count.
- Building shake and sparks on damage, rubble when destroyed, plank bits for broken belts.
- Hit flashes on enemies.

If shift-feel takes one of these over, say so and shift-world switches its own off.
