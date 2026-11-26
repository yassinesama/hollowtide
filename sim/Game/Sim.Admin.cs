using System;
using Hollowtide.Core;
using System.Collections.Generic;

namespace Hollowtide.Game
{
    // The admin panel's commands. Real commands, recorded and replayed like any other, so a run with admin clicks stays deterministic.
    public sealed partial class Sim
    {
        /// <summary>14 Nov evening (performance tracked in every build): the step's parts, as World.PhaseNames runs them, shortened.</summary>
        public static readonly string[] StepPartNames = { "roads", "belts", "towers", "units", "enemies", "crowd", "projectiles", "relink" };
        readonly float[] partSum = new float[8], partWorst = new float[8];
        readonly (string name, float sumMs, float worstMs, int count)[] parts = new (string, float, float, int)[8];

        /// <summary>
        /// Each part of the sim step since the last call: milliseconds summed, the worst single tick, and the ticks counted; then starts again.
        /// Timed always, out of the hash and the state.
        /// </summary>
        public IReadOnlyList<(string name, float sumMs, float worstMs, int count)> TakeStepParts()
        {
            int n = World.TakeStepParts(partSum, partWorst);
            for (int i = 0; i < 8; i++) parts[i] = (StepPartNames[i], partSum[i], partWorst[i], n);
            return parts;
        }

        /// <summary>The belt link rebuilds since the last call: how many, milliseconds summed, the worst; then starts again.</summary>
        public (int count, float sumMs, float worstMs) TakeRelinks() => World.TakeRelinks();

        bool heroGodMode;
        byte[] fogBeforeReveal;

        /// <summary>The centre of the nearest cell to p a walker can stand on (no rock, water, tree or building), searched up to 16 cells out; NaN if none.</summary>
        /// <summary>Is there something standing with this id that can be hit (DebugHit, DebugKill)?</summary>
        bool HasHealth(int id)
        {
            var w = World;
            switch (Ids.Kind(id))
            {
                case Ids.KindEnemy: return w.Enemies.TryResolve(id, out int e) && w.Enemies.Hp[e] > 0;
                case Ids.KindUnit: return w.Units.TryResolve(id, out int u) && w.Units.Hp[u] > 0;
                case Ids.KindBuilding: return w.Buildings.TryResolve(id, out int b) && !w.Buildings.Items[b].Wrecked;
                case Ids.KindWall: return w.Walls.TryResolve(id, out _);
                case Ids.KindBelt: return w.BeltPieces.TryResolve(id, out _);
                case Ids.KindSplitter: return w.Splitters.TryResolve(id, out _);
            }
            return false;
        }

        Vec2 NearestOpenGround(Vec2 p)
        {
            var g = World.Grid;
            int c0 = g.CellOf(p), cx = c0 % g.Width, cy = c0 / g.Width;
            if (!g.Solid(c0, World.LakesFrozen) && g.blocker[c0] == 0) return p;
            for (int r = 1; r <= 16; r++)
            {
                int best = -1; float bestD = float.MaxValue;
                for (int y = cy - r; y <= cy + r; y++)
                    for (int x = cx - r; x <= cx + r; x++)
                    {
                        if (Math.Max(Math.Abs(x - cx), Math.Abs(y - cy)) != r || x < 0 || y < 0 || x >= g.Width || y >= g.Height) continue;
                        int c = y * g.Width + x;
                        if (g.Solid(c, World.LakesFrozen) || g.blocker[c] != 0 || !g.Joined(c0, c)) continue; // 11 Nov night: on the floor asked for
                        float d = Vec2.DistSq(g.CellCentre(c), p);
                        if (d < bestD) { bestD = d; best = c; }
                    }
                if (best >= 0) return g.CellCentre(best);
            }
            return new Vec2(float.NaN, float.NaN);
        }

