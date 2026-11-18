No files changed.

### 1. “Focus first” icons differ

- Group selection: [FocusOrders.cs:117](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/UI/Scripts/FocusOrders.cs:117) maps the five focus words to sprites. Boss uses `rift_mother`.
- Single tower: [StatsCard.cs:252](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/UI/Scripts/StatsCard.cs:252) builds a different row. [StatsCard.cs:580](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/UI/Scripts/StatsCard.cs:580) uses `golem` for Boss, while [StatsCard.cs:590](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/UI/Scripts/StatsCard.cs:590) separately draws Nearest and Weakest.

The two panels have independent icon implementations, so they have drifted. Put the five focus icons in one helper and use it for the single-tower slots for Nearest, Weakest, Flyers, Boss and Archers:

```diff
- static (UiIcons.Group, string) Picture(string word)
+ internal static (UiIcons.Group, string) Picture(string word)

- string kind = word == "boss" ? "golem" : "bone_archer";
- UiIcons.Apply(pic, UiIcons.Group.Enemies, kind, catalog.EnemyColor(kind));
+ var (group, kind) = FocusRow.Picture(word);
+ UiIcons.Apply(pic, group, kind, Color.white);
```

Also route the tower’s rules `Nearest`, `Weakest` and `FlyersFirst` through that helper instead of `RulePicture`.

### 2. Repair and Rebuild shortcut

Current checkout does not actually bind both to R:

- [CardKeyPlan.cs:14](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/UI/Scripts/CardKeyPlan.cs:14) has `Repair = "Y"` and `Rebuild = "R"`.
- Single Rebuild is bound at [Panels.cs:210](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/UI/Scripts/Panels.cs:210).
- Group shortcuts are bound at [GroupPanel.cs:115](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/UI/Scripts/GroupPanel.cs:115), with Rebuild and Repair resolved separately at [GroupPanel.cs:123](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/UI/Scripts/GroupPanel.cs:123).
- The global Repair tool is also Y at [BarKeyMap.cs:16](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/UI/Scripts/BarKeyMap.cs:16).
- A selected wall has repair text but no Repair button at [Panels.cs:362](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/UI/Scripts/Panels.cs:362).

Rule: R means Restore. On one selection it sends `RepairWall` for a hurt wall or `Rebuild` for a ruin. On a group it sends both `Commands(Act.Repair, s)` and `Commands(Act.Rebuild, s)`.

Do not merely bind both buttons to R. [CardKeys.cs:44](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/UI/Scripts/CardKeys.cs:44) clicks only the first matching button, and Rebuild comes first. The smallest safe structure is:

```csharp
const string Restore = "R";
// single: hurt wall -> RepairWall; ruin -> Rebuild
// group: RestoreCommands = Repair commands followed by Rebuild commands
```

Bind that one contextual action to R and leave the two group actions separately clickable if desired.

### 3. Ox hits normally instead of charging

The decision begins at [World.Bosses.cs:17](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/sim/Core/World.Bosses.cs:17), with target selection in `StartCharge` at [World.Bosses.cs:411](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/sim/Core/World.Bosses.cs:411).

It falls through to an ordinary wall attack when:

- Its ability recovery timer is positive, line 35.
- Charging is disabled by zero `ChargeWithin` or `ChargeDamage`, line 38.
- No live wall midpoint is ahead of its facing, lines 416 to 424.
- The midpoint is more than the ox radius sideways from its facing, line 424.
- The run distance is below `-0.5` or beyond `ChargeWithin`, lines 425 to 426.
- Under rule 29, the geometrically selected wall ID is not exactly the first wall ID on its route, line 432.

After that, the normal walker path calls `AttackBlocker` at [World.Combat.cs:1332](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/sim/Core/World.Combat.cs:1332) or [World.Combat.cs:1353](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/sim/Core/World.Combat.cs:1353).

The most suspicious condition is rule 29’s exact-ID comparison. The geometric search uses wall midpoints, while the route can name an adjacent piece of the same wall line. Select the route wall first instead:

```diff
+ int wanted = Rules >= RulesOxRoute
+     ? WallOnOwnRoad(s, k, pos, k.ChargeWithin + k.Radius + Grid.CellSize * 2f)
+     : 0;
+ if (Rules >= RulesOxRoute && wanted == 0) return false;
  ...
+ if (wanted != 0 && tw.Id != wanted) continue;
  ...
- if (Rules >= RulesOxRoute && WallOnOwnRoad(...) != Walls.items[best].Id) return false;
```

Using `ClosestOnSegment` instead of the wall midpoint at line 420 would also make the geometric test less fragile.

### 4. Boss destroys a stake trap

The rule is in [World.Traps.cs:127](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/sim/Core/World.Traps.cs:127). At lines 154 to 157, an enemy is “big” when it is a boss or its radius is at least `bigRadius`; it consumes `bigCharges`, and the trap is removed when its remaining charges reach zero.

Current content is [buildings.json:53](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/content/buildings.json:53): 8 total charges, 3 per big enemy, radius threshold 0.8. Therefore a fresh trap survives two bosses, going 8 to 5 to 2, and the third destroys it. One boss destroys it only when it already has 3 or fewer charges. Each enemy triggers a given trap only once.

If bosses should consume only one charge, the smallest change is:

```diff
- "bigCharges": 3
+ "bigCharges": 1
```

### 5. Stake trap drag stops at four tiles

- Sim data defaults to four at [Tables.cs:212](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/sim/Core/Tables.cs:212).
- The content loader also defaults to four at [Content.cs:936](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/sim/Game/Content.cs:936).
- Actual content says four at [buildings.json:53](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/content/buildings.json:53).
- Sim refuses longer rows at [World.Traps.cs:22](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/sim/Core/World.Traps.cs:22).
- `"shape": "trap"` enters trap placement through [BarPlan.cs:81](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/UI/Scripts/BarPlan.cs:81).
- UI independently hard-caps the drag at four in [PlacementTool.cs:681](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/UI/Scripts/PlacementTool.cs:681) and line 691. Stamp reconstruction repeats that cap at [PlacementTool.Stamp.cs:401](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/UI/Scripts/PlacementTool.Stamp.cs:401).

Use zero to mean unlimited:

```diff
- if (n > k.MaxTiles) return "too_long";
+ if (k.MaxTiles > 0 && n > k.MaxTiles) return "too_long";

- public int MaxTiles = 4
+ public int MaxTiles = 0
```

Change the loader default and content `maxTiles` to `0`. Add `maxTiles` to `BarEntry` and `BarRow`, read it in [UiGameBridge.cs:1966](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/Bridge/UiGameBridge.cs:1966), and pass `int.MaxValue` to `RowPlan.Spots` when it is zero. Remove the “up to 4” tooltip text. The map bounds, blocked tiles and available materials will then be the only practical limits.