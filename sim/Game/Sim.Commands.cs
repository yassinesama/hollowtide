using System.Linq;
using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // Apply and Check share one path: Check runs every rule and stops before changing anything. Here: the path, and the small orders. The others are in Sim.Routes.cs (belt routes for the preview), Sim.Placing.cs (placing, belts, walls), Sim.Orders.cs (removing, the hero, units) and Sim.Bills.cs (prices).
    public sealed partial class Sim
    {
        /// <summary>Does the command now. The answer says ok or the short reason it was refused.</summary>
        public Result Apply(Command command)
        {
            Recorder?.Invoke(TickCount, command);
            StopWalkToBuild(command);
            playedLines.Add(CommandLog.Line(TickCount, command));
            Result r;
            try { r = Run(command, apply: true); }
            catch (Exception e) { r = Failed(command, e); }   // 17 Nov (his game froze on one order): a command that throws is refused, the game ticks on
            if (r.Ok && tutorial != null) TutorialSaw(command);   // 16 Nov: the hero tutorial's steps see what the player did
            if (r.Ok && command is HeroMove || r.Ok && command is HeroGather || r.Ok && command is HeroLoad || r.Ok && command is HeroUnload || r.Ok && command is HeroSteer) heroIdle = HeroIdle.None; // a new order: the last stop's reason is over
            return r;
        }

        /// <summary>Told every command Apply receives, with the tick, in the order they came (a test that writes a replay file).</summary>
        public Action<int, Command> Recorder;

        /// <summary>The answer Apply would give, without changing anything (for the placement ghost).</summary>
        public Result Check(Command command)
        {
            try { return Run(command, apply: false); }
            catch (Exception e) { return Failed(command, e); }
        }

        /// <summary>17 Nov: what threw inside the last command that threw (null none), for the run's error file; the command itself is refused internal_error.</summary>
        public string LastCommandError => lastCommandError;
        [NotSaved] string lastCommandError;

        Result Failed(Command command, Exception e)
        {
            lastCommandError = $"{command.GetType().Name} at tick {TickCount}: {e.GetType().Name}: {e.Message}\n{e.StackTrace}";
            events.Add((int)EventType.CommandFailed, 0, 0, 0, 0, heroPos);
            return Result.Fail(Reasons.InternalError);
        }

        /// <summary>
        /// Separate ground roads from each rift to the Hearthfire for an ordinary walker (no climbing): two roads are separate when no
        /// single 16 m plug blocks both, so 1 means one pass. 0 means the rift's walkers cannot reach the fire at all. For map checks.
        /// </summary>
        public int[] GroundRoutesPerRift(float plugMetres = 16f)
        {
            var r = new int[rifts.Count];
            for (int i = 0; i < rifts.Count; i++) r[i] = World.CountGroundRoutes(rifts[i].Pos, false, plugMetres);
            return r;
        }

        Result Run(Command command, bool apply)
        {
            var guided = GuidedRefuses(command);                                                // 12 Nov: the guided start takes only its step's command
            if (guided != null) return outcome == Outcome.Running ? RunCommand(command, false).Refused(guided) : Result.Fail(guided);   // the ghost still gets its fields
            var beltWalk = BeltWalkInstead(command, apply);                                     // 17 Nov, rules 27: a belt not all in range is walked along
            if (beltWalk != null) return beltWalk;
            var r = WalkInstead(command, apply, RunCommand(command, apply));   // 17 Nov, rules 25: out of range, he walks to it
            // 14 Nov (his hero hidden inside a building moved onto him): whoever of ours stands where a building just went steps out of it.
            if (apply && r.Ok && r.Reason != Reasons.WalkToBuild && (command is PlaceBuilding || command is MoveBuilding || command is MoveGroup) && World.Rules >= World.RulesRunOnIntoBelt) World.StepUnitsOut();
            return r;
        }

        Result RunCommand(Command command, bool apply)
        {
            command = Snap(command);
            // Any other hero command takes over from the stick.
            bool otherHeroCommand = command is HeroMove || command is HeroGather || command is HeroLoad || command is HeroUnload;
            if (apply && otherHeroCommand) steer = Vec2.Zero;
            if (apply && (otherHeroCommand || command is HeroSteer) && HeroSlot(out int heroOrdered)) World.OrderUnit(heroOrdered, 0, null); // his own order replaces an attack
            if (outcome != Outcome.Running) return Result.Fail(Reasons.RunOver);
            // By what the order is about: the things he builds, then the hero, the units and the game itself, then the admin orders.
            return RunBuildCommand(command, apply) ?? RunPlayCommand(command, apply) ?? RunAdmin(command, apply);
        }

        /// <summary>The orders about what he builds: place, remove, repair, upgrade, move, set up. Null: not one of them.</summary>
        Result RunBuildCommand(Command command, bool apply)
        {
            switch (command)
            {
                case PlaceBuilding c: return DoPlaceBuildingCommand(c, apply);
                case PlaceBelt c: return DoPlaceBelt(c, apply);
                case PlaceBeltPiece c: return DoPlaceBeltPiece(c, apply);
                case PlaceSplitter c: return DoPlaceSplitterCommand(c, apply);
                case PlaceWall c: return DoPlaceWall(c, apply);
                case PlaceTrap c: return DoPlaceTrap(c, apply);
                case PullLever c: return DoPullLever(c, apply);
                case LinkLever c: return DoLinkLever(c, apply);
                case UnlinkLever c: return DoUnlinkLever(c, apply);
                case FlipGate c: return DoFlipGate(c, apply);
                case SetFilter c: return DoSetFilter(c, apply);
                case Remove c: return DoRemove(c, apply);
                case UndoWallUpgrade c: return DoUndoWallUpgrade(c, apply);
                case CancelTakeDown c: return DoCancelTakeDown(c, apply);
                case RepairWall c: return DoRepairWall(c, apply);
                case RestoreWall c: return DoRestoreWall(c, apply);
                case MakeGate c: return DoMakeGate(c, apply);
                case GateToWall c: return DoGateToWall(c, apply);
                case RepairBuilding c: return DoRepairBuilding(c, apply);
                case RemoveBeltRun c: return DoRemoveBeltRun(c, apply);
                case SetTargetRule c: return DoSetTargetRule(c, apply);
                case SetPaused c: return DoSetPaused(c, apply);
                case SetUnloaderItem c: return DoSetUnloaderItem(c, apply);
                case SetRally c: return DoSetRally(c, apply);
                case UpgradeBuilding c: return DoUpgradeBuilding(c, apply);
                case ResetTowerCounters c: return DoResetTowerCounters(c, apply);
                case SetTowerAmmo c: return DoSetTowerAmmo(c, apply);
                case MoveBuilding c: return DoMoveBuilding(c, apply);
                case MoveGroup c: return DoMoveGroup(c, apply);
                case Rebuild c: return DoRebuild(c, apply);
                case RebuildAll c: return DoRebuildAll(c, apply);
                default: return null;
            }
        }

        /// <summary>The orders to the hero and the units, and about the game itself (research, the fire, the tutorial, the speed, the rules level). Null: not one of them.</summary>
        Result RunPlayCommand(Command command, bool apply)
        {
            switch (command)
            {
                case RulesUp _: return DoRulesUp(apply);
                case BeltRuleTwo _: return DoBeltRuleTwo(apply);
                case HeroMove c: return DoHeroMove(c, apply);
                case HeroGather c: return DoHeroGather(c, apply);
                case HeroLoad c: return DoHeroLoad(c, apply);
                case HeroUnload c: return DoHeroUnload(c, apply);
                case HeroSteer c: return DoSteer(c, apply);
                case HeroToggleWeapon _: return DoToggleWeapon(apply);
                case HeroCallUnits c: return DoCallUnits(c, apply);
                case CallUnits c: return DoGroupOrder(c.Ids, null, apply);
                case Research c: return DoResearch(c, apply);
                case MoveUnits c: return DoGroupOrder(c.Ids, c.Pos, apply);
                case AttackMove c: return DoGroupOrder(c.Ids, c.Pos, apply, attackMove: true);
                case AttackTarget c: return DoAttackTarget(c, apply);
                case TutorialButton c: return DoTutorialButton(c, apply);
                case SelectBuilding c: return DoSelectBuilding(c, apply);
                case SkipTutorial _:
                case StartRealGame _: return DoStartRealGame(apply);
                case GrowHearthfire _: return DoGrowHearthfire(apply);
                case RecallHero _: return DoRecallHero(apply);
                case SetFocus c: return DoSetFocus(c, apply);
                case DismissUnit c: return DoDismissUnit(c, apply);
                case HeroReleaseUnits _: return DoReleaseUnits(apply);
                case SetSpeed c: return DoSetSpeed(c, apply);
                default: return null;
            }
        }

        /// <summary>The PlaceBuilding order: checked when apply is false, done when it is true.</summary>
        Result DoPlaceBuildingCommand(PlaceBuilding c, bool apply)
        {
            int pk = Content.Tables.FindBuilding(c.Kind);
            bool merge = pk >= 0 && Content.Tables.Buildings[pk].Role == BuildingRole.Merge;
            var links = pk < 0 ? null : new List<PieceLink>(BeltLinksAt(pk, c.Pos, Rotation(c.Rotation), c.ByPlayer == true)); // worked out before it is laid, at the rotation asked, with the loose ends a player junction takes in
            int onBeltRotation = merge && World.CheckMergeOnBelt(pk, c.Pos, Rotation(c.Rotation), out int fits) == null ? fits : -1;
            var r = DoPlaceBuilding(c, apply);
            if (merge) { var m = r.Copy(); m.Links = links; m.Rotation = onBeltRotation; m.Turned = onBeltRotation >= 0 && onBeltRotation != Rotation(c.Rotation); m.Spliced = onBeltRotation >= 0; return m; }
            if (pk < 0) return r;
            if (apply && r.Ok) TutorialHeardBuilt(r.Id);
            int inReach = World.InReachAt(pk, c.Pos), needed = NodesNeeded(pk);   // counted whatever refused it (a blocked camp among trees still says its trees)
            Vec2 blockedBy = default;
            string warning = r.Warning ?? (!r.Ok ? null : Content.Tables.Buildings[pk].WorkRadius > 0 && !World.HasWayOut(pk, c.Pos) ? Reasons.BoxedIn
                : World.OutputBlocked(pk, c.Pos, Rotation(c.Rotation), out blockedBy) ? Reasons.OutputBlocked   // 13 Nov: its front flush against a building
                : needed > 0 && inReach < needed ? Reasons.FewTrees : null);
            var placed = r.Copy();                                                  // every field DoPlaceBuilding set (Missing, Pays, Replaced...) kept
            placed.Links = links; placed.Warning = warning; placed.InReach = inReach; placed.Needed = needed;   // the ghost's "7 trees in reach / 4 needed"
            if (!r.Ok && r.Reason == "blocked") placed.RefusedAt = World.BlockedAt;           // what stands in the way
            if (warning == Reasons.OutputBlocked) placed.RefusedAt = blockedBy;               // what its output faces
            if (!r.Ok && r.Reason.StartsWith("locked_")) placed.LockedItem = World.LockedItem;
            placed.Spliced = r.Replaced > 0;
            return placed;
        }

        /// <summary>The PlaceSplitter order: checked when apply is false, done when it is true.</summary>
        Result DoPlaceSplitterCommand(PlaceSplitter c, bool apply)
        {
            var links = new List<PieceLink>(ForkLinks(c.Pos)); // worked out before it is laid
            var r = DoPlaceSplitter(c, apply).Copy();
            r.Links = links;
            return r;
        }

        /// <summary>The RulesUp order: checked when apply is false, done when it is true.</summary>
        Result DoRulesUp(bool apply)
        {
            if (World.Rules >= World.RulesNow) return Result.Fail(Reasons.Already);
            if (apply)
            {
                bool toOneWood = World.Rules < World.RulesOneWood;
                World.Rules = World.RulesNow;
                World.MarkFlowDirty();   // 18 Nov: rules 46 changes the shooters' road
                if (toOneWood) ToOneWood();
            }
            return Result.Success;
        }

        /// <summary>The BeltRuleTwo order: checked when apply is false, done when it is true.</summary>
        Result DoBeltRuleTwo(bool apply)
        {
            if (!World.LegacyBeltJoins) return Result.Fail(Reasons.Already);
            if (apply) World.FreezeBeltJoins();
            return Result.Success;
        }

        /// <summary>The CancelTakeDown order: checked when apply is false, done when it is true.</summary>
        Result DoCancelTakeDown(CancelTakeDown c, bool apply)
        {
            if (!World.ComingDown(c.Id)) return Result.Fail(Reasons.NotComingDown);
            if (apply) World.CancelTakeDown(c.Id, events);
            return Result.Success;
        }

        /// <summary>The HeroSteer order: checked when apply is false, done when it is true.</summary>
        Result DoSteer(HeroSteer c, bool apply)
        {
            if (!HeroAlive) return Result.Success; // a no-op while he is dead
            if (!apply) return Result.Success;
            steer = c.Direction.LengthSq < 1e-4f ? Vec2.Zero : c.Direction.Normalized;
            if (steer.LengthSq > 0) task = HeroTask.None; // stops gathering, loading, unloading
            else StopWalking();
            return Result.Success;
        }

        /// <summary>The HeroToggleWeapon order: checked when apply is false, done when it is true.</summary>
        Result DoToggleWeapon(bool apply)
        {
            if (!HeroAlive) return Result.Fail(Reasons.HeroDead);
            if (apply) { weapon = weapon == Weapon.Bow ? Weapon.Sword : Weapon.Bow; ApplyWeapon(); }
            return Result.Success;
        }

        /// <summary>The StartRealGame order: checked when apply is false, done when it is true.</summary>
        Result DoStartRealGame(bool apply)
        {
            return DoTutorialEnd(apply);
        }

        /// <summary>The RecallHero order: checked when apply is false, done when it is true.</summary>
        Result DoRecallHero(bool apply)
        {
            if (heroRecallTicks > 0) return Result.Fail(Reasons.AlreadyRecalling);
            if (!apply) return Result.Success;
            if (heroRespawnTicks > 0) heroRespawnTicks = 1;                                   // dead: he respawns at the Hearthfire on the next tick
            else heroRecallTicks = 3 * SimTime.TicksPerSecond;
            return Result.Success;
        }

        /// <summary>The DismissUnit order: checked when apply is false, done when it is true.</summary>
        Result DoDismissUnit(DismissUnit c, bool apply)
        {
            var u = World.Units;
            var answers = new List<UnitAnswer>();
            int gone = 0;
            foreach (int id in c.Ids ?? new List<int>())
            {
                string why = !u.TryResolve(id, out int us) || u.hp[us] <= 0 || u.special[us] ? Reasons.NoTarget : null;
                answers.Add(new UnitAnswer { Id = id, Reason = why });
                if (why != null) continue;
                gone++;
                if (!apply) continue;
                events.Add((int)EventType.UnitDismissed, id, u.kind[us], 0, 0, new Vec2(u.x[us], u.y[us]));
                u.slots.Free(us);
            }
            var r = gone > 0 ? new Result(true, null) : Result.Fail(Reasons.NoTarget);
            r.PerUnit = answers;
            return r;
        }

        /// <summary>The HeroReleaseUnits order: checked when apply is false, done when it is true.</summary>
        Result DoReleaseUnits(bool apply)
        {
            if (apply)
            {
                var u = World.Units;
                for (int s = 0; s < u.High; s++)
                    if (u.IsAlive(s) && u.following[s]) { u.following[s] = false; u.orderX[s] = u.x[s]; u.orderY[s] = u.y[s]; }
            }
            return Result.Success;
        }

        /// <summary>The SetSpeed order: checked when apply is false, done when it is true.</summary>
        Result DoSetSpeed(SetSpeed c, bool apply)
        {
            if (c.Speed < 0 || c.Speed > 3) return Result.Fail(Reasons.BadShape);
            if (apply) speed = c.Speed;
            return Result.Success;
        }

        /// <summary>
        /// 18 Nov (Yassine: one chain of walls, each an upgrade of the last): UpgradeBuilding on a wall or gate piece makes it the next kind of
        /// its chain (the row's "upgradeTo": palisade, plank, stone, reinforced; gate, gate_plank, gate_stone...), for that kind's
        /// "upgradeCostPerTile" (a gate's "upgradeCost"), else its build price, at the same share of health. Refused: top_level, locked_N, busy,
        /// too_far, not_enough_*.
        /// </summary>
        Result DoUpgradeWall(int id, bool apply)
        {
            World.Walls.TryResolve(id, out int ws);
            ref Wall w = ref World.Walls.items[ws];
            var t = Content.Tables;
            int next = t.Walls[w.Kind].UpgradeTo;
            if (next < 0) return Result.Fail(Reasons.TopLevel);
            if (!LevelReached(t.Walls[next].Level)) return Result.Fail(Reasons.LockedAt(t.Walls[next].Level));
            if (World.OnSite(id)) return Result.Fail(Reasons.Busy);
            var mid = (w.From + w.To) * 0.5f;
            if (!InBuildCircle(mid)) return Result.Fail(FarWhy(mid));
            var price = t.Walls[next].UpgradeCost ?? World.WallCost(next, w.From, w.To, out _);
            string lack = World.MissingReason(price);
            if (lack != null) return new Result(false, lack) { Cost = PriceOf(price), Missing = World.MissingOf(price) };
            if (!apply) return new Result(true, null) { Cost = PriceOf(price), Pays = PaysFor(price) };
            int oldKind = w.Kind;
            World.Pay(price, 1f, id, mid);
            int wid = World.SwapWall(id, next);
            if (World.Walls.TryResolve(wid, out int made)) World.Walls.items[made].UpgradedFrom = oldKind;
            return Result.Made(wid);
        }

        /// <summary>
        /// 18 Nov, rules 40: builds a ruin up again as a whole piece of its kind where it lies, for the kind's ruin price ("ruinCostPerTile", a
        /// gate's "ruinCost"; else its build price). Refused: no_target, blocked (a wall stands on that edge), too_far, not_enough_*.
        /// </summary>
        Result DoRestoreWall(RestoreWall c, bool apply)
        {
            var r = World.RuinOf(c.Id);
            if (r == null) return Result.Fail(Reasons.NoTarget);
            var mid = (r.From + r.To) * 0.5f;
            string why = World.CheckRestore(r);
            if (why != null) return Result.Fail(why);
            if (!InBuildCircle(mid)) return Result.Fail(FarWhy(mid));
            var price = World.RuinCost(r.Kind);
            string lack = World.MissingReason(price);
            if (lack != null) return new Result(false, lack) { Cost = PriceOf(price), Missing = World.MissingOf(price) };
            if (!apply) return new Result(true, null) { Cost = PriceOf(price), Pays = PaysFor(price) };
            int kind = r.Kind, ruinId = r.Id;
            int wid = World.RestoreRuin(r);
            World.Pay(price, 1f, wid, mid);
            events.Add(CoreEvents.RuinRestored, wid, kind, ruinId, 0, mid);
            return Result.Made(wid);
        }

        /// <summary>
        /// The next step of a building's upgrade ladder (its row's "tiers"), paid from the pile; it keeps its place, turn, ammo, focus and
        /// belts. One code path for every step: a step that keeps the material (the tower's plank tier) is built by the hero, so it needs
        /// him in reach; a step that changes it (stone, iron) is ordered from anywhere and needs its fire level. A wall or gate piece takes
        /// the next kind of its own chain instead.
        /// </summary>
        Result DoUpgradeBuilding(UpgradeBuilding c, bool apply)
        {
            if (World.Walls.TryResolve(c.Id, out _)) return DoUpgradeWall(c.Id, apply);
            if (!World.Buildings.TryResolve(c.Id, out int us)) return Result.Fail("no_target");
            ref Building ub = ref World.Buildings.items[us];
            var uk = Content.Tables.Buildings[ub.Kind];
            if (ub.Kind == Content.HearthfireKind || uk.Tiers == null || uk.Tiers.Length == 0) return Result.Fail(Reasons.UnknownKind);
            if (ub.Wrecked) return Result.Fail("wrecked");
            if (World.OnSite(c.Id)) return Result.Fail(Reasons.Busy);
            var tier = World.NextTier(ub);
            if (tier == null) return Result.Fail(ub.Material == Materials.Stone ? "already_stone" : ub.Material == Materials.Iron ? Reasons.TopLevel : Reasons.TopTier);
            if (tier.UnlockLevel > 0 && !LevelReached(tier.UnlockLevel)) return Result.Fail(Reasons.LockedAt(tier.UnlockLevel));
            if (tier.Material == 0 && World.Rules >= World.RulesWalkToBuild && !InBuildCircle(ub.Pos)) return Result.Fail(FarWhy(ub.Pos));   // as a wall's repair: building is the hero's
            var price = tier.Cost;
            if (price != null)
            {
                string lack = World.MissingReason(price);
                if (lack != null) return new Result(false, lack == "not_enough_stone" ? "no_stone" : lack) { Cost = PriceOf(price), Missing = World.MissingOf(price) };
            }
            if (!apply) return new Result(true, null) { Cost = price != null ? PriceOf(price) : null, Pays = price != null ? PaysFor(price) : null };
            if (price != null) World.Pay(price, 1f, ub.Id, ub.Pos);
            TakeTier(ref ub, tier);
            if (tier.Material > 0) events.Add((int)EventType.BuildingUpgraded, ub.Id, ub.Kind, ub.Material, 0, ub.Pos);
            else events.Add((int)EventType.TowerUpgraded, ub.Id, ub.Kind, World.PlainTiers(ub, taken: true), 0, ub.Pos);
            return Result.Made(ub.Id);
        }

        /// <summary>
        /// The building stands one step higher on its ladder: its full health becomes the step's (so many, the health it lacks stays
        /// lacking; or so many times what it had, healed by the difference), and its material when the step changes it (stone does not
        /// burn: a fire on the wood goes out). Its rate, damage and reach follow from the step it stands at.
        /// </summary>
        void TakeTier(ref Building b, TowerTier tier)
        {
            World.SetTier(b.Id, World.TierCount(b.Id) + 1);
            if (tier.HpScale > 0) { float before = b.MaxHp; b.MaxHp = before * tier.HpScale; b.Hp += b.MaxHp - before; }
            else if (tier.Hp > 0) { float lacking = b.MaxHp - b.Hp; b.MaxHp = tier.Hp; b.Hp = Math.Max(1f, b.MaxHp - lacking); }
            if (tier.Material > 0) { b.Material = tier.Material; b.BurnLeft = 0; b.BurnDps = 0; }
        }

        Result DoMoveBuilding(MoveBuilding c, bool apply)
        {
            string why = World.CheckMove(c.Id, c.Pos, out int moveNode);
            if (why != null) return Result.Fail(why);
            if (World.OnSite(c.Id)) return Result.Fail(Reasons.Busy);
            if (!InBuildCircle(c.Pos)) return Result.Fail(FarWhy(c.Pos));
            if (!apply) return Result.Success;
            int rot = Rotation(c.Rotation);
            World.MoveBuilding(c.Id, c.Pos, rot, moveNode);
            World.Buildings.TryResolve(c.Id, out int mvs);
            events.Add((int)EventType.BuildingMoved, c.Id, World.Buildings.items[mvs].Kind, rot, 0, c.Pos);
            UpdateSight();
            return Result.Made(c.Id);
        }

        Result DoMoveGroup(MoveGroup c, bool apply)
        {
            var groupBuildings = new List<World.GroupPlace>(); var groupBelts = new List<World.GroupPlace>();   // locals: a field would be saved state
            string why = World.CheckMoveGroup(c.BuildingIds, c.BeltIds, c.Dx, c.Dy, c.Turns, c.BoxX, c.BoxY, c.BoxW, c.BoxH, groupBuildings, groupBelts);
            if (why != null) return Result.Fail(why);
            foreach (var g in groupBuildings)
            {
                if (World.OnSite(World.Buildings.items[g.Slot].Id)) return Result.Fail(Reasons.Busy);
                if (!InBuildCircle(g.Pos)) return Result.Fail(FarWhy(g.Pos));
            }
            foreach (var g in groupBelts) if (!InBuildCircle(g.Pos)) return Result.Fail(FarWhy(g.Pos));
            if (!apply) return Result.Success;
            World.MoveGroup(groupBuildings, groupBelts, c.Dx, c.Dy, c.Turns, c.BoxX, c.BoxY, c.BoxW, c.BoxH);
            foreach (var g in groupBuildings)
            {
                ref readonly var b = ref World.Buildings.items[g.Slot];
                events.Add((int)EventType.BuildingMoved, b.Id, b.Kind, b.Rotation, 0, b.Pos);
            }
            UpdateSight();
            return Result.Success;
        }

        Result DoRebuild(Rebuild c, bool apply)
        {
            string why = World.CheckRebuild(c.Id);
            if (why != null) return Result.Fail(why);
            World.Buildings.TryResolve(c.Id, out int rs);
            if (World.OnSite(c.Id)) return Result.Fail(Reasons.Busy);
            if (Content.Tables.Buildings[World.Buildings.items[rs].Kind].Retired && World.Rules >= World.RulesOneWood) return Result.Fail(Reasons.UnknownKind); // 15 Nov: a sawmill ruin is only taken down
            // Rebuilding a ruin on the spot costs half the building's price (rounded up). Every answer from here carries the price, too_far included.
            var cost = Content.Tables.Buildings[World.Buildings.items[rs].Kind].Cost;
            var price = PriceOf(cost, 0.5f);
            if (!InBuildCircle(World.Buildings.items[rs].Pos)) return new Result(false, FarWhy(World.Buildings.items[rs].Pos)) { Cost = price, Pays = PaysFor(cost, 0.5f) };
            why = World.MissingReason(cost, 0.5f);
            if (why != null) return new Result(false, why) { Cost = price, Missing = World.MissingOf(cost, 0.5f) };
            if (!apply) return new Result(true, null) { Cost = price, Pays = PaysFor(cost, 0.5f) };
            World.Pay(cost, 0.5f, c.Id, World.Buildings.items[rs].Pos);
            World.Rebuild(c.Id);
            events.Add((int)EventType.BuildingPlaced, c.Id, World.Buildings.items[rs].Kind, 1, 0, World.Buildings.items[rs].Pos);
            return Result.Made(c.Id);
        }

        /// <summary>
        /// Rebuilds every ruin of the selection in turn (9 Nov). Each answers as Rebuild would: null when rebuilt, else not_a_ruin, under_attack (an
        /// enemy on it), busy, too_far or not_enough_<item>. A check adds up the prices, so a ruin the pile could not pay after the ones before it says so.
        /// </summary>
        Result DoRebuildAll(RebuildAll c, bool apply)
        {
            var answers = new List<UnitAnswer>(c.Ids == null ? 0 : c.Ids.Count);
            int done = 0;
            var owed = new int[Content.Tables.Items.Count];
            if (c.Ids != null)
                foreach (int id in c.Ids)
                {
                    var r = DoRebuild(new Rebuild(id), apply);
                    string why = r.Ok ? null : r.Reason;
                    if (why == null && !apply)
                    {
                        // Not applied: add this one's price to the ones before it and see whether the pile still covers them all.
                        World.Buildings.TryResolve(id, out int rs);
                        var cost = Content.Tables.Buildings[World.Buildings.items[rs].Kind].Cost;
                        why = World.MissingReasonAfter(cost, 0.5f, owed);
                    }
                    answers.Add(new UnitAnswer { Id = id, Reason = why });
                    if (why == null) done++;
                }
            var result = done > 0 ? new Result(true, null) : Result.Fail(answers.Count > 0 ? answers[0].Reason : Reasons.NoTarget);
            result.PerUnit = answers;
            return result;
        }

        Result DoGrowHearthfire(bool apply)
        {
            if (CoreHasBills) return GrowByBill(apply);
            int need = WoodToNextLevel;
            if (need <= 0) return Result.Fail(Reasons.MaxLevel);
            if (Content.Wood < 0 || !World.WoodCovers(need)) return Result.Fail("not_enough_wood"); // planks stand in for wood
            if (!apply) return Result.Success;
            World.PayWood(need, hearthfireId, Map.Hearthfire);
            hearthfireLevel++;
            ApplyHearthfireLevel(silent: false);
            State.Refresh();
            return Result.Success;
        }

        /// <summary>
        /// 12 Nov (Yassine: "how many we need to have them repop"): nodes in reach that keep this extractor working for ever, its cut rate over one
        /// node's regrowth now (season and tech in World.RegrowMultiplier): a camp takes 1 wood every 2 s, a tree grows 0.125 a second, so 4. 0 when
        /// it works no circle or nothing it cuts grows back now.
        /// </summary>
        int NodesNeeded(int kind)
        {
            var k = Content.Tables.Buildings[kind];
            if (k.WorkRadius <= 0 || k.NodeKinds == null) return 0;
            int best = 0;
            foreach (int nk in k.NodeKinds)
            {
                string name = Content.Tables.NodeKinds[nk];
                if (!Content.NodeRegrow.TryGetValue(name, out var rg) || rg.perSecond <= 0) continue;
                float grow = rg.perSecond * World.RegrowMultiplier;
                if (grow <= 0) continue;
                float seconds = Content.NodeSeconds.TryGetValue(name, out float sec) && sec > 0 ? sec : k.SecondsPerItem;
                best = Math.Max(best, (int)Math.Ceiling(1f / Math.Max(0.01f, seconds) / grow - 0.001f));
            }
            return best;
        }

        /// <summary>17 Nov: the new price, less what the old one gives back, is in the pile.</summary>
        bool SwapAffordable(Cost oldCost, Cost newCost, out string lack)
        {
            lack = null;
            for (int i = 0; i < newCost.Items.Length; i++)
            {
                int item = newCost.Items[i];
                float back = 0;
                for (int j = 0; j < oldCost.Items.Length; j++) if (oldCost.Items[j] == item) back += oldCost.Counts[j];
                if (World.PileOf(item) + back < newCost.Counts[i]) { lack = "not_enough_" + Content.Tables.Items[item]; return false; }
            }
            return true;
        }
    }
}