        Result RunAdmin(Command command, bool apply)
        {
            switch (command)
            {
                case DebugSpawnEnemy c: return DoSpawnEnemy(c, apply);
                case DebugSpawnEnemyAt c: return DoSpawnEnemyAt(c, apply);
                case DebugFeed c: return DoFeed(c, apply);
                case DebugSpawnUnit c: return DoSpawnUnit(c, apply);
                case DebugSetCoreLevel c: return DoSetCoreLevel(c, apply);
                case DebugGive c: return DoGive(c, apply);
                case DebugFillStore c: return DoFillStore(c, apply);
                case DebugSetPhase c: return DoSetPhase(c, apply);
                case DebugSetSeason c: return DoSetSeason(c, apply);
                case EndlessPile c: return DoEndlessPile(c, apply);
                case DebugSkipNight _: return DoSkipNight(apply);
                case DebugFireImmortal c: return DoFireImmortal(c, apply);
                case DebugRevealAll c: return DoRevealAll(c, apply);
                case DebugKillAllEnemies _: return DoKillAllEnemies(apply);
                case DebugHit c: return DoHit(c, apply);
                case DebugTutorialStep c: return DoTutorialStep(c, apply);
                case DebugKill c: return DoKill(c, apply);
                case DebugBurnUnit c: return DoBurnUnit(c, apply);
                case DebugHeroGodMode c: return DoHeroGodMode(c, apply);
                case DebugKeepHoppers c: return DoKeepHoppers(c, apply);
                case DebugHeroGuard c: return DoHeroGuard(c, apply);
                case DebugFillHoppers _: return DoFillHoppers(apply);
                case DebugSetNextNight c: return SetNextNight(c.Enemy, c.Count, apply);
                case NightTrials c: return DoNightTrials(c, apply);
                case RetryNight c: return DoRetryNight(c, apply);
                case GotoNight c: return DoGotoNight(c, apply);
                case SetNightWave c: return DoSetNightWave(c, apply);
                case DebugWaveMultiplier c: return DoWaveMultiplier(c, apply);
                case DebugBuildRadius c: return DoBuildRadius(c, apply);
                case DebugSetSpawnBatch c: return DoSetSpawnBatch(c, apply);
                case DebugSetSpawnRate c: return DoSetSpawnRate(c, apply);
                default:
                    return Result.Fail(Reasons.UnknownKind);
            }
        }

        /// <summary>The DebugSpawnEnemy order: checked when apply is false, done when it is true.</summary>
        Result DoSpawnEnemy(DebugSpawnEnemy c, bool apply)
        {
            var t = Content.Tables;
            int k = t.FindEnemy(c.Kind);
            if (k < 0) return Result.Fail(Reasons.UnknownKind);
            if (c.Count < 1) return Result.Fail(Reasons.BadShape);
            if (c.RiftIndex < -1 || c.RiftIndex >= rifts.Count) return Result.Fail(Reasons.NoTarget);
            if (c.RiftIndex >= 0 && !rifts[c.RiftIndex].Open) return Result.Fail(Reasons.NoTarget);
            if (!apply) return Result.Success;
            for (int i = 0; i < rifts.Count; i++)
            {
                if (!rifts[i].Open || (c.RiftIndex >= 0 && c.RiftIndex != i)) continue;
                World.AddSpawnJob(rifts[i].Pos, k, c.Count, 0, -(i + 1), RiftFacing(i)); // negative tag: spared by daylight, so admin spawns work by day
            }
            return Result.Success;
        }

        /// <summary>The DebugSpawnEnemyAt order: checked when apply is false, done when it is true.</summary>
        Result DoSpawnEnemyAt(DebugSpawnEnemyAt c, bool apply)
        {
            var t = Content.Tables;
            int k = t.FindEnemy(c.Kind);
            if (k < 0) return Result.Fail(Reasons.UnknownKind);
            if (c.Count < 1 || !(c.Hp01 > 0f && c.Hp01 <= 1f)) return Result.Fail(Reasons.BadShape);
            if (!World.Grid.InMap(c.Pos)) return Result.Fail(Reasons.Blocked);
            bool flies = t.Enemies[k].Flies;
            int made = 0;
            for (int i = 0; i < c.Count; i++)
            {
                float a = i * 2.3999632f, r = i == 0 ? 0 : 0.8f + 0.3f * (i / 6);
                var want = c.Pos + new Vec2(DetMath.Cos(a) * r, DetMath.Sin(a) * r);
                if (!World.Grid.InMap(want)) want = c.Pos;
                var p = flies ? want : NearestOpenGround(want);
                if (float.IsNaN(p.x)) continue;                               // no open ground near
                if (!apply) return Result.Success;
                int id = World.SpawnEnemy(k, p, -1);                          // negative tag: spared by daylight
                if (id == 0 || !World.Enemies.TryResolve(id, out int es)) continue;
                World.Enemies.hp[es] = World.Enemies.maxHp[es] * c.Hp01;
                events.Add(CoreEvents.EnemySpawned, id, k, 0, 0f, p);
                made++;
            }
            if (!apply) return Result.Fail(Reasons.Blocked);
            return made > 0 ? new Result(true, null, null, made) : Result.Fail("full");
        }

