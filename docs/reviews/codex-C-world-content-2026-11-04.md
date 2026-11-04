## Findings

1. **Serious** [HeroLook.cs:75](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/World/Game/HeroLook.cs:75). Gathering and shooting both play `Idle`, and sword mode displays the axe. Scenario: the opening hand gather shows items and sound coming from a motionless hero, then the first night shows arrows leaving an idle body. Fix: map every `HeroState` to its proper clip and show bow, sword, axe, or pick for that action.

2. **Serious** [HeroLook.cs:109](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/World/Game/HeroLook.cs:109). `HeroStackFull` has no visual or sound subscriber. Scenario: the first stack reaches ten and gathering silently stops without the required cheer or full sign. Fix: subscribe to `HeroStackFull` and play the cheer, pooled sign, and one sound.

3. **Serious** [BeltRenderer.cs:38](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/World/Core/BeltRenderer.cs:38). Every belt item is extrapolated at full belt speed even when the sim has stopped it behind a full output. Scenario: a backed-up belt jitters forward between ticks and snaps back twenty times a second. Fix: snapshot each item's actual velocity or moving flag and extrapolate only moving items.

4. **Serious** [WorldGame.cs:913](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/World/Game/WorldGame.cs:913). The visible Hearthfire pile represents wood only. Scenario: stone, arrows, iron, coal, and lapis enter or leave the pile while nothing in the world changes. Fix: render tiered, instanced piles for every item kind from the snapshot counts.

5. **Serious** [Overlays.cs:26](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/World/Core/Overlays.cs:26). The health layer only reads enemies, and the world snapshot has no Hearthfire HP. Scenario: monsters reduce the fire from 500 to nearly zero with no world health bar before the loss screen. Fix: carry `HearthHp01` in the render snapshot and add it to the bar layer.

6. **Serious** [SoundPlayer.cs:90](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/World/Game/SoundPlayer.cs:90), [sounds.json:18](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/content/sounds.json:18). `HopperEmptyAtNight` is not an `EventType`, and the sound player never listens to `BuildingStallChanged`. Scenario: a tower empties during the first night and shows a UI alarm but never plays the promised audible warning. Fix: drive `HopperEmptyAtNight` from the derived stall transition and repeat it every ten seconds while empty at night.

7. **Serious** [CrowdRenderer.cs:203](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/World/Core/CrowdRenderer.cs:203), [WorldGame.cs:831](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/World/Game/WorldGame.cs:831). Projectile extrapolation uses hardcoded render speeds of 18 or 14 while the sim uses arrow 24, frost 16, and rock 12. Scenario: arrows lag, rocks overshoot, and all shots snap to their authoritative position every tick. Fix: copy projectile velocity into the snapshot and extrapolate from that value.

8. **Serious** [World.Combat.cs:281](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/sim/Core/World.Combat.cs:281). `Hit` carries only the damage kind, and there is no projectile landing event. Scenario: a fire arrow and a three-metre fire pot both arrive as the same `fire` hit, while a miss or empty splash produces no event from which to leave a ground mark. Fix: emit one `ProjectileLanded` event carrying projectile kind, splash radius, effect duration, and position.

9. **Serious** [World.Combat.cs:472](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/sim/Core/World.Combat.cs:472). The rift mother spawns runners without any event. Scenario: the night-three boss creates a runner from nothing with no purple burst, hole, or emergence sound. Fix: emit `EnemySpawned` with parent ID, new enemy ID, kind, and position.

10. **Serious** [FeelHooks.cs:39](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/World/Core/FeelHooks.cs:39). `TowerFired` drops the target ID that `ShotFired.Other` already contains. Scenario: archers, nozzles, coils, and catapult arms have no target direction for the tower motions in the VFX brief. Fix: add target ID or target position to `TowerFired`.

11. **Serious** [WorldGame.cs:332](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/World/Game/WorldGame.cs:332), [WorldOverlay.cs:300](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/UI/Scripts/WorldOverlay.cs:300). `CrowdRenderer.UseUnits` exists but WorldGame creates only an enemy crowd, while the UI still draws unit health bars. Scenario: a barracks produces an invisible archer or knight and its health bar later floats over empty ground. Fix: create a second baked crowd renderer with `UseUnits = true` and unit looks.

