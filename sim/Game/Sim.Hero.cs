#nullable enable
using System;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // The hero: a special Core unit (so he walks, shoots and can be hit like any unit) plus this game's extras:
    // a stack of items on his back, hand gathering, loading from a storehouse, unloading into a building,
    // a bow and a sword, an aura that speeds nearby towers, fog reveal, ruins, and respawn at the Hearthfire.
    public sealed partial class Sim
    {
        enum HeroTask : byte { None, Move, Gather, Load, Unload }

        /// <summary>A reward above the core's level comes as the highest raw item open now (stone at level 1 comes as wood).</summary>
        int OpenInstead(int item)
        {
            if (World.ItemOpen(item)) return item;
            var t = Content.Tables;
            int best = -1;
            for (int i = 0; i < t.ItemRaw.Length; i++)
                if (t.ItemRaw[i] && World.ItemOpen(i) && (best < 0 || t.ItemLevel[i] > t.ItemLevel[best])) best = i;
            return best < 0 ? item : best;
        }

        internal int heroUnitId;
        /// <summary>Two columns on his back, each one kind of item, up to stackMax each.</summary>
        internal readonly int[] slotItem = { -1, -1 };
        internal readonly int[] slotCount = new int[2];

        /// <summary>The slot already holding this item, else an empty slot, else -1.</summary>
        int SlotFor(int item)
        {
            for (int i = 0; i < 2; i++) if (slotCount[i] > 0 && slotItem[i] == item) return i;
            for (int i = 0; i < 2; i++) if (slotCount[i] == 0) return i;
            return -1;
        }

        /// <summary>The slot holding this item, or -1.</summary>
        int SlotHolding(int item)
        {
            for (int i = 0; i < 2; i++) if (slotCount[i] > 0 && slotItem[i] == item) return i;
            return -1;
        }

        int Carried => slotCount[0] + slotCount[1];

        /// <summary>
        /// 15 Nov, rules level 14 (one wood): the world turns its planks into wood (World.ToOneWood), and the hero's do too, one for one; two stacks
        /// of wood become one up to what a stack holds, the rest going to the pile.
        /// </summary>
        void ToOneWood()
        {
            World.ToOneWood();
            int plank = Content.Tables.RetiredItem, wood = Content.Wood;
            if (plank < 0 || wood < 0) return;
            for (int i = 0; i < 2; i++) if (slotCount[i] > 0 && slotItem[i] == plank) slotItem[i] = wood;
            if (slotCount[0] > 0 && slotCount[1] > 0 && slotItem[0] == wood && slotItem[1] == wood)
            {
                int room = Math.Max(0, HeroStackMax - slotCount[0]), moved = Math.Min(room, slotCount[1]);
                slotCount[0] += moved; slotCount[1] -= moved;
                if (slotCount[1] > 0) World.AddToPile(wood, slotCount[1]);
                slotCount[1] = 0; slotItem[1] = -1;
            }
            if (taskItem == plank) taskItem = wood;
        }

        void AddToSlot(int slot, int item) { slotItem[slot] = item; slotCount[slot]++; }

        void TakeFromSlot(int slot) { slotCount[slot]--; if (slotCount[slot] == 0) slotItem[slot] = -1; }
        internal int heroRespawnTicks;
        /// <summary>Ticks until RecallHero puts him at the Hearthfire (11 Nov); 0: not recalling.</summary>
        internal int heroRecallTicks;
        internal Weapon weapon = Weapon.Bow;
        HeroTask task;
        /// <summary>The stick direction while held (unit length), or zero.</summary>
        Vec2 steer;
        Vec2 taskPos;
        int taskTarget;   // node slot, storehouse id or target id
        int taskItem;
        float taskTimer;
        internal HeroState heroState = HeroState.Idle;
        internal HeroIdle heroIdle;
        /// <summary>The node he is sent to gather (its id), 0 when his task is not Gather or the node is gone.</summary>
        internal int HeroTaskNode => task == HeroTask.Gather && taskTarget >= 0 && World.Nodes.IsAlive(taskTarget) ? World.Nodes.items[taskTarget].Id : 0;
        internal Vec2 heroPos;
        internal float heroFacing;

        float ReachMargin => Content.Hero.WorkReach;   // hero.json "workReachTiles"

        void SpawnHero(Vec2 at)
        {
            heroUnitId = World.SpawnUnit(Content.HeroUnitKind, at, at, special: true);
            if (HeroSlot(out int fs)) World.Units.focusFirst[fs] = heroFocusFirst;                   // his "Focus first" outlives a death
            heroPos = at;
            if (heroGodMode && HeroSlot(out int hs)) World.Units.invulnerable[hs] = true;
            ApplyHeroSpeed();
            ApplyWeapon();
            task = HeroTask.None;
            heroState = HeroState.Idle;
        }

        internal bool HeroMoving => task == HeroTask.Move;
        internal Vec2 HeroMoveTarget => taskPos;

        bool HeroSlot(out int slot) => World.Units.TryResolve(heroUnitId, out slot);

        internal bool HeroAlive => heroRespawnTicks <= 0 && HeroSlot(out _);

        void ApplyWeapon()
        {
            if (!HeroSlot(out int s)) return;
            var h = Content.Hero;
            var u = World.Units;
            if (weapon == Weapon.Bow) { u.shot[s] = World.RegisterShot(heroBow ?? Content.BowShot); u.range[s] = TechAtLeast(TechEffects.HeroBowRange, h.BowRange); u.hitsAir[s] = true; }
            else { u.shot[s] = World.RegisterShot(Content.SwordShot); u.range[s] = TechAtLeast(TechEffects.HeroAxeReach, h.SwordRange); u.hitsAir[s] = false; }
        }

        /// <summary>
        /// Where he comes in, comes back and is recalled to: 3 m south of the fire's centre; from rules 27 (17 Nov: on the 6 by 6 fire that is
        /// its edge, and walking north he slid into it and stood stuck) a metre and a half clear of its south side.
        /// </summary>
        Vec2 HeroHome => World.Rules >= World.RulesBeltWalk && Content.HearthfireKind >= 0
            ? Map.Hearthfire + new Vec2(0, -(Content.Tables.Buildings[Content.HearthfireKind].Size * GameContent.TileSize * 0.5f + 1.5f))
            : Map.Hearthfire + new Vec2(0, -3);

        void Order(Vec2 p)
        {
            if (!HeroSlot(out int s)) return;
            World.Units.orderX[s] = p.x;
            World.Units.orderY[s] = p.y;
        }

        void StopWalking()
        {
            if (!HeroSlot(out int s)) return;
            World.Units.orderX[s] = World.Units.x[s];
            World.Units.orderY[s] = World.Units.y[s];
        }

        /// <summary>Where to stand to work on a thing of this radius: on its edge, on the hero's side.</summary>
        Vec2 Approach(Vec2 centre, float radius)
        {
            var d = heroPos - centre;
            if (d.LengthSq < 0.01f) d = new Vec2(0, -1);
            return centre + d.Normalized * (radius + 0.6f);
        }

        void HeroBeforeStep()
        {
            if (!HeroComesBack(out int s)) return;
            var u = World.Units;
            if (heroRecallTicks > 0 && --heroRecallTicks == 0)
            {
                // Home: at the Hearthfire, whatever he was doing; what he carries stays on his back.
                var home = HeroHome;
                u.x[s] = home.x; u.y[s] = home.y; u.orderX[s] = home.x; u.orderY[s] = home.y;
                task = HeroTask.None; steer = Vec2.Zero; heroState = HeroState.Idle;
                events.Add((int)EventType.HeroRecalled, heroUnitId, 0, 0, 0, home);
            }
            heroPos = new Vec2(u.x[s], u.y[s]);
            // The stick: aim a little ahead of him every tick; walls stop him (the unit step refuses solid cells).
            if (steer.LengthSq > 0)
            {
                // Pushed against a wall he stands there: a walk order past it would take him round.
                var ahead = heroPos + steer * 1.5f;
                Order(World.Grid.WallStopsUnits(World.Grid.CellOf(heroPos), World.Grid.CellOf(ahead)) ? heroPos : ahead);
            }

            bool working = false; // hands busy this tick: he holds his fire
            switch (task)
            {
                case HeroTask.Move:
                    if (Vec2.Dist(heroPos, taskPos) <= 0.3f) task = HeroTask.None;
                    break;
                case HeroTask.Gather: working = HeroGathers(); break;
                case HeroTask.Load: working = HeroLoads(); break;
                case HeroTask.Unload: working = World.Walls.TryResolve(taskTarget, out int wsl) ? HeroMendsWall(wsl) : HeroUnloads(); break;
            }
            if (HeroSlot(out int hf)) u.holdFire[hf] = working || heroHoldsFire;   // SimOptions.HeroDoesNotAttack: never a blow or a shot
            FollowersKeepUp();
        }

        /// <summary>HeroBeforeStep: counts his way back after a fall (he comes back at the hearth); false while he is away, or with no slot.</summary>
        bool HeroComesBack(out int s)
        {
            s = -1;
            if (heroRespawnTicks > 0)
            {
                heroRespawnTicks--;
                if (heroRespawnTicks != 0) return false;
                steer = Vec2.Zero;
                SpawnHero(HeroHome);
                events.Add((int)EventType.HeroRespawned, heroUnitId, 0, 0, 0, heroPos);
            }
            return HeroSlot(out s);
        }

        /// <summary>The hero's gather task, one tick: walk to the node, then an item every GatherSecondsPerItem until his stack is full or it is dry. True: his hands are busy.</summary>
        bool HeroGathers()
        {
            var h = Content.Hero;
            var nodes = World.Nodes;
            if (!nodes.IsAlive(taskTarget)) { task = HeroTask.None; heroIdle = HeroIdle.NothingLeft; return false; }
            ref Node n = ref nodes.items[taskTarget];
            if (n.OccupiedBy != 0 && World.Buildings.TryResolve(n.OccupiedBy, out _)) { task = HeroTask.None; heroIdle = HeroIdle.Taken; return false; } // a camp was put on it
            // A tree blocks its 2 m path cell, so he may have to work it from the next cell.
            float reach = n.Radius + ReachMargin + (World.Grid.tree[World.Grid.CellOf(n.Pos)] ? World.Grid.CellSize * 0.75f : 0f);
            bool bank = FromBank(n.Kind);   // FTT-346: a pond is fished from its bank, not from inside it (Sim.Hero.Bank.cs)
            if (bank ? !AtBank(n.Pos) : Vec2.Dist(heroPos, n.Pos) > reach)
            {
                // 12 Nov: standing on the spot he was sent to and still out of reach, he says so instead of standing there for ever.
                if (Vec2.Dist(heroPos, taskPos) <= 0.5f && !(World.Units.TryResolve(heroUnitId, out int hs) && World.Units.state[hs] == (byte)UnitState.Walking)) { task = HeroTask.None; heroIdle = HeroIdle.CannotReach; return false; }
                Order(taskPos); return false;
            }
            StopWalking();
            int gs = SlotFor(n.Item);
            if (gs < 0 || slotCount[gs] >= HeroStackMax) { task = HeroTask.None; heroIdle = HeroIdle.StackFull; return true; }
            if (n.Remaining < 1f) { task = HeroTask.None; heroIdle = HeroIdle.NothingLeft; return true; }
            taskTimer += SimTime.Dt;
            if (taskTimer >= h.GatherSecondsPerItem)
            {
                taskTimer -= h.GatherSecondsPerItem;
                if (!World.Unlimited(n.Kind)) n.Remaining -= 1f;   // 14 Nov: a deposit never runs out
                AddToSlot(gs, n.Item);
                World.Stats.ItemsProduced++;
                events.Add((int)EventType.HeroLoaded, heroUnitId, n.Item, n.Id, 1, heroPos);
                events.Add((int)EventType.HeroGathered, heroUnitId, n.Item, n.Id, 1, n.Pos);
                // He keeps going item after item; these say why he stops.
                if (slotCount[gs] >= HeroStackMax) events.Add((int)EventType.HeroStackFull, heroUnitId, n.Item, n.Id, 0, heroPos);
                if (n.Remaining < 1f) events.Add((int)EventType.NodeDry, n.Id, n.Item, heroUnitId, 0, n.Pos);
            }
            return true;
        }

        /// <summary>The start of a hand task at a building, one tick: its slot once he stands beside it (he stops there); -1 while he still walks
        /// to it, or when it is gone (the task ends).</summary>
        int BesideTaskBuilding()
        {
            if (!World.Buildings.TryResolve(taskTarget, out int bs)) { task = HeroTask.None; return -1; }
            if (!InReach(World.Buildings.items[bs])) { Order(taskPos); return -1; }
            StopWalking();
            return bs;
        }

        /// <summary>The hero's load task, one tick: at the building, an item of what it gives onto his back every LoadSecondsPerItem. True: his hands are busy.</summary>
        bool HeroLoads()
        {
            var h = Content.Hero;
            int bs = BesideTaskBuilding();
            if (bs < 0) return false;
            ref Building b = ref World.Buildings.items[bs];
            int ls = SlotFor(taskItem);
            if (ls < 0 || slotCount[ls] >= HeroStackMax || World.TakeableAt(b, taskItem) <= 0) { task = HeroTask.None; return true; }
            taskTimer += SimTime.Dt;
            if (taskTimer >= h.LoadSecondsPerItem)
            {
                taskTimer -= h.LoadSecondsPerItem;
                World.TakeOneAt(ref b, taskItem, heroUnitId, heroPos);
                AddToSlot(ls, taskItem);
                if (slotCount[ls] >= HeroStackMax) events.Add((int)EventType.HeroStackFull, heroUnitId, taskItem, 0, 0, heroPos);
                events.Add((int)EventType.HeroLoaded, heroUnitId, taskItem, taskTarget, 1, heroPos);
            }
            return true;
        }

        /// <summary>The hero's unload task on a wall piece, one tick: he mends it with what he carries. True: his hands are busy.</summary>
        bool HeroMendsWall(int wsl)
        {
            var h = Content.Hero;
            ref readonly Wall w = ref World.Walls.Get(wsl);
            if (World.DistPointSegment(heroPos, w.From, w.To) > h.WallReach) { Order(taskPos); return false; } // he stops at the edge of the wall's 2 m cell (hero.json "wallReachTiles")
            StopWalking();
            int rs = SlotHolding(Content.Tables.Walls[w.Kind].RepairItem);
            if (rs < 0 || WallsShutNow) { task = HeroTask.None; return true; }   // rules 116: night fell while he mended: he stops, the rest stays on his back
            taskTimer += SimTime.Dt;
            float perItem = h.LoadSecondsPerItem * World.WorkSlow;   // rules 101: slower at night
            if (taskTimer >= perItem)
            {
                taskTimer -= perItem;
                float mended = World.RepairWall(w.Id, slotItem[rs]);
                if (mended <= 0) { task = HeroTask.None; return true; } // whole again: the rest stays on his back
                TakeFromSlot(rs);
                events.Add((int)EventType.WallRepaired, w.Id, w.Kind, heroUnitId, mended, (w.From + w.To) * 0.5f);
            }
            return true;
        }

        /// <summary>The hero's unload task on a building, one tick: what it accepts goes in, an item every LoadSecondsPerItem. True: his hands are busy.</summary>
        bool HeroUnloads()
        {
            var h = Content.Hero;
            int bs = BesideTaskBuilding();
            if (bs < 0) return false;
            ref Building b = ref World.Buildings.items[bs];
            // A column it cannot take is skipped and stays on his back, it never blocks the other.
            int us = -1;
            for (int i = 0; i < 2 && us < 0; i++) if (slotCount[i] > 0 && World.Accepts(b, slotItem[i])) us = i;
            if (us < 0)
            {
                task = HeroTask.None;
                int left = slotCount[0] > 0 ? 0 : slotCount[1] > 0 ? 1 : -1;
                if (left >= 0) events.Add((int)EventType.HeroUnloadRefused, heroUnitId, slotItem[left], b.Id, LevelToTake(b, slotItem[left]), heroPos);
                return true;
            }
            taskTimer += SimTime.Dt;
            if (taskTimer >= h.LoadSecondsPerItem)
            {
                taskTimer -= h.LoadSecondsPerItem;
                int item = slotItem[us];
                if (World.Insert(ref b, item, events))
                {
                    TakeFromSlot(us);
                    events.Add((int)EventType.HeroUnloaded, heroUnitId, item, b.Id, 1, heroPos);
                    TutorialHeardUnload(item, b.Id);
                }
            }
            return true;
        }

        /// <summary>Followers walk with him, in a loose ring behind. When he stands still near an enemy, they close in to half their range.</summary>
        void FollowersKeepUp()
        {
            var u = World.Units;
            bool heroStill = heroState != HeroState.Walking;
            int k = 0;
            for (int us = 0; us < u.High; us++)
            {
                if (!u.IsAlive(us) || u.special[us] || !u.following[us]) continue;
                if (heroStill)
                {
                    var up = new Vec2(u.x[us], u.y[us]);
                    int target = World.FindTargetForUnit(us, up, u.range[us] * 1.5f, (Hollowtide.Core.TargetRule)u.rule[us]);
                    if (target >= 0)
                    {
                        var tp = new Vec2(World.Enemies.x[target], World.Enemies.y[target]);
                        float d = Vec2.Dist(up, tp);
                        float want = u.range[us] * 0.5f;
                        if (d > want + 0.5f)
                        {
                            var stand = tp + (up - tp).Normalized * want;
                            u.orderX[us] = stand.x; u.orderY[us] = stand.y;
                        }
                        else { u.orderX[us] = up.x; u.orderY[us] = up.y; }
                        k++;
                        continue;
                    }
                }
                float a = k * 2.3999632f; // golden angle spreads them out
                float r = 2f + 0.4f * (k / 6);
                u.orderX[us] = heroPos.x + DetMath.Cos(a) * r;
                u.orderY[us] = heroPos.y + DetMath.Sin(a) * r;
                k++;
            }
        }

        bool InReach(in Building b)
            => World.InFoot(b, heroPos, ReachMargin);   // 26 Nov: a 2 by 1 too

        void HeroAfterStep()
        {
            var h = Content.Hero;
            if (heroRespawnTicks > 0) { heroState = HeroState.Dead; return; }
            if (!HeroSlot(out int s))
            {
                // He fell this tick.
                heroRespawnTicks = Math.Max(1, (int)Math.Round((Guided ? tutorial.HeroRespawnSeconds : h.RespawnSeconds) * HeroRespawnScale * SimTime.TicksPerSecond));
                for (int i = 0; i < 2; i++)
                {
                    if (slotCount[i] > 0 && slotItem[i] >= 0) World.AddToPile(slotItem[i], slotCount[i], heroUnitId, heroPos); // what he carried goes back to the pile
                    slotCount[i] = 0; slotItem[i] = -1;
                }
                task = HeroTask.None;
                heroState = HeroState.Dead;
                events.Add((int)EventType.HeroDied, heroUnitId, 0, 0, 0, heroPos);
                ClearAura();
                return;
            }
            var u = World.Units;
            heroPos = new Vec2(u.x[s], u.y[s]);
            heroFacing = u.facing[s];

            switch (task)
            {
                case HeroTask.Gather: heroState = u.state[s] == (byte)UnitState.Walking ? HeroState.Walking : HeroState.Gathering; break;
                case HeroTask.Load: heroState = u.state[s] == (byte)UnitState.Walking ? HeroState.Walking : HeroState.Loading; break;
                case HeroTask.Unload: heroState = u.state[s] == (byte)UnitState.Walking ? HeroState.Walking : HeroState.Unloading; break;
                default:
                    heroState = u.state[s] == (byte)UnitState.Walking ? HeroState.Walking : u.state[s] == (byte)UnitState.Attacking ? HeroState.Shooting : HeroState.Idle;
                    break;
            }

            // Ruins give their reward once, to the first visit.
            for (int i = 0; i < ruins.Count; i++)
            {
                var r = ruins[i];
                if (r.Looted || Vec2.DistSq(r.Pos, heroPos) > Content.Hero.LootReach * Content.Hero.LootReach) continue;
                r.Looted = true;
                foreach (var kv in r.Reward)
                {
                    int item = Content.Tables.Items.Find(kv.Key);
                    if (item >= 0) World.AddToPile(OpenInstead(item), kv.Value, r.Id, r.Pos);
                }
                events.Add((int)EventType.RuinLooted, r.Id, 0, 0, 0, r.Pos);
            }

            // Aura: towers near him fire faster.
            float r2 = AuraRadius * AuraRadius;
            float boosted = 1f + h.AuraSpeedBonus;
            var b = World.Buildings;
            for (int bs = 0; bs < b.High; bs++)
            {
                if (!b.IsAlive(bs)) continue;
                ref Building bd = ref b.items[bs];
                if (Content.Tables.Buildings[bd.Kind].Role != BuildingRole.Tower) continue;
                bd.RateScale = Vec2.DistSq(bd.Pos, heroPos) <= r2 ? boosted : 1f;
            }
        }

        /// <summary>18 Nov: the hero's aura reach now: hero.json auraRadius, grown by as much as the ember tree grew his bow (Longbow).</summary>
        public float AuraRadius => Content.Hero.AuraRadius + Math.Max(0f, BowRange - Content.Hero.BowRange);

        /// <summary>18 Nov: his bow's reach now (hero.json bowRange, or the tree's Longbow).</summary>
        public float BowRange => TechAtLeast(TechEffects.HeroBowRange, Content.Hero.BowRange);

        void ClearAura()
        {
            var b = World.Buildings;
            for (int bs = 0; bs < b.High; bs++) if (b.IsAlive(bs)) b.items[bs].RateScale = 1f;
        }
    }
}