        /// <summary>The DebugFeed order: checked when apply is false, done when it is true.</summary>
        Result DoFeed(DebugFeed c, bool apply)
        {
            var t = Content.Tables;
            int k = t.FindBuilding(c.Kind), it = t.Items.Find(c.Item);
            if (k < 0 || it < 0) return Result.Fail(Reasons.UnknownKind);
            var feed = t.Buildings[k].FeedByItem?[it];
            if (feed == null) return Result.Fail(Reasons.UnknownKind);
            if (!apply) return Result.Success;
            int fed = 0;
            var bs = World.Buildings;
            for (int s = 0; s < bs.High; s++)
            {
                if (!bs.IsAlive(s)) continue;
                ref Building b = ref bs.items[s];
                if (b.Kind != k || b.StockTotal <= 0) continue;
                int room = feed.StoreMax > 0 ? Math.Max(0, (World.StoreOf(b, t.Buildings[k], it) - b.Shots[it]) / Math.Max(1, feed.ShotsPerItem)) - b.Stock[it] : int.MaxValue; // what does not fit stays where it was
                for (int i = 0; i < b.Stock.Length && room > 0; i++)
                {
                    if (i == it) continue;
                    int move = Math.Min(room, c.Mix ? b.Stock[i] / 2 : b.Stock[i]);
                    b.Stock[i] -= move; b.Stock[it] += move; room -= move;
                }
                fed++;
            }
            return new Result(true, null, null, fed);
        }

        /// <summary>The DebugSpawnUnit order: checked when apply is false, done when it is true.</summary>
        Result DoSpawnUnit(DebugSpawnUnit c, bool apply)
        {
            var t = Content.Tables;
            int k = t.FindUnit(c.Kind);
            if (k < 0 || k == Content.HeroUnitKind) return Result.Fail(Reasons.UnknownKind);
            if (c.Count < 1) return Result.Fail(Reasons.BadShape);
            if (!World.Grid.InMap(c.Pos)) return Result.Fail(Reasons.Blocked);
            if (!apply) return Result.Success;
            int made = 0;
            for (int i = 0; i < c.Count; i++)
            {
                float a = i * 2.3999632f, r = i == 0 ? 0 : 0.8f + 0.3f * (i / 6);
                var p = c.Pos + new Vec2(DetMath.Cos(a) * r, DetMath.Sin(a) * r);
                if (World.SpawnUnit(k, p, p) != 0) made++;
            }
            return made > 0 ? Result.Success : Result.Fail("full");
        }

        /// <summary>The DebugSetCoreLevel order: checked when apply is false, done when it is true.</summary>
        Result DoSetCoreLevel(DebugSetCoreLevel c, bool apply)
        {
            if (apply) { SetCoreLevel(c.Level); State.Refresh(); }
            return Result.Success;
        }

        /// <summary>The DebugGive order: checked when apply is false, done when it is true.</summary>
        Result DoGive(DebugGive c, bool apply)
        {
            var t = Content.Tables;
            int item = t.Items.Find(c.Item);
            if (item < 0) return Result.Fail(Reasons.UnknownKind);
            if (apply) World.AddToPile(item, Math.Max(-World.PileOf(item), c.Count));
            return Result.Success;
        }

        /// <summary>The DebugFillStore order: checked when apply is false, done when it is true.</summary>
        Result DoFillStore(DebugFillStore c, bool apply)
        {
            int item = Content.Tables.Items.Find(c.Item);
            if (item < 0 || c.Count <= 0) return Result.Fail(Reasons.UnknownKind);
            if (!World.Buildings.TryResolve(c.Id, out int s)) return Result.Fail(Reasons.NoTarget);
            ref Building b = ref World.Buildings.items[s];
            if (b.Wrecked) return Result.Fail(Reasons.NoTarget);   // FTT-167: a ruin takes no stock, as an order to a ruin
            var k = Content.Tables.Buildings[b.Kind];
            if (!World.OwnStore(k)) return Result.Fail(Reasons.NotAStorehouse);
            if (!World.StoreTakesKind(b, item)) return Result.Fail(Reasons.WrongItem);
            if (b.StockTotal + c.Count > World.StoreMaxOf(b, k)) return Result.Fail(Reasons.TargetFull);
            if (apply) World.StoreMove(ref b, item, c.Count);
            return Result.Made(c.Id);
        }

