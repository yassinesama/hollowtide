No files changed. I use “axe” below, although its current numbers are named `sword...` in `hero.json`.

## 1. Tree drawings

Normal nodes cost 1 ember. Ultimates cost 2. At each fork, choosing one side locks the other side for that run.

Hero, green:

```text
Quick Boots
     |
Night Builder
    / \
   Bow  Axe
   |     |
Longbow Long Axe
   |     |
Twin Shot Roundhouse
   |     |
Triple Shot Heavy Swing
    \   /
 Mark and Cleave
```

Towers, blue:

```text
Long Sight
    / \
   Aim  Storm
   |      |
Sharp Arrows Fast Cranks
   |      |
Lead Shot Wide Volley
   |      |
Twin Bolts Long Chain
    \    /
 Combined Arms
```

Economy, yellow:

```text
Green Shoots
     / \
Materials Factory
   |       |
Deep Picks Sharp Saws
   |       |
Thrifty Plans Quick Belts
      \   /
 Sun Shift OR Moon Shift
          |
       Boneworks
```

Fortress, red:

```text
Field Repairs
     / \
  Walls  Traps
   |       |
Thick Walls Deep Stakes
   |       |
Narrow Front Hooked Stakes
   |       |
Hard Gates Ox Catchers
     \   /
 Blueprint Dawn
```

## 2. Every node

Hero:

- Quick Boots: Move 25% faster. Running between rifts, factories, and broken walls feels much better. SIMPLE, existing `heroSpeedPct: 25`.
- Night Builder: Night build radius rises from 9 to 18 metres. You can repair and expand while fighting. SIMPLE, `nightBuildRadius: 9`.
- Longbow: Bow range rises from 9 to 12 metres. You can safely pick bone archers out of a wave. SIMPLE, `bowRange: 9`.
- Twin Shot: Each bow attack fires 2 arrows in a small spread but spends only 1 attack. It rewards lining enemies up. NEW, needs several hero projectiles.
- Triple Shot: Twin Shot becomes 3 arrows, with the middle arrow flying straight. It turns good positioning into a crowd weapon. NEW.
- Long Axe: Axe reach rises from 2.5 to 3.25 metres. You can catch runners before they surround you. SIMPLE, `swordRange: 2.5`.
- Roundhouse: Axe arc rises from 120 to 360 degrees. Diving into a packed wave becomes useful instead of foolish. SIMPLE, `swordArcDegrees: 120`.
- Heavy Swing: Axe stagger rises from 0.5 to 1 second. You can interrupt a dangerous group and escape. SIMPLE, `swordStaggerSeconds: 0.5`.
- Mark and Cleave: Bow marks last 4 seconds; an axe hit within 3 metres bursts every mark. It makes you switch weapons constantly. NEW, ULTIMATE.

Towers:

- Long Sight: Every tower gains 2 metres of range. More tower layouts become possible. SIMPLE, existing `towerRangeAdd: 2`.
- Sharp Arrows: Arrows and bolts deal 25% more damage. Basic towers remain useful late. SIMPLE, existing `arrowDamagePct: 25`.
- Lead Shot: Prediction is used for 100% of catapult shots. Fast runners stop wasting rocks. SIMPLE, existing `catapultLeadShot: 1`.
- Twin Bolts: Ballistas fire 2 bolts per shot. A good line through bats becomes spectacular. SIMPLE, existing `ballistaBoltsPerShot: 2`.
- Fast Cranks: Every tower reloads 20% faster. Ammo belts suddenly need to keep up. SIMPLE, existing `towerReloadPct: 20`.
- Wide Volley: Volley splash radius rises from 2.5 to 3.5 metres. Dense waves become the best target. SIMPLE, `volley_tower.splashRadius: 2.5`.
- Long Chain: Copper lightning jumps to 4 enemies instead of 3; silver jumps to 8 instead of 6. One tower can unravel a swarm. SIMPLE, existing feed `chain` numbers.
- Combined Arms: 3 different tower types hitting one enemy within 5 seconds make every valid tower focus it. Mixed kill zones beat rows of one tower. NEW, ULTIMATE.

Economy:

