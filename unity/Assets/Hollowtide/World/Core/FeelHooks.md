# Feel hooks

For the feel layer (shift-feel, `World/Feel/`): everything that happens in the world, as C# events you subscribe to from your own MonoBehaviour, plus lookups for transforms and item looks. You never need to edit a shift-world file to add an effect. The code is `World/Core/FeelHooks.cs`.

How it runs: WorldGame raises the events once per frame, on the main thread, after it takes the frame's snapshot. Every position is in world space (Unity metres, y up, the map's x and y become x and z). Ids are the sim's ids, the same ones the UI sees.

Subscribe once, for example in `Awake`, and keep the handler on a static method or check that your object still exists: a new run (Play again, a map switch) rebuilds the world but does not clear the events.

## Events

| Event | Arguments | When |
|---|---|---|
| BuildingPlaced | id, kind, where | a building went down |
| BeltItemArrived | building id, item, building position | an item came in by belt to a building (a tower's hopper, a refiner, a storehouse) |
| BuildingProduced | building id, item, building position | a building made an item: a lumber camp or mine output, a refiner's product |
| HeroLoaded | item, source id, from, to | one item went onto the hero's back; from is the node or building it came from, to is the hero |
| HeroGatherTick | node id, item, node position | one item gathered by hand from a node: one swing's worth (also comes as HeroLoaded) |
| HeroUnloaded | item, target id, from, to | one item left the hero's back; from is the hero, to is the Hearthfire, storehouse, tower or wall |
| HeroStackFull | item | a column on his back reached its limit (10) |
| PileAdded | item, count, from, to | the Hearthfire pile grew; from is the hero when he unloaded there, otherwise a point above the fire |
| PileSpent | item, count, from, to | the pile shrank; from is the fire, to is what was just built (or the hero) |
| TowerFired | tower id, projectile kind, items left | a tower shot; items left is the total in its hoppers after the shot |
| BuildingStallChanged | building id, before, after | why a building is idle changed: "" (working), node_empty, waiting_for_input, output_full, frozen |

Example: a log flies from the hero into the fire.

```csharp
FeelHooks.HeroUnloaded += (item, targetId, from, to) => MyFlyer.Launch(item, from, to);
```

## Lookups

| Lookup | Gives |
|---|---|
| FeelHooks.Hero | the hero's root transform (the body moves with it) |
| FeelHooks.Building(id) | the root transform of a building's model, or null |
| FeelHooks.Node(simNodeId) | the root transform of a resource node's cluster (three trees or rocks), or null |
| FeelHooks.Item(name) | the item's look: Mesh, Material, Scale, Lift (its height above a belt), Turn (its resting rotation) |

## What shift-world already draws

So nothing is drawn twice:
- The hero's two carried columns, and items hopping on and off them one at a time (HeroLook, in World/Game).
- Belt items gliding on belts.
- The wood pile beside the Hearthfire, as logs growing with the wood count.
- Building shake and sparks on damage, rubble when destroyed, plank bits for broken belts.
- Hit flashes on enemies.

If shift-feel takes one of these over, say so and shift-world switches its own off.