12. **Serious** [WorldGame.cs:251](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/World/Game/WorldGame.cs:251). World construction never instantiates the map's rifts or ruins. Scenario: enemies appear from empty ground, the player cannot see the expedition target, and ruin loot triggers where no ruin is drawn. Fix: add pooled rift and ruin renderers driven by open, visible, and looted state.

13. **Serious** [CrowdRenderer.cs:143](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/World/Core/CrowdRenderer.cs:143). Frozen and stunned enemies keep advancing their flipbook, and stunned enemies are not even tinted. Scenario: a frozen target continues walking in place under the blue tint. Fix: hold the frame when effect bits 4 or 8 are set and halve frame speed for bit 2.

14. **Serious** [CrowdRenderer.cs:198](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/World/Core/CrowdRenderer.cs:198). Projectiles and their point lights are culled by camera bounds but not by fog. Scenario: a tower at the reveal edge shoots a hidden enemy and the arcing shot rises above the fog sheet, exposing the hidden fight at night. Fix: reject projectile instances and lights whose current position is unrevealed.

15. **Serious** [World.Combat.cs:1003](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/sim/Core/World.Combat.cs:1003). A dead slot is freed in the same tick as `Died`, so the crowd renderer never receives a living `Dying` row despite baking death frames. Scenario: every enemy vanishes immediately and leaves only generic sparks. Fix: enqueue a pooled render-only corpse flipbook from `Died`, or retain `Dying` state for the clip duration.

16. **Serious** [buildings.json:116](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/content/buildings.json:116), [Sim.cs:187](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/sim/Game/Sim.cs:187). Per-level `healPerSecondByDay` values are ignored and every Hearthfire level heals at the top-level 2.75 rate. Scenario: growing to level five promises 5.5 healing per second but still heals at half that rate. Fix: load healing into `HearthfireLevel` and use the current level's value.

17. **Serious** [rings.json:5](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/content/rings.json:5), [check.py:121](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/content/check.py:121). Ring zero makes 300 arrows per minute for a tower consuming 120, while the checker validates only the unpatched base files and reports clean rates. Scenario: the teaching factory has a non-integer ratio of one fletcher to 2.5 towers despite the documented one-to-one rule. Fix: change the ring-zero output to four arrows per two seconds and run every check against each merged ring view.

18. **Serious** [BeltRenderer.cs:94](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/World/Core/BeltRenderer.cs:94). Every belt segment gets its own material, and adding one piece destroys and rebuilds the complete belt hierarchy. Scenario: a long factory produces hundreds of materials, draw calls, and property updates, then churns all of them on each placement. Fix: use one shared belt material with UV scale and phase supplied by mesh data or instanced properties.

19. **Serious** [SoundPlayer.cs:92](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/World/Game/SoundPlayer.cs:92). Sound dispatch creates enum strings and up to two concatenated detail keys for every event. Scenario: a busy night with many shots and deaths allocates strings every frame and causes avoidable browser garbage collection. Fix: precompute event and detail keys in arrays indexed by event and kind.

20. **Minor** [SoundPlayer.cs:49](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/World/Game/SoundPlayer.cs:49). Per-event `pitch` values in `sounds.json` are never read. Scenario: catapult rocks and pots play the frost whoosh at full speed instead of the configured 0.6 pitch. Fix: add `Pitch` to `Shot`, parse it, and pass it to `PlayClip`.

21. **Minor** [sounds.json:49](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/content/sounds.json:49), [SoundPlayer.cs:94](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/World/Game/SoundPlayer.cs:94). `WaveStarted.boss` can never be selected because wave events get no detail key and carry no boss flag. Scenario: the night-three boss wave starts without the configured roar. Fix: put the boss kind in `WaveStarted.Kind` and route it to the boss detail key.

22. **Minor** [WorldGame.cs:111](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/World/Game/WorldGame.cs:111). Feel hooks fire before the building renderer consumes the new snapshot. Scenario: a `BuildingPlaced` subscriber calls `FeelHooks.Building(id)` during the event and receives null for the model created later that frame. Fix: call `buildings.Show(cur)` before `FeelHooks.Raise`.

