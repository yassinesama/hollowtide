# VFX brief: what every shot and every move should look like

Written 2026-11-04 by shift-game-collect-info for section 3 of /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/REVIEW-PLAN.md. VFX means visual effects: the flames, sparks, trails, flashes and ground marks that are not the model itself. This page says, for each shot, each move and each tower, what to copy, why it reads from our high camera, and how to build it with what the project already has.

Who builds what: shift-world builds the shots (section 2), the status looks (section 3) and the tower motions (section 6). shift-feel builds the hero (section 4), the units and the enemies (section 5). Every item names the owner.

Yassine's two sentences that set the bar: the fireball must look like a fireball, not a red ball. Frost must leave a frost area on the ground.

Every link below was opened on 2026-11-04 and loaded. Wiki pages were chosen over videos because they have a still picture of the effect at the top and an animation further down, and they stay up. Where a video is the best reference the timestamp is given.

## 1. Rules that apply to everything seen from a high camera

Our camera is far and tilted down (Warcraft 3 style, see DESIGN.md section on the look). From there a unit is about 40 pixels tall on a laptop and 25 on a phone. These rules follow from that.

1. **Size before detail.** An effect must be at least as wide as the unit it touches, or it is invisible. A fireball the size of an arrow head is a red dot. Rule of thumb: shot 0.5 to 0.8 m across, burst 2 to 3 m across, ground mark as wide as the splash radius in content (frost 2 to 2.5 m, rock 2.5 m, pots 3 m).
2. **Three beats.** Every shot has a start (the tower moves or flashes), a travel (something crosses the gap, with a tail so the eye can follow it) and a landing (a burst plus a mark that stays). A shot without a landing looks like it missed.
3. **One colour per element, and only that colour.** Orange and yellow is fire, pale blue and white is frost, white with a yellow core is lightning, warm white and gold is holy, grey and brown is rock, pale wood is arrows. Never mix; a blue fire reads as frost from far away.
4. **Ground marks last longest and are seen most.** From above, the ground is most of the picture. A scorch ring that fades over 4 s, a frost circle that fades over the slow time, a dust ring after a rock: these tell the player what hit where even if they missed the shot.
5. **A flash of light reads where particles do not.** A point light for 0.1 s on landing, or a white flash on the target, is seen on a phone where a handful of sparks is not. Lights are capped (8 at once, see PERFORMANCE.md), so the flash goes to the landing, never to the travel.
6. **Silhouette over texture.** A move must change the character's outline: an arm up, a body bent, a weapon out wide. A move that only moves fingers is a still picture from our camera.
7. **Hit stop and shake are part of the effect.** A 50 ms freeze of the target on a hit and a 2 px camera shake on a big landing do more than another hundred particles. The talk that explains this in 15 minutes: https://www.youtube.com/watch?v=AJdEqssNZ-U (Vlambeer, "The art of screenshake").
8. **Budget.** One pooled particle system per shot kind, never one per shot. Trails and ground marks are flat quads drawn with Graphics.RenderMeshInstanced, the same path as the belt items. Full rules: /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/PERFORMANCE.md

Where the data comes from: the world code already receives a ShotFired, Hit, Died and Bounced event with a position and the projectile kind (sim/Game/Commands.cs, the EventType enum), the snapshot carries each enemy's status byte (burning, slowed, frozen, stunned) in Enemies.Effects, and FeelHooks raises TowerFired and BuildingStallChanged for the towers (unity/Assets/Hollowtide/World/Core/FeelHooks.cs). Nothing below needs a change in the sim.

What the game draws today (unity/Assets/Hollowtide/World/Game/WorldGame.cs, ShotLook and the Hit branch near line 130, commits 627e114 and c95eeec): every shot is a sphere 0.35 m across (0.5 m for rocks and pots), coloured per kind, with a flat trail for hot, cold and heavy shots and a point light for hot, cold and electric ones. Arrows use the arrow mesh, fly in an arc and stay stuck a moment on a hit. On a hit the enemy flashes white and flinches, glows orange while burning and blue while slowed or frozen. A fire hit spawns a burst of 0.4 m sparks, a frost hit 0.32 m sparks, a rock hit 0.5 m dust plus a small camera shake, a bounce a grey tink. So the three beats exist in a small form. What is missing, and what this brief asks for, is size (the bursts are half the splash radius), the ground marks that stay, the shape of the fireball and the flame cone, the chain shape of the arc, the holy ring, frozen and stunned looks that stop the body, and every moving part on a tower, hero, unit and enemy.

