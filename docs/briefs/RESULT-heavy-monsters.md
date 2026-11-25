# Heavier monsters for after night 9: what is cheap (feed-the-towers-art, 25 Nov 2026, reading only)

His words: the last entry of docs/DESIGN.md (25 Nov, "runners with armor ... so that then they would carry armor. And so really the woods only would kind of become not useful, or way less"). Nothing built, nothing imported into the game. The copies were tried on a throwaway copy of the data in a temp folder (pack.py's own export, import and check, run for every non boss monster as heavy_<id>).

## Pick (short)

- Make heavy monsters as their own rows, one per kind, starting with heavy_runner: a copy, other numbers, no code. Cheaper and cleaner than an "armoured form".
- Look for the first one: a "like runner" row with a steel tint and a slightly bigger body (size on its rules row). No code, no new art. A real shield on the body is a small code job plus a model that already sits unused in the project.
- Armour today has no floor: a hit can fall to 0 and then the game shows the "shrugged" word. So armour 3 leaves a wood arrow 1, armour 4 leaves it 0.

## 1. Which monsters copy into a heavy version with no code

The copy carries its rules row, its look (as one line "like <parent>"), its icon, and its model and pose table when it has them. After the copy, the checklist (make thing ID=heavy_<id>) asked for the same two things for every one, plus one for the posed kinds:

- runner (crowd body): copies fine. Still asks: cast row (run content/cast.py), a map that sends it. First candidate.
- runner_baby: same as runner. Same two asks.
- husk (crowd body, already called "Armoured husk"): same two asks. A heavier husk would be "more armoured armoured husk", not a new idea to the player.
- exploder (crowd body): same two asks. BUT a crowd look with a "prop" is how the drawing finds THE exploder (WorldGame.Exploder.cs:17 takes the last kind whose look row has "prop"), so two exploder kinds would break the TNT drawing of one of them. Not a copy job today.
- bone_archer, bone_archer_blue (creature bodies): same two asks.
- golem, carrion_kite, mire_eel, drowned (creature bodies): same two asks.
- bat, bone_drakeling, shield_husk, ram_carrier, bone_clogger, skeleton_catapult (posed: their own model and pose table): the two asks plus "model: no model called heavy_<id> in the art table, a build refills it". So a posed copy also needs a Unity build to show up.

What the checklist does NOT catch, to do by hand on every copy:
- Its words: "what", "special", "counter", "beats" are copied from the parent. Write the heavy ones ("arrows of wood bounce off").
- Its icon is the parent's own picture, so on the card it looks the same. A new icon is a Unity run (make icons, through shift-audit). Whether the icon maker draws a "like" row with its own tint: not checked.
- Its class: copied ("swarm" for the runner). Towers multiply by class before armour, so the class choice matters: kept "swarm", volley and tesla keep their bonus on it; set to "armoured", the catapult hits it twice as hard and tesla half (buildings.json "vs"). A design choice, not decided.
- Its advice line and counters row: the counters row is copied; the "first seen" advice passed the check, but read it once in the game.

## 2. The look, cheapest first

What the look table (World/Resources/World/Looks.json, read by LookTable.cs) already does with no code:
- "like": copies the parent's whole look; the body is drawn bigger or smaller by the ratio of the two "size" numbers on the rules rows (runner 0.8; heavy at 1.0 reads a quarter bigger). Used today by runner_baby and bone_archer_blue.
- "tint": a colour multiplied over a crowd body (the exploder is tinted purple today). A cold grey or iron blue reads "metal". No code.
- "model": swap to another body. Skeleton_Warrior (the husk's armoured body) would look the most armoured, but then it looks like a husk. Skeleton_Minion with a tint keeps it a runner.
- "glow": a coloured glow on the body. Possible, but glow already means fire or magic elsewhere.
- "repaint" (creature bodies only): turns one colour band of the picture into another, as the blue archer.

Cost of each "it wears armour at a glance":
- Tint plus bigger body: no code, no new art. Small. Reads as "different runner", not clearly as "armour".
- A shield in its hand: small code, no new art. The KayKit shield model is already in the project and unused: unity/Assets/Hollowtide/Resources/Props/Skeleton_Shield_Large_A.fbx. A crowd body gets held things through one list in code, BakedProps in WorldGame.Looks.cs:371, today only "crossbow". One more entry "shield" (into the left hand slot, like BakeCrossbow) and the look row names it. Must not use the top level "prop" word (that is the exploder's TNT, see above). World's job, one Unity build to see it.
- A helmet or chest plate: medium. No such model in the project; a new small model (Blender) plus the same kind of code entry, and fitting it on the skeleton.
- A new icon: small, a Unity run of the icon maker after the look row.
- A sound when armour cuts a hit: already there. A cut hit plays the "resisted" sound (SoundPlayer.cs:174) and a hit cut to 0 shows the shrugged word (WorldGame.cs:355). So armour already "sounds like armour" with no work.

## 3. A stronger version with no new monster: forms, nightlyStrength, enemyHpScale

What exists:
- Forms (content/limits.json "enemyForms"): day, night, full moon, blood moon. Each has speed, damage, hp, size. They apply to EVERY monster at once, by time and moon (Tables.FormValue). There is no armour in a form, and a form cannot pick one kind.
- nightlyStrength (each map's "waves"; abbey 1.0): hp and damage of every monster times this, once per night (Sim.cs:372). No armour.
- enemyHpScale, enemyDamageScale, enemyCountScale (limits.json): tuning knobs for every monster at once. No armour.

Could "armoured" be a form any monster takes on a night? Not today. It needs rules code (core): an armour number in each form, or a new word on a wave row ("armour": 3 on that row's monsters). The form way also armours bats, archers and bosses on that night, which is not what he described. The wave row way works, but the player then meets a runner that looks like a runner and does not die to arrows, with no name, card or icon to explain it, unless the drawing also learns to show "this one is armoured" (more code).

Pick: one row per heavy kind (heavy_runner first). It is no code, the player sees a new name, card, icon and look, and it fits the house rule "a thing has one home". If later there are many heavy kinds and it feels like copying, that is the moment to add a wave row word, not now.

## 4. After the abbey's last listed night (12 rows, noWin)

- The game goes on: the abbey has "noWin": true, so there is no win, the score is the nights survived (Sim.cs:623 and 918).
- The numbers are NOT typed in code any more: they are the abbey's "afterLastNight" block in content/maps/abbey.json, read by Content.cs:929. countGrowth 1.2, strengthGrowth 1.1, bossEveryNights 2, bossHpGrowth 1.25, boss pool rift ox, skull colossus, bone dragon. The brief's "typed in code" is out of date.
- What repeats: every night after 12 sends night 12's rows again (Sim.cs:711), each count times 1.2 per night past 12. Example: night 12's first group of 125 runners is 150 on night 13, 180 on night 14, 259 on night 16.
- What grows: hp and damage of every monster times 1.1 per night past 12 (Sim.cs:375): 1.1 on night 13, 1.21 on night 14, 1.61 on night 17.
- Bosses: night 12's own four bosses do not come back. Every second night a boss from the pool, in turn (Sim.cs:576): night 14 rift ox at 2.5 times its life (its last hand row, 2.0, times 1.25), night 16 skull colossus at 1.0, night 18 bone dragon at 1.25, night 20 rift ox again at 3.1.
- Day waves: night 12's day rows grow the same way (Sim.NightTrials.cs:93).
- So no new kind ever appears after night 12. Heavy runners for "after night 9" go into the rows of nights 10 to 12 (map's job, content/hand_maps.py), and from there they grow with the rest.

## The armour rule, as the code does it

- One place: DamageEnemy, sim/Core/World.Towers.cs:596 and 597. First the tower's class multiplier, then armour is taken off: amount = max(0, amount minus armour). No minimum of 1: a hit can do 0, then it counts as "bounced" (the shrugged word, a tink).
- Only "physical" hits lose armour, and only when the shot has no "pierce" effect. Measured on the rows:
  - wood arrow 4: armour 3 leaves 1, armour 4 leaves 0.
  - stone arrow 12: armour 3 leaves 9, armour 10 leaves 2.
  - wood volley 5 (splash): armour 3 leaves 2. Stone volley 15 leaves 12.
  - iron arrow 24: "pierce" kind, armour ignored. Iron volley the same.
  - ballista: every ammo has the "pierce" effect, armour ignored.
  - catapult (rock), tesla (lightning), fire: not physical, armour ignored.
  - hero sword 38, physical: armour 3 leaves 35. Hero bow 20: pierce, ignored.
- Armour is 0 on every monster in content/enemies.json today; his 25 Nov "start at 3 on armoured rows" has not landed in the working tree yet.