23. **Minor** [enemies.json:24](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/content/enemies.json:24), [World.Combat.cs:677](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/sim/Core/World.Combat.cs:677). `freezeAuraRadius` looks like content data but the loader ignores it and the sim always uses a hardcoded three metres. Scenario: changing the JSON value has no gameplay effect. Fix: load the radius into `EnemyKind` and pass it to `FreezeTowersNear`.

24. **Minor** [World.Combat.cs:147](/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/sim/Core/World.Combat.cs:147). Holy tower repairs mutate wall HP without raising `WallRepaired`. Scenario: a holy pulse mends a wall but the gold sparkle required by the VFX brief has no event to follow. Fix: aggregate repaired HP per wall and emit `WallRepaired` from the holy repair pass.

## Event audit

- `BuildingPlaced`: model appears and placement sound plays.
- `BuildingDestroyed`: model becomes a wreck, debris plays, and destruction sound plays.
- `ShotFired`: sound plays; only projectiles with travel time get a body, while flame, lightning, holy pulse, and melee have no launch visual.
- `Hit`: sparks and elemental bursts play; only rock and Hearthfire hits have landing sounds.
- `Died`: sound and generic sparks play, but the body disappears without its death clip.
- `ItemArrived`: hopper state changes and sound plays, but the event has no item-flight effect.
- `ItemProduced`: an output item may appear and sound plays, but the producing building has no motion.
- `UnitMade`: sound plays, but the unit body is not rendered.
- `WallDestroyed`: the wall disappears and sound plays, but there is no destruction effect.
- `BeltIgnited`: sound plays, but the belt has no burning look.
- `SunburnStarted`: sparks and sound play.
- `BuildingDamaged`: shake, sparks, and sound play.
- `BeltDestroyed`: the piece disappears, debris plays, and sound plays.
- `TowerFrozen`: sound and hover state react, but the tower has no frozen look.
- `PileAdded`: pile counts react, but only wood changes in the world and there is no sound.
- `PileSpent`: pile counts react, but only wood changes in the world and there is no sound.
- `NodeDry`: the node changes to stump or gravel; there is no sound.
- `Bounced`: a small tink effect plays; there is no tink sound.
- `HeroLoaded`: item flight and sound play.
- `HeroUnloaded`: item flight and sound play.
- `PhaseChanged`: lighting and loops react; dusk and day have one-shot sounds, while night only changes loops.
- `SeasonChanged`: snow, ice, lighting, and sound react.
- `WavePreview`: no world or sound reaction; silence is marked intentional.
- `WaveStarted`: no visible or audible reaction because the only configured sound is the unreachable boss detail.
- `HearthfireLevel`: flame size and sound react.
- `HearthfireOut`: the flame goes out; its silence is intentional because `RunLost` plays simultaneously.
- `RiftClosed`: sound plays, but there is no rift model to close.
- `HeroDied`: the hero vanishes and its sound plays, but Core also emits `Died.unit`, causing two death sounds.
- `HeroRespawned`: the hero reappears and sound plays, but there is no respawn ring.
- `RunWon`: the outcome UI and sound react.
- `RunLost`: the outcome UI and sound react.
- `RuinLooted`: sound plays, but there is no ruin model to change.
- `WallRepaired`: HP state changes, but no explicit visual or sound reacts.
- `HeroGathered`: chop sound and the paired load flight react, but the hero and node do not animate.
- `HeroStackFull`: nothing reacts.

## Checked and sound

- Building position and rotation use the sim's degree convention correctly.
- Destroyed buildings swap to a wreck model and keep their ID, position, and rotation.
- Enemy bodies and enemy health bars both use the same fog test.
- Fog textures upload only when `FogVersion` changes.
- Belt items, projectiles, health bars, hit effects, and enemy flipbooks use instanced drawing.
- Projectile lights are held in a fixed pool of six.
- Enemies use baked mesh frames rather than one Animator per enemy.
- Base content references, feeds, damage kinds, recipes, wave enemy names, and the counter matrix pass `content/check.py`.
- Ring-zero starting resources can buy its required first buildings.
- Wave entries above the selected ring are filtered by the content loader.
- Every audio file named by `sounds.json` exists.