## 2. The shots

What ammo makes what shot (content/buildings.json): the arrow tower shoots arrow, ironArrow and fireArrow. The flame tower sprays a flame cone 60 degrees wide and 5 m long. The frost tower throws a frost shot that splashes 2 m (lapis, slow) or 2.5 m (frost crystal, freeze). The lightning tower throws an arc that jumps to 3 (copper) or 6 (silver, stun) enemies. The light tower sends a holy pulse 6 m across. The catapult throws a rock (2.5 m splash), a fire pot or an ice pot (3 m splash). Owner of this whole section: shift-world.

### 2a. The fireball (the catapult's fire pot, and the fire arrow's head)

Reference: Firebolt in Warcraft 3, https://warcraft.wiki.gg/wiki/Firebolt (the picture at the top shows the shape: a bright core with a tail twice as long as the core). For the landing and the scorched ground: Flamestrike, https://warcraft.wiki.gg/wiki/Flamestrike (a ring of fire on the ground that keeps burning after the hit). For a fireball with a long wobbling tail seen from above in 2D: Flamelash in Terraria, https://terraria.wiki.gg/wiki/Flamelash

Reads because:
1. The core is white-yellow, not red. Red is dark from far away; a fireball is bright in the middle and orange only at the edge of the tail.
2. The tail is longer than the ball and points backwards along the flight, so the eye reads the direction before the ball arrives.
3. It lands. A burst two to three times the ball's width, then a black-brown scorch ring on the ground that fades over about 4 s. The scorch is what the player sees when they look back.

Hollowtide: a flat quad 0.7 m, white-yellow centre fading to orange, that always faces the camera, plus a tail of 5 to 8 quads of the same picture getting smaller and darker behind it (this is a cheap trail, no particle system). Two or three small smoke quads peel off the tail each second and drift up. On Hit: a 2.5 m orange burst quad for 0.3 s, a point light for 0.15 s, a 3 m scorch ring quad on the ground that fades over 4 s, and the camera shakes 2 px. The fire arrow is the same picture at 0.35 m stuck on the arrow mesh, no shake on landing.

### 2b. The flame cone (the flame tower and the pyromancer)

Reference: Scorch in Mindustry, https://mindustry.fandom.com/wiki/Scorch (a short, wide, flickering cone that touches the ground; the animation on the page shows how little travel it has). Breath of fire style in Warcraft 3: Blood Mage's Flame Strike page above for colour.

Reads because:
1. It is a cone, not a line. From above the width at the far end is the whole point: the player sees everything inside the wedge burn.
2. It flickers. Three or four flame tongues of different length that change every frame make it alive; a steady cone looks like a yellow triangle.
3. The ground under the cone glows and keeps a short scorch; enemies inside carry the burning look (section 3) so the damage is visible after the cone stops.

Hollowtide: 6 to 10 flame quads spawned at the tower mouth per second, each flying 5 m along the aim with a random spread inside the 60 degree cone, growing from 0.3 to 1.2 m and fading from white-yellow to orange to transparent over 0.4 s. The pyromancer is the same at 4 m with half the quads. One point light at the tower mouth while firing, none per quad.

### 2c. The frost shot and its frost area

Reference: Frost Nova in Warcraft 3, https://warcraft.wiki.gg/wiki/Frost_Nova (a pale blue burst that spreads out along the ground in a ring and leaves ice crystals standing). Crystal Nova in Dota 2 for the modern version of the same: https://dota2.fandom.com/wiki/Crystal_Maiden (second ability, the ground stays white-blue for a moment and everyone inside is tinted). For the slowed and frozen look on the enemy: Frost Armor, https://warcraft.wiki.gg/wiki/Frost_Armor (a blue rime over the unit with mist coming off it). For a frost turret in a factory game: Wave with cryofluid in Mindustry, https://mindustry.fandom.com/wiki/Cryofluid

Reads because:
1. The shot is small and the area is big. The travelling shard is a pale blue spike with a short mist tail; the landing is a ring that spreads outwards to the splash radius in about 0.2 s. The spreading is the frost.
2. The ground stays white. A rime circle (a pale blue-white quad with a ragged edge) sits on the ground for the slow time and fades. Three to five small ice crystals (thin upright quads, pale blue) stand in the circle and shrink away with it.
3. Enemies inside are tinted blue and trail mist. The tint is what tells the player the slow is working, from any distance.

