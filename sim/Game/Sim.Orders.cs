#nullable enable
using System.Linq;
using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // The other orders: removing, pause, target rules, repairs, the hero's tasks, calling units, attacks and group orders.
    public sealed partial class Sim
    {
        Result DoRemove(Remove c, bool apply)
        {
            c = c with { Id = World.TopPiece(c.Id) }; // on a crossed tile the bridge goes first, the belt below on the next call
            int kind = Ids.Kind(c.Id);
            // 12 Nov (Yassine clicked Remove five times on a junction: start, cancel, start, cancel, start): a second Remove is refused, it never
            // cancels; the screen shows the thing coming down (State.TakeDownProgress), and Undo sends CancelTakeDown.
            if (World.ComingDown(c.Id)) return Result.Fail(Reasons.AlreadyComingDown);
            if (World.RuinOf(c.Id) is WallRuin ruin)   // 18 Nov, rules 40: a ruin is taken away, nothing back
            {
                var rm = (ruin.From + ruin.To) * 0.5f;
                if (!InBuildCircle(rm)) return Result.Fail(FarWhy(rm));
                if (WallsShutNow) return Result.Fail(Reasons.NightWalls);   // rules 116: its edge stays a ruin till day (no new wall laid in its place)
                if (apply) World.RemoveRuin(ruin.Id, events);
                return Result.Success;
            }
            if (World.BeltRuinOf(c.Id) is int g && g >= 0)   // rules 142: a belt ruin is cleared for half back, as a building ruin
            {
                var at0 = World.BeltGaps[g].Pos;
                if (!InBuildCircle(at0)) return Result.Fail(FarWhy(at0));
                if (!apply) return Result.Success;
                var had = World.Pile.ToArray();
                World.RemoveBeltRuin(g, events);
                return new Result(true, null, PileChange(had));
            }
            if (kind == Ids.KindStatic)
            {
                if (!World.Nodes.TryResolve(c.Id, out int ns) || World.Nodes.items[ns].Kind < 0) return Result.Fail(Reasons.NoTarget);
                if (!World.Blocks(World.Nodes.items[ns].Kind)) return Result.Fail(Reasons.NotRemovable);
                if (!InBuildCircle(World.Nodes.items[ns].Pos)) return Result.Fail(FarWhy(World.Nodes.items[ns].Pos));
                if (apply)
                {
                    Content.NodeCutSeconds.TryGetValue(Content.Tables.NodeKinds[World.Nodes.items[ns].Kind], out float cut);
                    if (cut > 0) World.StartTakeDown(c.Id, cut, events);
                    else World.TakeDownNode(ns, events);
                }
                return new Result(true, null, new Dictionary<string, int>());
            }
            bool exists = kind switch
            {
                Ids.KindBuilding => World.Buildings.TryResolve(c.Id, out _),
                Ids.KindBelt => World.BeltPieces.TryResolve(c.Id, out _),
                Ids.KindSplitter => World.Splitters.TryResolve(c.Id, out _),
                Ids.KindWall => World.Walls.TryResolve(c.Id, out _),
                Ids.KindTrap => World.Traps.TryResolve(c.Id, out _),   // FTT-453: a stake trap is taken down like the rest, its cost back for the charges left (World.RemoveTrap)
                _ => false,
            };
            if (!exists) return Result.Fail(kind == Ids.KindEnemy || kind == Ids.KindUnit ? Reasons.NotRemovable : Reasons.NoTarget);
            if (kind == Ids.KindBuilding && World.Buildings.TryResolve(c.Id, out int bs))
            {
                ref readonly Building rb = ref World.Buildings.items[bs];
                if (rb.Protected) return Result.Fail(Reasons.NotRemovable);
                if (rb.LastHitTick > 0 && World.Tick - rb.LastHitTick < Content.RepairWaitAfterHitSeconds * SimTime.TicksPerSecond) return Result.Fail(Reasons.UnderAttack);
            }
            if (World.PlaceOf(c.Id, out var at) && !InBuildCircle(at)) return Result.Fail(FarWhy(at));
            if (!apply) return Result.Success;
            var before = World.Pile.ToArray();
            TakeDown(c.Id);
            var refund = PileChange(before);
            return new Result(true, null, refund);
        }

        Result DoSetPaused(SetPaused c, bool apply)
        {
            if (!World.Buildings.TryResolve(c.BuildingId, out int bs)) return Result.Fail(Reasons.NoTarget);
            ref var b = ref World.Buildings.items[bs];
            var kind = Content.Tables.Buildings[b.Kind];
            var role = kind.Role;
            // 26 Nov (FTT-080 review): a storehouse that keeps its own stock gives it out on a belt, so it stops like an unloader.
            if (role != BuildingRole.Extractor && role != BuildingRole.Refiner && role != BuildingRole.Barracks && role != BuildingRole.Unloader && !World.OwnStore(kind)) return Result.Fail(Reasons.CannotPause);
            if (b.Wrecked) return Result.Fail(Reasons.NoTarget);
            if (apply) b.Paused = c.Paused;
            return Result.Success;
        }

        Result DoSetTargetRule(SetTargetRule c, bool apply)
        {
            if ((byte)c.Rule > (byte)TargetRule.Nearest) return Result.Fail(Reasons.UnknownKind);
            var rule = (Hollowtide.Core.TargetRule)(byte)c.Rule;
            if (World.Buildings.TryResolve(c.Id, out int bs))
            {
                if (Content.Tables.Buildings[World.Buildings.items[bs].Kind].Role != BuildingRole.Tower) return Result.Fail(Reasons.NoTarget);
                if (apply) World.Buildings.items[bs].Rule = rule;
                return Result.Success;
            }
            if (World.Units.TryResolve(c.Id, out int us))
            {
                if (apply) World.Units.rule[us] = (byte)rule;
                return Result.Success;
            }
            return Result.Fail(Reasons.NoTarget);
        }

        Result DoRepairWall(RepairWall c, bool apply)
        {
            if (!World.Walls.TryResolve(c.Id, out int ws)) return Result.Fail(Reasons.NoTarget);
            ref Wall w = ref World.Walls.items[ws];
            var kind = Content.Tables.Walls[w.Kind];
            if (kind.RepairItem < 0) return Result.Fail(Reasons.NoTarget);
            if (World.OnSite(c.Id)) return Result.Fail(Reasons.Busy);
            float missingHp = w.MaxHp - w.Hp;
            if (missingHp <= 0) return Result.Fail(Reasons.NotDamaged);
            if (WallsShutNow) return Result.Fail(Reasons.NightWalls);   // rules 116: walls are mended by day only
            if (World.Rules >= World.RulesWalkToBuild && !InBuildCircle((w.From + w.To) * 0.5f)) return Result.Fail(FarWhy((w.From + w.To) * 0.5f));   // 17 Nov: a repair is building
            int need = (int)Math.Ceiling(missingHp / Math.Max(1f, kind.RepairPerItem));
            string item = Content.Tables.Items[kind.RepairItem];
            var cost = new Dictionary<string, int> { [item] = need };
            bool wood = kind.RepairItem == Content.Wood;
            int have = wood ? World.PileOf(kind.RepairItem) + (plankItem >= 0 ? World.PileOf(plankItem) * World.StandInRate : 0) : World.PileOf(kind.RepairItem);
            int lacks = need - have;
            if (lacks > 0) return new Result(false, "not_enough_" + item) { Missing = new Dictionary<string, int> { [item] = lacks }, Cost = cost };
            var repairTotals = new int[Content.Tables.Items.Count];
            repairTotals[kind.RepairItem] = need;
            var repairPays = PaysForTotals(repairTotals);
            if (!apply) return new Result(true, null) { Cost = cost, Pays = repairPays };
            var mid = (w.From + w.To) * 0.5f;
            if (wood) World.PayWood(need, w.Id, mid); else World.AddToPile(kind.RepairItem, -need, w.Id, mid);
            World.Mend(w.Id, missingHp);   // rules 101: whole at once by day, slowly at night
            events.Add((int)EventType.WallRepaired, w.Id, w.Kind, 0, missingHp, mid);
            return new Result(true, null) { Cost = cost, Pays = repairPays };
        }

        Result DoSetUnloaderItem(SetUnloaderItem c, bool apply)
        {
            if (!World.Buildings.TryResolve(c.Id, out int bs) || Content.Tables.Buildings[World.Buildings.items[bs].Kind].Role != BuildingRole.Unloader) return Result.Fail(Reasons.NoTarget);
            if (c.Item < -1 || c.Item >= Content.Tables.Items.Count || (c.Item >= 0 && c.Item == Content.Tables.RetiredItem && World.Rules >= World.RulesOneWood)) return Result.Fail(Reasons.WrongItem);
            if (apply) World.Buildings.items[bs].UnloaderItem = c.Item;
            return Result.Success;
        }

        Result DoSetRally(SetRally c, bool apply)
        {
            if (!World.Buildings.TryResolve(c.BarracksId, out int bs) || Content.Tables.Buildings[World.Buildings.items[bs].Kind].Role != BuildingRole.Barracks)
                return Result.Fail(Reasons.NoTarget);
            if (!World.Grid.InMap(c.Pos)) return Result.Fail(Reasons.Blocked);
            if (apply) World.Buildings.items[bs].Rally = c.Pos;
            return Result.Success;
        }

        Result DoHeroMove(HeroMove c, bool apply)
        {
            if (!HeroAlive) return Result.Fail(Reasons.HeroDead);
            if (World.Rules >= World.RulesClosedTile && !World.WalkCanStart(heroPos)) return Result.Fail(Reasons.Blocked);   // rules 114: an order that cannot start is refused, not taken in silence
            if (!apply) return Result.Success;
            // Onto rock, water or a wall, or behind a mountain: he walks to the closest point he can reach and stops there.
            var g = World.Grid;
            var want = new Vec2(Math.Max(g.Origin.x + 0.01f, Math.Min(g.Origin.x + g.WorldWidth - 0.01f, c.Pos.x)), Math.Max(g.Origin.y + 0.01f, Math.Min(g.Origin.y + g.WorldHeight - 0.01f, c.Pos.y)));
            task = HeroTask.Move;
            taskPos = World.ClosestReachable(heroPos, want);
            Order(taskPos);
            State?.Refresh(); // the click marker can read MoveTarget at once
            return Result.Success;
        }

        Result DoHeroGather(HeroGather c, bool apply)
        {
            if (!HeroAlive) return Result.Fail(Reasons.HeroDead);
            if (!World.Nodes.TryResolve(c.NodeId, out int ns) || World.Nodes.items[ns].Kind < 0) return Result.Fail(Reasons.NotANode);
            ref readonly Node n = ref World.Nodes.Get(ns);
            if (!World.ItemOpen(n.Item)) return Result.Fail(Reasons.LockedAt(Content.Tables.ItemLevel[n.Item]));
            if (n.OccupiedBy != 0 && World.Buildings.TryResolve(n.OccupiedBy, out _)) return Result.Fail(Reasons.Occupied);
            int gs = SlotFor(n.Item);
            if (gs < 0 || slotCount[gs] >= HeroStackMax) return Result.Fail(Reasons.StackFull);
            if (n.Remaining < 1f) return Result.Fail(Reasons.NothingLeft);
            if (!apply) return Result.Success;
            task = HeroTask.Gather;
            taskTarget = ns;
            taskTimer = 0;
            taskPos = World.ClosestReachable(heroPos, FromBank(n.Kind) ? BankSpot(n.Pos, n.Radius) : Approach(n.Pos, n.Radius)); // beside the tree, not inside its blocked cell; a pond from its bank
            Order(taskPos);
            return Result.Success;
        }

        Result DoHeroLoad(HeroLoad c, bool apply)
        {
            if (!HeroAlive) return Result.Fail(Reasons.HeroDead);
            if (!World.Buildings.TryResolve(c.StorehouseId, out int bs) || World.Buildings.items[bs].Wrecked || Content.Tables.Buildings[World.Buildings.items[bs].Kind].Role != BuildingRole.Storehouse)
                return Result.Fail(Reasons.NotAStorehouse);
            if (World.Buildings.items[bs].Rising) return Result.Fail(Reasons.Busy);
            int item = Content.Tables.Items.Find(c.Item);
            if (item < 0 || (item == Content.Tables.RetiredItem && World.Rules >= World.RulesOneWood)) return Result.Fail(Reasons.UnknownKind);
            if (!World.ItemOpen(item)) return Result.Fail(Reasons.LockedAt(Content.Tables.ItemLevel[item]));
            int ls = SlotFor(item);
            if (ls < 0 || slotCount[ls] >= HeroStackMax) return Result.Fail(Reasons.StackFull);
            ref readonly Building b = ref World.Buildings.Get(bs);
            if (World.TakeableAt(b, item) <= 0) return Result.Fail("not_enough_" + c.Item);   // FTT-124: only what this storehouse holds
            if (!apply) return Result.Success;
            task = HeroTask.Load;
            taskTarget = b.Id;
            taskItem = item;
            taskTimer = 0;
            taskPos = Approach(b.Pos, World.FootRadius(b));
            Order(taskPos);
            return Result.Success;
        }

        Result DoHeroUnload(HeroUnload c, bool apply)
        {
            if (!HeroAlive) return Result.Fail(Reasons.HeroDead);
            if (World.Walls.TryResolve(c.TargetId, out int wsl))
            {
                // Mending a wall by hand: only its own material, and only while it is damaged.
                if (Carried <= 0) return Result.Fail(Reasons.StackEmpty);
                ref readonly Wall w = ref World.Walls.Get(wsl);
                if (w.Rising) return Result.Fail(Reasons.Busy);
                if (SlotHolding(Content.Tables.Walls[w.Kind].RepairItem) < 0) return Result.Fail(Reasons.WrongItem);
                if (w.Hp >= w.MaxHp) return Result.Fail(Reasons.NotDamaged);
                if (WallsShutNow) return Result.Fail(Reasons.NightWalls);   // rules 116
                if (!apply) return Result.Success;
                task = HeroTask.Unload;
                taskTarget = w.Id;
                taskTimer = 0;
                var mid = (w.From + w.To) * 0.5f;
                taskPos = Approach(mid, 0.5f);
                Order(taskPos);
                return Result.Success;
            }
            if (!World.Buildings.TryResolve(c.TargetId, out int bs)) return Result.Fail(Reasons.NoTarget);
            if (Carried <= 0) return Result.Fail(Reasons.StackEmpty);
            ref readonly Building b = ref World.Buildings.Get(bs);
            if (b.Rising) return Result.Fail(Reasons.Busy);
            var role = Content.Tables.Buildings[b.Kind].Role;
            bool takesKind = false, room = false;
            int needsLevel = 0;
            for (int si = 0; si < 2; si++)
            {
                if (slotCount[si] <= 0) continue;
                int it = slotItem[si];
                bool kindTakes = role switch
                {
                    BuildingRole.Tower => Content.Tables.Buildings[b.Kind].FeedByItem[it] != null,
                    BuildingRole.Refiner or BuildingRole.Barracks => RecipesUse(b.Kind, it) || Content.Tables.Buildings[b.Kind].GarrisonUses(it),   // FTT-324, FTT-330: a garrison's fed item and arms
                    BuildingRole.Storehouse => World.StoreTakesKind(b, it),   // FTT-124: a second kind is the wrong item, not "full"
                    BuildingRole.Sink => World.Accepts(b, it),
                    _ => false,
                };
                if (!kindTakes) continue;
                int level = LevelToTake(b, it);
                if (level > 0) { needsLevel = needsLevel == 0 ? level : Math.Min(needsLevel, level); continue; }
                takesKind = true;
                room |= World.Accepts(b, it);
            }
            if (!takesKind) return Result.Fail(needsLevel > 0 ? Reasons.LockedAt(needsLevel) : Reasons.WrongItem);
            if (!room) return Result.Fail(Reasons.TargetFull);
            if (!apply) return Result.Success;
            task = HeroTask.Unload;
            taskTarget = b.Id;
            taskTimer = 0;
            taskPos = Approach(b.Pos, World.FootRadius(b));
            Order(taskPos);
            return Result.Success;
        }

        /// <summary>Levelling is a choice: the whole bill leaves the pile at once, or nothing does and Missing says what lacks.</summary>
        Result GrowByBill(bool apply)
        {
            if (hearthfireLevel >= Content.HearthfireLevels.Count) return Result.Fail(Reasons.MaxLevel);
            Dictionary<string, int>? missing = null;
            string? first = null;
            int billPlanks = 0;
            foreach (var (item, count) in CoreBill) if (item == plankItem) billPlanks += count;
            foreach (var (item, count) in CoreBill)
            {
                int have = item == Content.Wood && plankItem >= 0 ? World.PileOf(item) + Math.Max(0, World.PileOf(plankItem) - billPlanks) * World.StandInRate : item < 0 ? 0 : World.PileOf(item);
                int lacks = item < 0 ? 0 : count - have;
                if (lacks <= 0) continue;
                missing = missing ?? new Dictionary<string, int>();
                missing[Content.Tables.Items[item]] = lacks;
                first = first ?? "not_enough_" + Content.Tables.Items[item];
            }
            if (missing != null) return new Result(false, first) { Missing = missing };
            if (!apply) return Result.Success;
            foreach (var (item, count) in CoreBill)
                if (item >= 0 && item != Content.Wood) World.AddToPile(item, -count, hearthfireId, Map.Hearthfire);
            foreach (var (item, count) in CoreBill)
                if (item >= 0 && item == Content.Wood) World.PayWood(count, hearthfireId, Map.Hearthfire);
            hearthfireLevel++;
            ApplyHearthfireLevel(silent: false);
            State.Refresh();
            return Result.Success;
        }

        /// <summary>The core level this building needs to take this item, 0 when it can now.</summary>
        int LevelToTake(in Building b, int item)
        {
            var k = Content.Tables.Buildings[b.Kind];
            if (k.Role == BuildingRole.Storehouse) return 0;
            int level = Content.Tables.ItemLevel[item];
            if (k.Role == BuildingRole.Refiner || k.Role == BuildingRole.Barracks)
            {
                if (!k.GarrisonUses(item)) level = int.MaxValue;   // FTT-324, FTT-330: a garrison's fed item and arms open at their own level
                foreach (var r in k.Recipes)
                {
                    if (!r.Uses(item)) continue;
                    int needs = 0;
                    foreach (int made in r.Out) needs = Math.Max(needs, Content.Tables.ItemLevel[made]);
                    level = Math.Min(level, needs);
                }
            }
            return LevelReached(level) ? 0 : level;
        }

        bool RecipesUse(int kind, int item)
        {
            foreach (var r in Content.Tables.Buildings[kind].Recipes) if (r.Uses(item)) return true;
            return false;
        }

        Result DoCallUnits(HeroCallUnits c, bool apply)
        {
            if (!HeroAlive) return Result.Fail(Reasons.HeroDead);
            if (!apply) return Result.Success;
            var u = World.Units;
            float r2 = c.Radius * c.Radius;
            for (int s = 0; s < u.High; s++)
                if (u.IsAlive(s) && !u.special[s] && Vec2.DistSq(new Vec2(u.x[s], u.y[s]), heroPos) <= r2 && World.Reaches(heroPos, new Vec2(u.x[s], u.y[s]), ReachWay.Floor)) u.following[s] = true; // 11 Nov night: his own floor only
            return Result.Success;
        }

        /// <summary>
        /// CallUnits (to == null) and MoveUnits. Each id answers for itself: no_target for an id that is no living unit or is the hero. Called: hero_dead
        /// for every unit while he is down. Moved: the place must be in the map and open ground (blocked), and each unit takes a spot of a small square
        /// round it, a metre apart in the order asked, falling back to the place itself where that spot is rock, water or woods.
        /// </summary>
        Result DoAttackTarget(AttackTarget c, bool apply)
        {
            var u = World.Units;
            var answers = new List<UnitAnswer>(c.Ids == null ? 0 : c.Ids.Count);
            bool enemy = World.Enemies.TryResolve(c.EnemyId, out int es) && World.Enemies.hp[es] > 0;
            bool flies = enemy && Content.Tables.Enemies[World.Enemies.kind[es]].Flies;
            int taken = 0;
            if (c.Ids != null)
                foreach (int id in c.Ids)
                {
                    string? why = enemy ? null : Reasons.NoTarget;
                    int us = -1, bs = -1;
                    bool hero = id == heroUnitId && id != 0;
                    if (why == null && hero && !HeroAlive) why = Reasons.HeroDead;
                    else if (why == null && World.IsSoldier(id)) why = Reasons.Soldier;   // FTT-323
                    else if (why == null && u.TryResolve(id, out us) && u.hp[us] > 0 && (!u.special[us] || hero)) { if (flies && !u.hitsAir[us]) why = CannotHitAir; }
                    else if (why == null && World.Buildings.TryResolve(id, out bs) && Content.Tables.Buildings[World.Buildings.items[bs].Kind].Role == BuildingRole.Tower && !World.Buildings.items[bs].Wrecked)
                    {
                        var tk = Content.Tables.Buildings[World.Buildings.items[bs].Kind];
                        if (flies ? !tk.HitsAir : !tk.HitsGround) why = CannotHitAir;
                    }
                    else if (why == null) why = Reasons.NoTarget;
                    answers.Add(new UnitAnswer { Id = id, Reason = why });
                    if (why != null) continue;
                    taken++;
                    if (!apply) continue;
                    if (bs >= 0) { World.Buildings.items[bs].Focus = c.EnemyId; continue; }
                    if (hero) { task = HeroTask.None; steer = Vec2.Zero; }
                    World.OrderUnit(us, c.EnemyId, null);
                }
            var r = taken > 0 ? new Result(true, null) : Result.Fail(enemy ? (answers.Count > 0 ? answers[0].Reason : Reasons.NoTarget) : Reasons.NoTarget);
            r.PerUnit = answers;
            return r;
        }

        /// <summary>AttackTarget: a flyer asked of a unit or tower that only hits the ground.</summary>
        public const string CannotHitAir = "cannot_hit_air";

        Result DoGroupOrder(List<int> ids, Vec2? to, bool apply, bool attackMove = false)
        {
            var u = World.Units;
            var answers = new List<UnitAnswer>(ids == null ? 0 : ids.Count);
            string? all = null;
            if (to == null && !HeroAlive) all = Reasons.HeroDead;
            // 14 Nov evening (Yassine: "Units can't walk on the lake" in winter): the target was checked as if lakes never froze, so a spot on the
            // ice was refused "blocked". From level 9 the ice is ground for this check too, as for every walk.
            bool ice = World.Rules >= World.RulesRouterFlow && World.LakesFrozen;
            if (to != null && (!World.Grid.InMap(to.Value) || World.Grid.Solid(World.Grid.CellOf(to.Value), ice))) all = Reasons.Blocked;
            int taken = 0;
            int side = ids == null ? 1 : Math.Max(1, (int)Math.Ceiling(Math.Sqrt(ids.Count)));
            if (ids != null)
                for (int i = 0; i < ids.Count; i++)
                {
                    int id = ids[i];
                    string? why = all;
                    // The hero walks with a moved group (10 Nov); he never follows himself.
                    bool hero = to != null && id == heroUnitId && id != 0;
                    if (hero) { if (why == null && !HeroAlive) why = Reasons.HeroDead; }
                    else if (!u.TryResolve(id, out int ss) || u.hp[ss] <= 0 || u.special[ss]) why = Reasons.NoTarget;
                    else if (World.IsSoldier(id)) why = Reasons.Soldier;   // FTT-323: a garrison soldier takes no orders
                    answers.Add(new UnitAnswer { Id = id, Reason = why });
                    if (why != null) continue;
                    taken++;
                    if (!apply) continue;
                    u.TryResolve(id, out int s);
                    if (to == null) { World.OrderUnit(s, 0, null); u.following[s] = true; continue; }
                    int k = taken - 1;
                    var spot = new Vec2(to.Value.x + (k % side - (side - 1) * 0.5f), to.Value.y + (k / side - (side - 1) * 0.5f));
                    if (!World.Grid.InMap(spot) || World.Grid.Solid(World.Grid.CellOf(spot), ice)) spot = to.Value;
                    if (hero)
                    {
                        steer = Vec2.Zero;
                        DoHeroMove(new HeroMove(spot), true);
                        if (attackMove) { task = HeroTask.None; World.OrderUnit(s, 0, taskPos); }
                        else World.OrderUnit(s, 0, null);
                        continue;
                    }
                    World.OrderUnit(s, 0, attackMove ? spot : (Vec2?)null);
                    u.orderX[s] = spot.x; u.orderY[s] = spot.y;
                }
            var r = taken > 0 ? new Result(true, null) : Result.Fail(all ?? Reasons.NoTarget);
            r.PerUnit = answers;
            return r;
        }
    }
}