        /// <summary>The DebugSetPhase order: checked when apply is false, done when it is true.</summary>
        Result DoSetPhase(DebugSetPhase c, bool apply)
        {
            if (!Enum.TryParse(c.Phase, true, out Phase p)) return Result.Fail(Reasons.UnknownKind);
            if (!apply) return Result.Success;
            var was = phase;
            SetPhase(p);
            if (p == Phase.Day && gatheredNight != day) activeRift = -1;   // a pick made at dawn for the gathered wave stays
            nightHeld = false;
            if (p == Phase.Dusk || (p == Phase.Night && was != Phase.Dusk)) { ChooseRift(); if (gatheredNight == day) AnnounceRift(); } // as a real dusk: tonight's rift and RiftChosen
            if (p == Phase.Dusk) PreviewWaves();
            if (p == Phase.Night) StartNight();
            State.Refresh();
            return Result.Success;
        }

        /// <summary>The DebugSetSeason order: checked when apply is false, done when it is true.</summary>
        Result DoSetSeason(DebugSetSeason c, bool apply)
        {
            int found = -1;
            for (int i = 0; i < Content.Calendar.Seasons.Count; i++)
                if (string.Equals(Content.Calendar.Seasons[i].Name, c.Season, StringComparison.OrdinalIgnoreCase)) found = i;
            if (found < 0) return Result.Fail(Reasons.UnknownKind);
            if (!apply) return Result.Success;
            if (found != seasonIndex) { seasonIndex = found; ApplySeason(silent: false); }
            State.Refresh();
            return Result.Success;
        }

        /// <summary>The EndlessPile order: checked when apply is false, done when it is true.</summary>
        Result DoEndlessPile(EndlessPile c, bool apply)
        {
            if (apply) World.EndlessPile = c.On;
            return Result.Success;
        }

        /// <summary>The DebugSkipNight order: checked when apply is false, done when it is true.</summary>
        Result DoSkipNight(bool apply)
        {
            if (!apply) return Result.Success;
            World.ClearSpawnJobs();
            KillEnemies(includeGuards: false);
            if (phase != Phase.Night) SetPhase(Phase.Night);
            EndNight();
            State.Refresh();
            return Result.Success;
        }

        /// <summary>The DebugFireImmortal order: checked when apply is false, done when it is true.</summary>
        Result DoFireImmortal(DebugFireImmortal c, bool apply)
        {
            if (apply) fireImmortal = c.On;
            return Result.Success;
        }

        /// <summary>The DebugRevealAll order: checked when apply is false, done when it is true.</summary>
        Result DoRevealAll(DebugRevealAll c, bool apply)
        {
            if (!apply) return Result.Success;
            if (c.On && fogBeforeReveal == null)
            {
                fogBeforeReveal = (byte[])World.Fog.revealed.Clone();
                World.Fog.SetAllInSight(true);
                World.Options.PlaceOnlyInRevealed = false;
            }
            else if (!c.On && fogBeforeReveal != null)
            {
                // Put back what had been seen, plus anything seen since through the usual eyes.
                World.Fog.Restore(fogBeforeReveal);
                fogBeforeReveal = null;
                UpdateSight();
                World.Options.PlaceOnlyInRevealed = !options.IgnoreFog;
            }
            return Result.Success;
        }

        /// <summary>The DebugKillAllEnemies order: checked when apply is false, done when it is true.</summary>
        Result DoKillAllEnemies(bool apply)
        {
            if (apply) KillEnemies(includeGuards: false);
            return Result.Success;
        }

        /// <summary>The DebugHit order: checked when apply is false, done when it is true.</summary>
        Result DoHit(DebugHit c, bool apply)
        {
            if (!(c.Amount > 0)) return Result.Fail(Reasons.BadShape);
            if (!apply) return HasHealth(c.Id) ? Result.Success : Result.Fail(Reasons.NoTarget);
            return World.ForceHit(c.Id, c.Amount, false, events) ? Result.Success : Result.Fail(Reasons.NoTarget);
        }

        /// <summary>The DebugTutorialStep order: checked when apply is false, done when it is true.</summary>
        Result DoTutorialStep(DebugTutorialStep c, bool apply)
        {
            // 19 Nov night (world: check one step without playing the guided game through): jump to the step with this id.
            if (tutorial == null || tutFinished) return Result.Fail(Reasons.NoTarget);
            int at = tutorial.Steps.FindIndex(x => x.Id == c.Step);
            if (at < 0) return Result.Fail(Reasons.NoTarget);
            if (!apply) return Result.Success;
            JumpToStep(at);
            return Result.Success;
        }

        /// <summary>The DebugKill order: checked when apply is false, done when it is true.</summary>
        Result DoKill(DebugKill c, bool apply)
        {
            if (!apply) return HasHealth(c.Id) ? Result.Success : Result.Fail(Reasons.NoTarget);
            return World.ForceHit(c.Id, 0, true, events) ? Result.Success : Result.Fail(Reasons.NoTarget);
        }