Hollowtide: travel is a 0.5 m pale blue diamond quad with a 3 quad mist tail. On Hit: a ring quad that scales from 0 to the splash radius (2 m lapis, 2.5 m crystal) in 0.2 s and fades, a rime circle quad of the same radius that lives for slowSeconds (2 s) or freezeSeconds (2 s) and fades out over the last 0.5 s, four crystal quads in the circle. A pale blue point light for 0.15 s. The ice pot from the catapult is the same landing at 3 m with the pot flying like the rock.

### 2d. The lightning arc

Reference: Chain Lightning in Warcraft 3, https://warcraft.wiki.gg/wiki/Chain_Lightning (one jagged line from the caster to the first target, then a new line from target to target; each line is white with a blue-yellow glow). Arc in Mindustry, https://mindustry.fandom.com/wiki/Arc (short random lightning seen from above, redrawn every frame so it crackles). Tesla x104 in Kingdom Rush for a tower that does it: https://kingdomrushtd.fandom.com/wiki/Tesla_x104 (the coil charges, sparks climb, then the arc jumps).

Reads because:
1. It is jagged. A straight line is a laser. Six to ten segments with random sideways offsets, redrawn two or three times over 0.15 s, is lightning.
2. It is instant and it flashes. There is no travel; the whole chain appears in one frame, every target gets a white flash, and the line is gone in 0.15 s. The flash is what the eye keeps.
3. The chain is visible as a chain. Each jump is a separate line that starts at the previous enemy, so the player sees the shot hop 3 or 6 times and understands what copper against silver buys.

Hollowtide: on ShotFired for an arc, draw a line strip (a LineRenderer or a ribbon of quads) from the tower top through each hit enemy in the order the Hit events arrive on the same tick, 8 segments per hop, sideways jitter 0.3 m, white core 0.08 m wide over a pale yellow glow 0.25 m wide, redrawn 3 times in 0.15 s then gone. Each target: a white flash (section 3) and three spark quads. One point light at the tower top for 0.1 s. Silver adds the stun look (section 3).

### 2e. The holy pulse

Reference: Holy Light in Warcraft 3, https://warcraft.wiki.gg/wiki/Holy_Light (a column of warm light and a ring on the ground). Thunder Clap for the expanding ring shape seen from above: https://warcraft.wiki.gg/wiki/Thunder_Clap (a ring that grows from the caster to the full radius with a wave in the ground). Holy Order in Kingdom Rush for a tower doing it: https://kingdomrushtd.fandom.com/wiki/Holy_Order
Purification in Dota 2 for the colour: https://dota2.fandom.com/wiki/Omniknight

Reads because:
1. It is a ring, not a ball. A warm white ring that grows from the tower to 6 m in 0.4 s is readable at any size, and the growing tells the player the range.
2. It is warm white and gold, with upward motion. A few thin light shafts rising from the ring and fading sell "holy" with nothing else.
3. Ghosts react. Every ghost it touches flashes white and loses its blue, and walls in range get a small gold sparkle when mended (WallRepaired event). Without the reaction the pulse looks decorative.

Hollowtide: a flat ring quad on the ground scaling from 0.5 m to 12 m across (6 m radius) in 0.4 s, fading from warm white to transparent, plus 6 upright shaft quads 1.5 m tall placed on the ring at 0.2 s and rising 1 m while fading. Ghosts hit: white flash and a gold tint for 0.3 s. One gold point light at the tower for 0.3 s. Walls mended: 3 gold spark quads over the wall.

### 2f. The catapult rock

Reference: Catapult in Warcraft 3, https://warcraft.wiki.gg/wiki/Catapult_(Warcraft_III) (the arm snaps, the rock flies high, the landing is a dust ring and debris). Mangonel in Age of Empires 2 for the arc and the spread: https://ageofempires.fandom.com/wiki/Mangonel_(Age_of_Empires_II)
Ripple in Mindustry for a shell seen from straight above: https://mindustry.fandom.com/wiki/Ripple (the trick is the shadow: the shell grows and its shadow stays on the ground so the height is readable). Tower Factory's first catapult splash shot: https://www.youtube.com/watch?v=kIUFvc19oOQ at 13:17, the moment Matt says it is satisfying.

