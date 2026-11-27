#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// The hero's night (feed-the-towers-fight): his needs, the places he may stand, the arithmetic at each, his weapon. His day carrying is in
    /// PlanBot.Needs.Economy.cs.
    /// </summary>
    public sealed partial class PlanBot
    {
        /// <summary>
        /// plan.Hero "aside" (his "take the hero as an extra so the game really learns"): at night the hero stands where his bow (12 m, and
        /// 6 m to spare) reaches no road the monsters walk and 12 m or more from the fire they go for, the nearest such spot to the fire.
        /// </summary>
        Vec2 Aside()
        {
            var fire = St.Hearthfire.Pos;
            var road = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), Live);
            Vec2? best = null; float bd = float.MaxValue;
            for (int x = -40; x <= 40; x += 2)
                for (int y = -40; y <= 40; y += 2)
                {
                    var p = new Vec2((float)Math.Round(fire.x) + x, (float)Math.Round(fire.y) + y);
                    float d = Vec2.Dist(p, fire);
                    // 22 m from the fire: the runners crowd round it, and his bow reaches 12 m (concept learner, fault G: 9 and 21 kills aside)
                    if (d < 22 || d >= bd || road.Any(q => Vec2.DistSq(q, p) < 18 * 18) || !sim.Check(new HeroMove(p)).Ok) continue;
                    best = p; bd = d;
                }
            if (best is Vec2 b) Did("offroad", $"day {St.Clock.Day} the hero stands aside at ({b.x:0},{b.y:0}), out of the fight");
            return best ?? fire;
        }

        /// <summary>
        /// The hero's night stand (design, from the hero bench: parked by the fire the runners reach his 12 m bow only at the fire; behind the
        /// gate on the road 19 of 20 died): on the monsters' road, 5 m on the base side of the innermost wall across it, so the wall holds every
        /// group inside his reach and none slips past him; 8 m further back while his life is under 40 percent. No wall across the road: 10 m
        /// out from the fire on the road. Checked every second at night; he only walks when the spot changes by 2 m or more.
        /// </summary>
        void StackStand()
        {
            PickWeapon();
            var fire = St.Hearthfire.Pos; var h = St.Hero;
            var road = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), Live);
            if (road.Count == 0) return;
            var mids = SenseRules.WallsStanding(sim).Select(x => (x.Item1 + x.Item2) * 0.5f).ToList();
            var crossing = road.Where(q => mids.Any(m => Vec2.DistSq(m, q) < 2.25f)).OrderBy(q => Vec2.Dist(q, fire)).Select(q => (Vec2?)q).FirstOrDefault();
            float want = crossing is Vec2 c ? Vec2.Dist(c, fire) - 5 : 10;
            // hurt: back from 60 percent until 85 again (the hero bench: 40 runners drained his whole life with a 40 percent step back), to the
            // fire's far side from the road, out of the crowd's way
            if (h.MaxHp > 0) { if (h.Hp < 0.6f * h.MaxHp) heroBack = true; else if (h.Hp > 0.85f * h.MaxHp) heroBack = false; }
            Vec2 at;
            if (heroBack)
            {
                var from = road.OrderBy(q => Vec2.Dist(q, fire)).First();
                var away = fire - from; float len = Math.Max(0.1f, (float)Math.Sqrt(away.x * away.x + away.y * away.y));
                at = fire + away * (8f / len);
            }
            else
            {
                at = road.OrderBy(q => Math.Abs(Vec2.Dist(q, fire) - Math.Max(3, want))).First();
                // design for him: when monsters get past the wall, he moves onto their way between them and the fire (a player's own move;
                // the rules choose his target): the one past the wall nearest the fire, 3 m on its fire side
                if (crossing is Vec2 cr)
                {
                    var e = sim.World.Enemies; float wallD = Vec2.Dist(cr, fire) - 2; Vec2? past = null; float pd = float.MaxValue;
                    for (int s = 0; s < e.High; s++)
                    {
                        if (!e.IsAlive(s) || T.Enemies[e.kind[s]].Flies) continue;
                        var ep = new Vec2(e.x[s], e.y[s]); float d = Vec2.Dist(ep, fire);
                        if (d < wallD && d < pd) { pd = d; past = ep; }
                    }
                    if (past is Vec2 pp) { var to = fire - pp; float l = Math.Max(0.1f, (float)Math.Sqrt(to.x * to.x + to.y * to.y)); at = pp + to * (Math.Min(3, l) / l); }
                }
            }
            if (lastStand is Vec2 ls && Vec2.Dist(ls, at) < 2 && Vec2.Dist(h.Pos, at) < 3) return;
            if (sim.Apply(new HeroMove(at)).Ok) { lastStand = at; Did("offroad", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the hero stands at ({at.x:0},{at.y:0}) behind the wall"); }
        }
        Vec2? lastStand; bool heroBack;

        /// <summary>
        /// His "once he's at melee with any enemy, should switch weapon": the weapon that deals more to the monsters where they stand, from
        /// hero.json: the sword's damage a second on every monster in its reach (its arc takes the crowd, capped at what the arc covers of a
        /// ring round him), against the bow's on one monster in its reach. Pure, so a changed number moves the choice by itself.
        /// </summary>
        public static Weapon WeaponFor(HeroConfig h, int inSword, int inBow)
        {
            if (inSword == 0) return Weapon.Bow;
            float arcShare = Math.Clamp(h.SwordArcDegrees / 360f, 0.1f, 1f);
            float sword = h.SwordDamage * h.SwordHitsPerSecond * Math.Max(1, inSword * arcShare * 2);   // monsters crowd his front: twice the arc's share of the ring
            float bow = inBow > 0 ? h.BowDamage * h.BowShotsPerSecond : 0;
            return sword >= bow ? Weapon.Sword : Weapon.Bow;
        }

        /// <summary>Each second at night for a hero who fights: the weapon WeaponFor gives, toggled when he holds the other.</summary>
        void PickWeapon()
        {
            var h = sim.Content.Hero; var pos = St.Hero.Pos; var e = sim.World.Enemies;
            int sword = 0, bow = 0;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s)) continue;
                float d = Vec2.Dist(new Vec2(e.x[s], e.y[s]), pos);
                if (d <= h.SwordRange + 0.5f) sword++;
                if (d <= h.BowRange) bow++;
            }
            heroInSword = sword; heroInBow = bow;
            var want = WeaponFor(h, sword, bow);
            if (St.Hero.Weapon != want && sim.Apply(new HeroToggleWeapon()).Ok) Did("offroad", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the hero takes the {(want == Weapon.Sword ? "sword" : "bow")} ({sword} in its reach, {bow} in the bow's)");
        }
        int heroInSword, heroInBow;

        /// <summary>
        /// His "no hero behaviour is automatic": the hero's night moves are needs the brain ranks each second; the scripts only carry them out.
        /// Masked when they cannot act: guard with nothing past the walls, carry with nothing carried.
        /// </summary>
        public static readonly (string Name, string What)[] HeroNeedList =
        {
            ("hero:stand", "stand and shoot at the stack point: on the road 5 m inside the innermost wall"),
            ("hero:guard", "guard the fire: 3 m on the fire's side of the monster nearest it, once one is past the walls"),
            ("hero:back", "step back: the fire's far side from the road, out of the crowd's way"),
            ("hero:forward", "toward the rift: on the monsters' road just past the outermost tower's reach, to shoot them before the towers do (no wall protects him there)"),
            ("hero:wall", "the inside of the wall piece where the most monsters are piled, within his sword's reach"),
            ("hero:carry", "carry what he holds to the emptiest tower in reach"),
            ("hero:gather", "by day: gather wood by hand into the pile (unloading at the fire when his hands are full)"),
            ("hero:fish", "by day: fish by hand from a pond and bring it to the barracks fish feeds (FTT-340)"),
            ("hero:sword", "take the sword"),
            ("hero:bow", "take the bow"),
            ("hero:heal", "to the fire's warmth, by the way out of monsters' reach, until he is whole (by day too)"),
            ("hero:behind", "behind the biggest monster whose back is weaker than its front, out of every blow, with the bow"),
            ("hero:strike", "with the sword on the nearest monster on foot: in when the blade is ready, out before its blow lands"),
        };

        void HeroNeeds()
        {
            PickWeaponFacts();
            var fire = St.Hearthfire.Pos; var h = St.Hero;
            bool past = PastTheWall() != null;
            bool Available(string n) => Acts(n) && (!WalkPlaces.Contains(n.Substring(5)) || CanWalkTo(PlaceOf(n.Substring(5))));
            bool Acts(string n) => n switch
            {
                "hero:guard" => past,
                "hero:wall" => WallSpot() != null,
                "hero:forward" => ForwardSpot() is Vec2 fp && MonstersNear(fp, sim.Content.Hero.BowRange + 6) > 0,
                "hero:sword" or "hero:bow" => true,   // both are scored, the one in hand too, or the other would be taken each second
                "hero:carry" => h.StackCount > 0,
                "hero:heal" => CanHeal(),
                "hero:behind" => BehindSpot() != null,
                "hero:strike" => StrikeTarget() >= 0,
                _ => SenseRules.RoadsKnown(sim),
            };
            // the weapon is its own choice beside the move
            var wpn = new[] { "hero:sword", "hero:bow" }.Where(Available).Select(n => (n, sc: plan.Scorer!(this, n))).Where(x => x.sc > 0).OrderByDescending(x => x.sc).FirstOrDefault();
            var move = new[] { "hero:stand", "hero:guard", "hero:back", "hero:carry", "hero:wall", "hero:forward", "hero:heal", "hero:behind", "hero:strike" }.Where(Available).Select(n => (n, sc: plan.Scorer!(this, n))).Where(x => x.sc > 0).OrderByDescending(x => x.sc).FirstOrDefault();
            // behind is the bow's: a blade there draws the blow and turns it
            if (move.n == "hero:strike") wpn = ("hero:sword", 1);
            if (move.n == "hero:behind") wpn = h.Weapon == Weapon.Bow ? default : ("hero:bow", 1);
            if (wpn.n != null && (wpn.n == "hero:sword") != (h.Weapon == Weapon.Sword) && sim.Apply(new HeroToggleWeapon()).Ok) Did(wpn.n, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the hero takes the {(wpn.n == "hero:sword" ? "sword" : "bow")}");
            if (move.n == null) { strikeOn = false; return; }
            if (move.n == "hero:heal") { strikeOn = false; HealMove(); return; }
            if (move.n == "hero:behind") { strikeOn = false; BehindMove(); return; }
            if (move.n == "hero:strike") { if (!strikeOn) Did("hero:strike", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the hero strikes with the sword"); strikeOn = true; lastStand = null; return; }
            strikeOn = false;
            Vec2? at = move.n switch
            {
                "hero:stand" => StackSpot(),
                "hero:guard" => GuardSpot(),
                "hero:back" => BackSpot(),
                "hero:wall" => WallSpot(),
                "hero:forward" => ForwardSpot(),
                _ => null,
            };
            if (move.n == "hero:carry")
            {
                int best = 0; int least = int.MaxValue;
                for (int s = 0; s < St.Buildings.High; s++)
                {
                    if (!St.Buildings.IsAlive(s) || !St.IsTower(St.Buildings.Items[s])) continue;
                    var b = St.Buildings.Items[s]; int shots = b.Shots?.Sum() ?? 0;
                    if (shots < least) { least = shots; best = b.Id; }
                }
                if (best != 0 && sim.Apply(new HeroUnload(best)).Ok) Did("hero:carry", $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the hero carries to the emptiest tower");
                return;
            }
            if (at is Vec2 p && !(lastStand is Vec2 ls && Vec2.Dist(ls, p) < 2 && Vec2.Dist(h.Pos, p) < 3) && sim.Apply(new HeroMove(p)).Ok) { lastStand = p; Did(move.n, $"day {St.Clock.Day} t={St.Clock.Tick / 20}s the hero goes to ({p.x:0},{p.y:0})"); }
        }

        /// <summary>The monster on foot past the innermost wall nearest the fire, or null.</summary>
        Vec2? PastTheWall()
        {
            var fire = St.Hearthfire.Pos;
            var road = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), Live);
            if (road.Count == 0) return null;
            var mids = SenseRules.WallsStanding(sim).Select(x => (x.Item1 + x.Item2) * 0.5f).ToList();
            var crossing = road.Where(q => mids.Any(m => Vec2.DistSq(m, q) < 2.25f)).OrderBy(q => Vec2.Dist(q, fire)).Select(q => (Vec2?)q).FirstOrDefault();
            if (crossing is not Vec2 cr) return null;
            var e = sim.World.Enemies; float wallD = Vec2.Dist(cr, fire) - 2; Vec2? past = null; float pd = float.MaxValue;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s) || T.Enemies[e.kind[s]].Flies) continue;
                var ep = new Vec2(e.x[s], e.y[s]); float d = Vec2.Dist(ep, fire);
                if (d < wallD && d < pd) { pd = d; past = ep; }
            }
            return past;
        }
        Vec2? StackSpot()
        {
            var fire = St.Hearthfire.Pos;
            var road = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), Live);
            if (road.Count == 0) return null;
            var mids = SenseRules.WallsStanding(sim).Select(x => (x.Item1 + x.Item2) * 0.5f).ToList();
            var crossing = road.Where(q => mids.Any(m => Vec2.DistSq(m, q) < 2.25f)).OrderBy(q => Vec2.Dist(q, fire)).Select(q => (Vec2?)q).FirstOrDefault();
            float want = Math.Max(3, crossing is Vec2 c ? Vec2.Dist(c, fire) - 5 : 10);
            return road.OrderBy(q => Math.Abs(Vec2.Dist(q, fire) - want)).First();
        }
        Vec2? GuardSpot()
        {
            if (PastTheWall() is not Vec2 pp) return null;
            var to = St.Hearthfire.Pos - pp; float l = Math.Max(0.1f, (float)Math.Sqrt(to.x * to.x + to.y * to.y));
            return pp + to * (Math.Min(3, l) / l);
        }
        Vec2? BackSpot()
        {
            var fire = St.Hearthfire.Pos;
            var road = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), Live);
            if (road.Count == 0) return null;
            var from = road.OrderBy(q => Vec2.Dist(q, fire)).First();
            var away = fire - from; float len = Math.Max(0.1f, (float)Math.Sqrt(away.x * away.x + away.y * away.y));
            return fire + away * (8f / len);
        }

        /// <summary>His "the hero could go towards the rift and already shoot down the enemy": the first point of the monsters' road, going out
        /// from the fire, that no tower reaches; with no tower, 20 m out on the road.</summary>
        Vec2? ForwardSpot()
        {
            var fire = St.Hearthfire.Pos;
            var road = SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), Live).OrderBy(q => Vec2.Dist(q, fire)).ToList();
            if (road.Count == 0) return null;
            var towers = new List<(Vec2 at, float r)>();
            for (int s = 0; s < St.Buildings.High; s++) if (St.Buildings.IsAlive(s) && !St.Buildings.Items[s].Wrecked && St.IsTower(St.Buildings.Items[s])) towers.Add((St.Buildings.Items[s].Pos, sim.World.TowerReach(St.Buildings.Items[s])));
            if (towers.Count == 0) return road.OrderBy(q => Math.Abs(Vec2.Dist(q, fire) - 20)).First();
            bool reached = false;
            foreach (var q in road)
            {
                bool inReach = towers.Any(t => Vec2.Dist(t.at, q) <= t.r);
                if (inReach) reached = true;
                else if (reached) return q;
            }
            return null;
        }
        int MonstersNear(Vec2 p, float r)
        {
            var e = sim.World.Enemies; int n = 0;
            for (int s = 0; s < e.High; s++) if (e.IsAlive(s) && Vec2.Dist(new Vec2(e.x[s], e.y[s]), p) <= r) n++;
            return n;
        }

        /// <summary>The inside of the standing wall piece with the most monsters within sword's reach of its outside, 1.2 m on the fire's side.</summary>
        Vec2? WallSpot()
        {
            var h = sim.Content.Hero; var fire = St.Hearthfire.Pos; var e = sim.World.Enemies;
            Vec2? best = null; int most = 0;
            foreach (var (a, b) in SenseRules.WallsStanding(sim))
            {
                var mid = (a + b) * 0.5f; int n = 0;
                for (int s = 0; s < e.High; s++) if (e.IsAlive(s) && !T.Enemies[e.kind[s]].Flies && Vec2.Dist(new Vec2(e.x[s], e.y[s]), mid) <= h.SwordRange + 1.2f) n++;
                if (n <= most) continue;
                var to = fire - mid; float l = Math.Max(0.1f, (float)Math.Sqrt(to.x * to.x + to.y * to.y));
                most = n; best = mid + to * (1.2f / l);
            }
            return best;
        }

        /// <summary>
        /// His arithmetic for the hero, per place (stand, wall, guard, back): the monsters he would have within the sword's and the bow's reach
        /// there, what each weapon would deal a second there, and what he would take a second there (a monster that strikes in melee counts
        /// only when no standing wall piece is between them; one that shoots from afar always counts). Facts, not the decision.
        /// </summary>
        (int sword, int bow, float dpsSword, float dpsBow, float taken) AtPlace(Vec2? place)
        {
            if (place is not Vec2 p) return (0, 0, 0, 0, 0);
            var h = sim.Content.Hero; var e = sim.World.Enemies; var walls = SenseRules.WallsStanding(sim);
            int sword = 0, bow = 0; float taken = 0;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s)) continue;
                var k = T.Enemies[e.kind[s]]; var ep = new Vec2(e.x[s], e.y[s]); float d = Vec2.Dist(ep, p);
                if (d <= h.SwordRange + 0.5f) sword++;
                if (d <= h.BowRange) bow++;
                bool ranged = k.AttackRange > 3;
                if (d > k.AttackRange + k.Radius + 0.5f) continue;
                if (!ranged && walls.Any(w => Crosses(ep, p, w.Item1, w.Item2))) continue;
                taken += k.Damage * k.AttacksPerSecond;
            }
            float arcShare = Math.Clamp(h.SwordArcDegrees / 360f, 0.1f, 1f);
            return (sword, bow, sword == 0 ? 0 : h.SwordDamage * h.SwordHitsPerSecond * Math.Max(1, sword * arcShare * 2), bow == 0 ? 0 : h.BowDamage * h.BowShotsPerSecond, taken);
        }
        static bool Crosses(Vec2 a, Vec2 b, Vec2 c, Vec2 d)
        {
            float Cross(Vec2 o, Vec2 p, Vec2 q) => (p.x - o.x) * (q.y - o.y) - (p.y - o.y) * (q.x - o.x);
            float d1 = Cross(c, d, a), d2 = Cross(c, d, b), d3 = Cross(a, b, c), d4 = Cross(a, b, d);
            return ((d1 > 0) != (d2 > 0)) && ((d3 > 0) != (d4 > 0));
        }
        public (int sword, int bow, float dpsSword, float dpsBow, float taken) HeroAt(string place) => AtPlace(measured[place] = PlaceOf(place));
        /// <summary>The places as last worked out for the facts (MeasurePlaces), read by the reach facts right after it.</summary>
        readonly Dictionary<string, Vec2?> measured = new Dictionary<string, Vec2?>();
        /// <summary>Where one of his places is now, or null.</summary>
        Vec2? PlaceOf(string place) => place switch { "stand" => StackSpot(), "wall" => WallSpot(), "forward" => ForwardSpot(), "guard" => GuardSpot(), "back" => BackSpot(), _ => null };

        /// <summary>The weapon facts (no decision): monsters in each reach and the damage a second each weapon would deal where they stand.</summary>
        void PickWeaponFacts()
        {
            var h = sim.Content.Hero; var pos = St.Hero.Pos; var e = sim.World.Enemies;
            int sword = 0, bow = 0;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s)) continue;
                float d = Vec2.Dist(new Vec2(e.x[s], e.y[s]), pos);
                if (d <= h.SwordRange + 0.5f) sword++;
                if (d <= h.BowRange) bow++;
            }
            heroInSword = sword; heroInBow = bow;
            float arcShare = Math.Clamp(h.SwordArcDegrees / 360f, 0.1f, 1f);
            heroDpsSword = sword == 0 ? 0 : h.SwordDamage * h.SwordHitsPerSecond * Math.Max(1, sword * arcShare * 2);
            heroDpsBow = bow == 0 ? 0 : h.BowDamage * h.BowShotsPerSecond;
        }
        float heroDpsSword, heroDpsBow;
    }
}