        /// <summary>The DebugBurnUnit order: checked when apply is false, done when it is true.</summary>
        Result DoBurnUnit(DebugBurnUnit c, bool apply)
        {
            if (!(c.Seconds > 0) || c.DamagePerSecond < 0) return Result.Fail(Reasons.BadShape);
            var u = World.Units;
            if (Ids.Kind(c.Id) != Ids.KindUnit || !u.TryResolve(c.Id, out int us)) return Result.Fail(Reasons.NoTarget);
            if (!apply) return Result.Success;
            if (u.burnLeft[us] <= 0) events.Add(CoreEvents.CaughtFire, c.Id, 3, 0, c.Seconds, new Vec2(u.x[us], u.y[us]));
            u.burnLeft[us] = Math.Max(u.burnLeft[us], c.Seconds);
            u.burnDps[us] = Math.Max(u.burnDps[us], c.DamagePerSecond);
            return Result.Success;
        }

        /// <summary>The DebugHeroGodMode order: checked when apply is false, done when it is true.</summary>
        Result DoHeroGodMode(DebugHeroGodMode c, bool apply)
        {
            if (!apply) return Result.Success;
            heroGodMode = c.On;
            if (HeroSlot(out int hs)) { World.Units.invulnerable[hs] = c.On; if (c.On) World.Units.hp[hs] = World.Units.maxHp[hs]; }
            return Result.Success;
        }

        /// <summary>The DebugFillHoppers order: checked when apply is false, done when it is true.</summary>
        Result DoFillHoppers(bool apply)
        {
            if (!apply) return Result.Success;
            EachTower((ref Building bd, BuildingKind k) =>
            {
                int feed = -1;
                for (int i = 0; i < k.FeedByItem.Length && feed < 0; i++) if (k.FeedByItem[i] != null) feed = i;
                if (feed < 0) return;
                int room = k.HopperMax - bd.StockTotal;
                if (room <= 0) return;
                bd.Stock[feed] += room;
                bd.StockTotal += room;
                bd.Ammo = feed;
            });
            return Result.Success;
        }

        /// <summary>The DebugWaveMultiplier order: checked when apply is false, done when it is true.</summary>
        Result DoWaveMultiplier(DebugWaveMultiplier c, bool apply)
        {
            if (c.Multiplier < 0 || c.Multiplier > 10 || float.IsNaN(c.Multiplier)) return Result.Fail(Reasons.BadShape);
            if (!apply) return Result.Success;
            waveMultiplier = c.Multiplier;
            if (phase == Phase.Dusk) PreviewWaves(); // the shown wave follows the slider
            return Result.Success;
        }

        /// <summary>The DebugBuildRadius order: checked when apply is false, done when it is true.</summary>
        Result DoBuildRadius(DebugBuildRadius c, bool apply)
        {
            if (c.Tiles < 0 || c.Tiles > 200 || float.IsNaN(c.Tiles)) return Result.Fail(Reasons.BadShape);
            if (apply) buildRadius = c.Tiles * GameContent.TileSize;
            return Result.Success;
        }

        /// <summary>The DebugSetSpawnBatch order: checked when apply is false, done when it is true.</summary>
        Result DoSetSpawnBatch(DebugSetSpawnBatch c, bool apply)
        {
            if (c.Seconds < 1 || c.Seconds > 60 || float.IsNaN(c.Seconds)) return Result.Fail(Reasons.BadShape);
            if (apply) batchSeconds = c.Seconds;
            return Result.Success;
        }

        /// <summary>The DebugSetSpawnRate order: checked when apply is false, done when it is true.</summary>
        Result DoSetSpawnRate(DebugSetSpawnRate c, bool apply)
        {
            var t = Content.Tables;
            int k = t.FindEnemy(c.Kind);
            if (k < 0) return Result.Fail(Reasons.UnknownKind);
            if (c.PerMinute < 0 || c.PerMinute > 120 || float.IsNaN(c.PerMinute)) return Result.Fail(Reasons.BadShape);
            if (!apply) return Result.Success;
            spawnRates[k] = c.PerMinute;
            return Result.Success;
        }

        /// <summary>Kills every enemy now (they die in the next tick's sweep, with the usual Died event). Rift guards only when asked.</summary>
        void KillEnemies(bool includeGuards)
        {
            var e = World.Enemies;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s)) continue;
                if (!includeGuards && e.kind[s] == Content.RiftGuardKind) continue;
                e.hp[s] = 0;
            }
        }
    }
}