Reads because:
1. The arc is high and the shadow stays on the ground. From above, height is only visible as the gap between the rock and its shadow. A rock that gets bigger as it climbs and smaller as it falls, with a dark blob under it, reads as a thrown thing.
2. The landing is heavy: a dust ring the size of the splash, four to six rock chips flying out and falling, a crack mark on the ground that fades, and a camera shake.
3. The catapult itself moves (section 6). A rock that appears from a still tower reads as a bug.

Hollowtide: the rock already flies with Arc 5 (ShotLook); add a shadow quad on the ground under it that keeps the ground position while the rock climbs, and scale the rock from 0.5 to 0.7 m at the top of the arc. On Hit: a 2.5 m dust ring quad for 0.5 s, 5 grey chip quads thrown out and down over 0.4 s, a 1.5 m crack quad that fades over 3 s, camera shake 3 px for 0.15 s, enemies in the splash get the hit flash. The fire pot and ice pot fly the same way with their own landing (2a, 2c).

### 2g. Arrows (plain, iron, fire)

Reference: Archer in Age of Empires 2, https://ageofempires.fandom.com/wiki/Archer_(Age_of_Empires_II) (the arrows arc, fall and stick in the ground for a few seconds when they miss). Archer Tower in Kingdom Rush: https://kingdomrushtd.fandom.com/wiki/Archer_Tower (a thin arrow with a light tail, and the archers on the tower visibly turn and draw). Tower Factory's acorn cannon two-shotting at 04:08 in the video above shows how small a shot can be and still be seen when it has a tail and a hit.

Reads because:
1. The arrow is thin and dark with a short pale tail. From above a plain arrow is a line 0.6 m long; the tail doubles its length and makes the direction readable.
2. It arcs, and it sticks. A miss plants the arrow in the ground at an angle for 2 s and fades. A hit plants it in the enemy (a stuck arrow quad on the enemy for a second) and the enemy flinches.
3. The three kinds are told apart by the head only: plain is wood, iron has a grey head and no tail, fire has the small flame from 2a and a light.

Hollowtide: keep the arrow mesh (Scale 1.4, Arc 2.5) and the stuck arrow that exists (StickArrow). Add a 2 quad pale tail, a stuck arrow on the ground tilted 60 degrees for 2 s on a miss, and on Bounced keep the grey tink that exists but make it white and twice the size (0.08 m is invisible from the camera) and let the arrow itself bounce off sideways as a quad spinning for 0.3 s (section 5, husk).

## 3. The status looks on an enemy

The snapshot carries each enemy's Effects byte; the crowd renderer draws a tint per instance already (CrowdRenderer, the per instance colour). Owner: shift-world.