- Green Shoots: Trees grow back 2 times as fast. A lumber camp can survive winter near home. SIMPLE, existing `treeRegrowMul: 2`.
- Deep Picks: Mines work 25% faster. Heavy stone and iron plans become realistic. SIMPLE, existing `mineSpeedPct: 25`.
- Thrifty Plans: All buildings and belt tiles cost 20% fewer materials, rounded up. Large factories invite experimentation. NEW, needs cost scaling.
- Sharp Saws: Every refiner works 20% faster. Sawmills, makers, forges, and combiners all benefit. SIMPLE, existing `refinerSpeedPct: 20`.
- Quick Belts: Belts move 25% faster, from 2.5 to 3.125. Compact factories can feed hungry towers. SIMPLE, existing `beltSpeedPct: 25`.
- Sun Shift: Ammo buildings work 50% faster during the day. Daylight becomes a production race. NEW, needs time-based machine speed.
- Moon Shift: Ammo buildings work 100% faster at night. Fighting beside a roaring factory becomes worth the danger. NEW, needs time-based machine speed.
- Boneworks: Every monster drops at least 1 bone, and a new Bone Mill makes 3 powerful products. Waves become a resource. NEW, ULTIMATE.

Fortress:

- Field Repairs: One repair item restores 25% more health, such as wood repairing 375 instead of 300. Emergency repairs go further. SIMPLE, existing `repairPerItem`.
- Thick Walls: Wooden wall health rises from 600 to 750; stone rises from 1200 to 1500. A planned maze lasts longer. SIMPLE, existing wall `hp`.
- Narrow Front: Only 3 monsters can attack each wall edge instead of 4. Wall shapes matter more. SIMPLE, `maxAttackersPerEdge: 4`.
- Hard Gates: Wooden gates rise from 600 to 900 health; stone gates from 1200 to 1800. Gates become real choke points. SIMPLE, existing gate `hp`.
- Deep Stakes: Stake traps hold 12 charges instead of 8. Long lanes can survive a whole wave. SIMPLE, `stake_trap.charges: 8`.
- Hooked Stakes: Stakes stop enemies for 1 second instead of 0.6. Towers gain time to finish trapped targets. SIMPLE, `stopSeconds: 0.6`.
- Ox Catchers: Large enemies spend 2 charges instead of emptying the trap immediately, and push damage rises from 30 to 60. Boss lanes become buildable. SIMPLE, existing `bigCharges` and `pushDamage`.
- Blueprint Dawn: Destroyed walls and traps leave plans for 1 night; sunrise rebuilds them from stores for 50% of their original cost. Sacrificial mazes become a strategy. NEW, ULTIMATE.

## 3. Ultimates and Boneworks

- Hero, Mark and Cleave: Shoot marks into a crowd, run inside, then burst the marks with the axe. It creates a bow-to-axe combat rhythm.
- Towers, Combined Arms: Arrow, volley, catapult, lightning, and ballista towers gain value from working together. The best layout is a mixed kill box.
- Fortress, Blueprint Dawn: You can deliberately let an outer maze fall, knowing its shape can return at sunrise.
- Economy, Boneworks: Small enemies drop 1 bone, husks and elementals drop 2, and bosses drop 10.
- Bone Mill recipe 1: 2 bones plus 1 stick make a bone bundle with 20 shots dealing 20 pierce damage.
- Bone Mill recipe 2: 5 bones make a bone stake pack that gives a trap 8 charges dealing 40 damage each.
- Bone Mill recipe 3: 8 bones plus 1 coal make a skull bomb for catapults, dealing 120 splash damage and firing 6 bone shards.
- Boneworks changes the goal of a night. A good monster lane becomes both defence and tomorrow’s ammunition factory.

## 4. Five crazy ideas outside the list

1. Monster belts: Enemies standing on belts are slowly pushed with them, letting players build monster sorters and loop lanes.
2. Conductor moats: Lightning follows water and copper belts, so a factory network can also be a giant electric trap.
3. Catapult delivery: Load a stake pack into a catapult and it builds a temporary trap where it lands.
4. Rift taps: Surround a rift with 4 outposts to harvest rare material, but that rift sends 50% more monsters.
5. Factory alarms: A Watcher detecting an empty belt can open a gate, release stored ammunition, or wake a sleeping tower group.

## 5. Ember pace for about 10 nights

- Keep 1 ember for first reaching base levels 2, 3, 4, and 5. That gives 4 embers.
- Give 2 embers at dawn after every survived night. Ten nights give 20 embers.
- Give 1 ember for the first boss killed in the run.
- Total by night 10: 25 embers.
- A complete chosen route costs 7 Hero, 6 Towers, 6 Economy, and 6 Fortress embers, also 25 total.
- This fills every selected path by roughly night 10, while locked fork choices keep each run different.