- **Hit flash.** Exists since commit 627e114: the enemy flashes white and flinches away from the shooter. Keep it, and add a 50 ms hit stop (the enemy's flipbook frame does not advance) on fire, rock and holy hits. Reference: any Vlambeer game, see the talk linked in section 1.
- **Burning.** The orange glow exists. Add 2 small flame quads from 2a that sit on the enemy and flicker, and one smoke puff per second, so a burning enemy is seen from the far camera. Reference: Lava Spawn in Warcraft 3 for the colour of a burning body, https://warcraft.wiki.gg/wiki/Lava_Spawn_(Warcraft_III)
- **Slowed.** The blue glow exists. Add: animation at half speed (the flipbook frame rate follows the speed), a wisp of mist every second. Reference: Frost Armor page in 2c.
- **Frozen.** Pale blue tint 70 percent, animation stopped, a 1 m ice block quad around the enemy (pale blue, semi transparent, with a white edge), and two crystals. When it ends the block breaks into 4 chips. Reference: Frost Nova in 2c, and the frozen building look of the Frost Wyrm, https://warcraft.wiki.gg/wiki/Frost_Wyrm_(Warcraft_III)
- **Stunned.** Animation stopped, three small yellow stars (quads) circling 0.5 m above the head. Reference: the stars over a stunned unit in Thunder Clap, link in 2e.
- **Sunburn (a ghost caught in light, dies within 5 s).** The ghost loses its blue, goes warm white, and sheds 3 white wisps per second that rise. Reference: Divine Shield's gold glow, https://warcraft.wiki.gg/wiki/Divine_Shield

## 4. The hero (the Barbarian, KayKit rig)

The hero is Characters/Barbarian on the shared KayKit rig (HeroLook.cs). The rig already contains every clip named below; the list was read from the fbx on 2026-11-04. Props in the rig: 1H_Axe, 1H_Axe_Offhand, 2H_Axe, 1H_Sword, 2H_Sword, 2H_Crossbow, 1H_Wand, 2H_Staff, Barbarian_Round_Shield, Mug. There is no bow or pick prop: the bow is a thin bent quad with a line, the pick a cube on a stick, both made in code like the golem. Owner: shift-feel.

### 4a. Bow: draw and release

Reference: Archer in Warcraft 3, https://warcraft.wiki.gg/wiki/Archer_(Warcraft_III) (a clear draw with the bow arm out, then a snap release; the model turns to face the target first). Kingdom Rush Archer Tower in 2g for the version seen from above.

Reads because:
1. The hero turns to face the target before anything else. Facing is the biggest silhouette change from above.
2. The draw holds for a beat (0.2 s) with the bow arm fully out, then the release is one frame. Hold then snap is what the eye reads as a shot.
3. The arrow leaves from the hand, not from the hero's centre, with the 2g tail.

Hollowtide: turn to target over 0.1 s, play 2H_Ranged_Aiming for the hold, 2H_Ranged_Shoot on the shot tick (bowShotsPerSecond 1.0 gives 1 s per cycle, so hold 0.3 s, shoot 0.3 s, idle 0.4 s), spawn the arrow at the right hand bone. HeroState Shooting is in the snapshot.

### 4b. Sword: swing with a trail

Reference: Blademaster in Warcraft 3, https://warcraft.wiki.gg/wiki/Blademaster_(Warcraft_III) (a wide horizontal slash where the blade leaves a short white arc). Juggernaut's Blade Fury in Dota 2 for the trail colour and width: https://dota2.fandom.com/wiki/Juggernaut

Reads because:
1. The swing is horizontal, because from above a horizontal arc is a full circle segment and a vertical chop is a line.
2. The trail is a white crescent 1.8 m across (the sword range) that lives 0.15 s. The crescent is the hit area drawn for the player.
3. The target flashes and flinches the same frame (section 3). A swing that does not move the target reads as a miss.

Hollowtide: 1H_Melee_Attack_Slice_Horizontal with the 1H_Sword prop, swordHitsPerSecond 1.2 so the clip is played at 1.2 times speed, a crescent quad 1.8 m across at hip height facing up, white fading to transparent over 0.15 s, rotated to the facing. Alternate with 1H_Melee_Attack_Slice_Diagonal every second swing so it does not loop.

### 4c. Axe: chop (gathering wood)

Reference: Villager in Age of Empires 2, https://ageofempires.fandom.com/wiki/Villager_(Age_of_Empires_II) (the lumberjack animation: overhead chop, pause, chop; chips fly from the tree at the hit). Peasant in Warcraft 3: https://warcraft.wiki.gg/wiki/Peasant_(Warcraft_III)

Reads because:
1. Overhead. The axe goes above the head and comes down, the biggest vertical silhouette change, and from above the raised axe is a long line sticking out of the body.
2. Something leaves the tree on the hit: 3 wood chips (small brown quads) thrown out and falling, and the tree shakes 2 degrees.
3. The rhythm matches the item rate: one chop per gathered item (gatherSecondsPerItem 1.0), and the item hops onto the back at the chop, so sound, chip and hop land together.

Hollowtide: 2H_Melee_Attack_Chop with the 2H_Axe prop (the Barbarian's own axe), one cycle per second, on HeroGathered: 3 chip quads from the node, the node's tree shakes, and the item flies to the back (HeroLoaded is already listened to). Turn to face the node first.

### 4d. Pick: swing (gathering stone and ore)

Reference: the same Villager page, the miner animation (a sideways swing into the rock, sparks and grey chips at the hit), and the Peasant page above for the gold mine version.

Reads because:
1. It is sideways and low, which is different from the overhead axe, so the player can tell from above whether the hero is at a tree or at a rock.
2. The chips are grey (stone) or the ore colour (iron brown, coal black, lapis blue, copper orange, silver white, from content/items.json) and there is one white spark on the hit.
3. Same rhythm rule as the axe: one swing per item.

Hollowtide: 1H_Melee_Attack_Chop with a pick made in code in the right hand (a 0.5 m stick with a 0.3 m bent head), played at 1 cycle per second, chips in the item colour on HeroGathered.

### 4e. The other hero moments

- **Walking with a stack.** Running_A, with the stack sway that already exists. When the stack is more than half full switch to Walking_B (a heavier walk) so weight is visible.
- **Stack full.** Cheer for 0.8 s (arms up) plus the "full" sign over the head that DESIGN.md asks for. HeroStackFull is already an event.
- **Hit.** Hit_A, and the hit flash from section 3.
- **Death.** Death_A, then the body fades over 2 s, a grey wisp rises, and a respawn ring (the holy ring from 2e at 2 m) plays at the Hearthfire when HeroRespawned fires.
- **Pick up at the fire.** Interact when unloading onto the pile (HeroState Unloading), items fly from the back to the pile (HeroUnloaded is listened to).

## 5. Units and enemies (walk, attack, death)

All on the KayKit rig, baked to flipbooks by CrowdRenderer (8 frames per clip, one walk, one attack, one death per kind, see WorldGame.cs EnemyLook). The limit of 3 clips per kind stays; the brief picks the right 3 and adds the code effects around them. Owner: shift-feel.

### 5a. Units

- **Archer (Characters/RogueHooded).** Walk Running_A, attack 2H_Ranged_Shoot, death Death_A. Arrows as 2g. Reference: Archer in Warcraft 3 (4a). Reads because the hood makes a different head shape from the hero's bear hat, so the two are told apart from above.
- **Knight (Characters/Knight).** Walk Walking_A, attack 1H_Melee_Attack_Slice_Horizontal with the sword crescent from 4b at 1.5 m, death Death_B. Because knights block (units.json blocks true), when a knight is hit while facing the enemy play Block_Hit and a small white spark on the shield instead of the flinch. Reference: Footman in Warcraft 3, https://warcraft.wiki.gg/wiki/Footman_(Warcraft_III) (the shield goes up and the whole body leans into it).
- **Pyromancer (Characters/Mage, tinted orange).** Walk Walking_A, attack Spellcast_Shoot with the flame cone from 2b at 4 m, death Death_A. Reference: Blood Mage in Warcraft 3, https://warcraft.wiki.gg/wiki/Blood_Mage_(Warcraft_III) (hands forward, the fire starts at the hands).

### 5b. Enemies

Each enemy below keeps the body and clips it has today unless the line says otherwise. What changes is the effect around the clip.

- **Runner (Skeleton Minion, ring 0, fast, 30 hp).** Walk Running_C (keep), attack 1H_Melee_Attack_Chop (keep), death: switch to Death_C_Skeletons, the skeleton falls apart. Reference: Skeletal Minion, https://warcraft.wiki.gg/wiki/Skeletal_Minion and Ghoul for the hunched sprint, https://warcraft.wiki.gg/wiki/Ghoul_(Warcraft_III)
  Reads because: 1. the sprint leans forward so the running silhouette is a diagonal, 2. it attacks in a flurry (chop at 1 per second), 3. it dies in pieces: 4 bone quads scatter and fade over 1 s, which from above is the clearest death there is.
- **Bat (ring 1, flies, hunts extractors).** Today a shrunken Skeleton Rogue flying at 2.2 m. PICKS.md asks for a code bat (two flapping wing quads and a body). Reference: Batrider in Warcraft 3, https://warcraft.wiki.gg/wiki/Troll_Batrider_(Warcraft_III) and Cave Bat in Terraria for the flight path, https://terraria.wiki.gg/wiki/Cave_Bat
  Reads because: 1. the wings flap 4 times a second and the body bobs, nothing else in the game bobs, 2. it zigzags 0.3 m side to side as it flies, so it never moves in a straight line like a walker, 3. it has a shadow on the ground that the body floats over, which says "flying" from above. Death: drops straight down, wings fold, one puff.
- **Fire elemental (Skeleton Mage tinted orange, ring 1, sets buildings on fire).** Walk Walking_A, attack Spellcast_Shoot, death Death_A. Add: 2 flame quads from 2a on the body at all times plus a smoke puff per second, a 1 m warm glow quad under it on the ground, and on each attack a 2b cone of half size at the building. Reference: Lava Spawn, https://warcraft.wiki.gg/wiki/Lava_Spawn_(Warcraft_III) and Infernal for a thing that burns what it touches, https://warcraft.wiki.gg/wiki/Infernal_(Warcraft_III)
  Reads because: 1. it is the only enemy that glows, 2. the glow lights the ground under it so it is seen in the dark of the night, 3. it dies as a burst of 2a and leaves a scorch.
- **Ice elemental (Skeleton Mage tinted blue, ring 1, freezes towers).** Walk Walking_A, attack Spellcast_Shoot, death Death_A. Add: mist wisps rising from it at all times, a pale rime circle 1 m under it that follows it, and on TowerFrozen the tower gets the frozen look from section 3 at tower size (a 2 m ice block, a crystal on top). Reference: Water Elemental, https://warcraft.wiki.gg/wiki/Water_Elemental_(Warcraft_III) and Ice Revenant for the tint, https://warcraft.wiki.gg/wiki/Ice_Revenant
  Reads because: 1. the rime circle under it is the frost area idea again, so the player learns one picture for frost, 2. a frozen tower looks frozen, which is the whole threat, 3. it dies as a 2c burst with 4 crystals that fall.
- **Husk (Skeleton Warrior, ring 2, immune to plain arrows and fire).** Walk Walking_D_Skeletons, attack 1H_Melee_Attack_Chop, death Death_C_Skeletons. Add the block: on Bounced, play the Blocking pose for 2 frames (bake it as a fourth frame set, or tint white and lean back) and a white spark where the arrow hit, with the arrow bouncing off as in 2g. Reference: Skeleton Warrior, https://warcraft.wiki.gg/wiki/Skeleton_Warrior_(Warcraft_III) and Abomination for the slow heavy breaker walk, https://warcraft.wiki.gg/wiki/Abomination_(Warcraft_III)
  Reads because: 1. the shield is out in front at all times, so the player sees why plain arrows fail, 2. the tink spark plus bounce says "no damage" without a number, 3. it breaks walls with an overhead chop, and the wall shakes (BuildingDamaged and WallDestroyed exist).
- **Ghost (Skeleton Rogue at 30 percent opacity, ring 2, only holy and fire hurt it).** Walk Idle_B at the moment, which looks like it slides. Switch to Walking_A played at half speed with the body floating 0.3 m up and bobbing, feet hidden. Death Death_A then fade to nothing over 0.5 s. Add: a trail of 3 fading copies behind it. Reference: Banshee, https://warcraft.wiki.gg/wiki/Banshee_(Warcraft_III) and Shade, https://warcraft.wiki.gg/wiki/Shade_(Warcraft_III) and Wraith in Terraria for the trail, https://terraria.wiki.gg/wiki/Wraith
  Reads because: 1. the trail of copies is the ghost picture everyone knows, 2. it floats, so its shadow is small and separate, 3. arrows pass through it (Bounced: draw the arrow continuing past, no spark), which teaches the immunity.
- **Golem (ring 3, 600 hp, 2 m, slow).** Today a Skeleton Warrior scaled 1.8. DESIGN.md says three stacked rocks animated in code. Reference: Rock Golem, https://warcraft.wiki.gg/wiki/Rock_Golem and Granite Golem, https://warcraft.wiki.gg/wiki/Granite_Golem and War Stomp for the slam, https://warcraft.wiki.gg/wiki/War_Stomp
  Reads because: 1. it is twice the size of everything else and its walk is a slow rock from side to side with a thud and a 1 px shake every step, 2. its attack is a slam: the top rock rises and drops, a dust ring from 2f at the wall, 3. it dies by falling apart into the three rocks, which stay on the ground 3 s as rubble.
- **Rift mother (boss, ring 1, 3 m, spawns a runner every 8 s).** Today a Skeleton Warrior scaled 2.3 and tinted purple. Reference: Breeder in Kingdom Two Crowns, https://kingdomthegame.fandom.com/wiki/Breeder (a big slow thing that drops small ones that run ahead), Nerubian Queen, https://warcraft.wiki.gg/wiki/Nerubian_Queen and Raise Dead for the spawn effect, https://warcraft.wiki.gg/wiki/Raise_Dead
  Reads because: 1. the spawn is an event: a purple burst at her feet and the runner climbs out of a dark circle on the ground, 2. she has a purple glow quad under her and 2 wisps per second so she is never lost in a crowd, 3. she dies big: hit stop 150 ms, a purple burst 4 m, shake 4 px, and the rift behind her dims.
- **Rift warden (ring 2, 1500 hp, stands at the rift, hits units 4 m away every 20 s).** Needs a body: Knight scaled 2.0 tinted dark with Idle_Combat as its walk clip (it does not move), attack 2H_Melee_Attack_Spin (a full circle that explains the 4 m range), death Death_B. Reference: Doom Guard, https://warcraft.wiki.gg/wiki/Doom_Guard_(Warcraft_III)
  Reads because: 1. it stands still while everything else moves, which alone marks it, 2. the spin draws a 4 m crescent (4b at 4 m) so the player sees the reach before losing a unit, 3. a wind-up: 0.5 s of the weapon raised (2H_Melee_Idle frame) before the spin, so the player can pull units back.

## 6. The towers: firing motion

A tower that does not move when it shoots looks broken even when the shot is perfect. Each tower gets one moving part, done in code on the model, plus the glow on top that PICKS.md already asks for (the glow shows the current feed). FeelHooks.TowerFired gives the tower id and the projectile. Owner: shift-world.

- **Arrow tower (building_tower_base_blue, open top).** Reference: Archer Tower in Kingdom Rush, link in 2g. Motion: two tiny archer figures on top (two Skeleton Archer sized flipbook instances or two capsules with a bow quad) that turn to face the target, and the arrow leaves from them. Reads because the turning is seen from above even when the arrow is not.
- **Flame tower (building_tower_B_red).** Reference: Scorch in Mindustry, link in 2b. Motion: a nozzle (a short cylinder) on the roof that turns to the target, and the flame cone comes out of it; the roof glow pulses orange while firing, and smoke rises from the roof between shots. Reads because the cone and the nozzle point the same way.
- **Frost tower (building_tower_B_blue).** Reference: Mage Tower in Kingdom Rush, https://kingdomrushtd.fandom.com/wiki/Mage_Tower (the crystal on top charges bright, then the shot leaves and the crystal dims). Motion: a crystal quad on the roof that scales up and brightens over the 1 s before the shot (shotsPerSecond 1.0, or 2 s for frost crystal), snaps back on the shot, with mist leaking from the roof. Reads because charge then release is a rhythm the player can feel.
- **Lightning tower (building_tower_A_yellow with a copper coil, PICKS.md pick E2).** Reference: Tesla x104, link in 2d, and Lancer in Mindustry for the charge-up, https://mindustry.fandom.com/wiki/Lancer
  Motion: the ball on the coil grows and sparks climb the coil (3 short arcs from 2d, 0.3 m) during the second before the shot, then the arc fires from the ball and the ball goes dark for 0.2 s. Reads because the sparks say "about to fire" from across the map.
- **Light tower (building_tower_B_yellow).** Reference: Holy Order, link in 2e. Motion: a warm light at the top that breathes slowly at rest and flares to 3 times brightness on the pulse, the pulse ring starting at the tower base. A faint upward shaft 3 m tall at rest marks it at night. Reads because it is the only tower that is itself a light source.
- **Catapult (building_tower_catapult_blue).** Reference: Dwarven Bombard in Kingdom Rush for the recoil, https://kingdomrushtd.fandom.com/wiki/Dwarven_Bombard and Mangonel in 2f, and Tower Factory at 13:17. Motion: the arm (find the arm mesh in the model, or add a bar) rotates back 60 degrees over the 2 s reload and snaps forward in 0.1 s on the shot; the whole building dips 0.05 m on the snap. Reads because the snap is the start beat of the rock's three beats.

Common to all six: a 0.3 s white flash of the roof glow on TowerFired, the frozen look from section 3 on TowerFrozen, and on BuildingStallChanged with an empty hopper at night a small red lamp quad blinking above the roof (the content sound HopperEmptyAtNight plays with it).

## 7. Order of work, by what the player notices first

1. Landings at full size with ground marks that stay: scorch, frost circle, dust ring, holy ring (2a, 2c, 2f, 2e). The bursts exist at half size; this is the biggest visible step.
2. Frozen and stunned looks that stop the body, and hit stop (section 3). One afternoon, changes every fight.
3. The fireball picture and the flame cone (2a, 2b). Yassine's first sentence.
4. Lightning as a jagged chain with flashes (2d).
5. Tower motions (section 6), the catapult arm and the archers first.
6. Hero bow, sword, axe and pick (section 4).
7. Enemy deaths in pieces, the ghost trail, the bat (section 5).
8. The rift mother spawn and the warden wind-up (section 5).

## 8. How to check a result

Take a web screenshot at the default zoom (game/tools/web_shot.py) and a phone screenshot (game/tools/phone_shot.py) during a night with every tower firing. The test: a person who has not seen the game names each shot from the still ("that is fire, that is frost, that is lightning") and points at where each one landed. If a shot cannot be named from the still, it is too small or the wrong colour. If a landing cannot be pointed at, the ground mark is missing.
