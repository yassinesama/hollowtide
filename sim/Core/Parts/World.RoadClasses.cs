#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    public sealed partial class World
    {
        /// <summary>
        /// One field per "break class": enemy kinds that need the same time per hit point (relative to their walking speed) share a field.
        /// Flow above is the field of the first class, kept for tools and tests.
        /// </summary>
        readonly List<FlowField> classFields = new List<FlowField>();
        readonly List<float> classCostPerHp = new List<float>();
        readonly List<bool> classSeeksWeakSpot = new List<bool>();
        /// <summary>17 Nov: the class of a kind that charges walls (the ox); from rules 29 its road weighs walls, so it charges only what its road crosses.</summary>
        [SaveAdded(11)] readonly List<bool> classCharger = new List<bool>();
        /// <summary>A kind whose road weighs walls in its own class: a charger (rules 29), and from rules 33 a walker that shoots (it walks round by a hole rather than shoot a line).</summary>
        static bool Charger(EnemyKind k) => (k.ChargeWithin > 0 && k.ChargeDamage > 0) || Shooter(k);
        bool ShooterClass(int i)
        {
            if (kindClass == null) return false;
            for (int k = 0; k < kindClass.Length && k < Tables.Enemies.Count; k++) if (kindClass[k] == i && Shooter(Tables.Enemies[k])) return true;
            return false;
        }
        int[] kindClass;

        /// <summary>19 Nov night, rules 63: how long a way round a piling kind takes rather than break a wall, in tiles.</summary>
        public const int PilerDetourTiles = 30;

        /// <summary>19 Nov night, rules 63: this road class holds a kind that piles at walls (the runner).</summary>
        bool PilerClass(int i)
        {
            if (kindClass == null) return false;
            for (int k = 0; k < kindClass.Length && k < Tables.Enemies.Count; k++) if (kindClass[k] == i && Tables.Enemies[k].PileClimbs) return true;
            return false;
        }

        /// <summary>Counts up each time the fields are rebuilt, so a road drawn from them is redone only then.</summary>
        public int FlowVersion { get; private set; }

        /// <summary>
        /// 11 Nov night (option B): while the lakes are frozen every walker counts the time to break a wall, so an open way over the ice beats breaking
        /// one; the rest of the year walls are free on the road and only seeksWeakSpot kinds weigh them. The one place to change it (true: always).
        /// </summary>
        bool WalkersWeighWalls => lakesFrozen || WeighWallsAlways;

        /// <summary>12 Nov, tests only for now (game design is confirming with Yassine): every walker goes round walls first all year, breaks one second.</summary>
        internal bool WeighWallsAlways { get => weighWallsAlways; set { if (weighWallsAlways != value) { weighWallsAlways = value; flowDirty = true; } } }
        bool weighWallsAlways;

        void RefreshFlow()
        {
            flowDirty = false;
            if (goalSlot < 0) return;
            FlowVersion++;
            if (LandingCell == -2) FindLandingCell();
            // 12 Nov: a change no longer rebuilds every road at once. Each class is marked stale and StepRoads builds one a tick (the shared road
            // first, then classes with an enemy on the map, in class order); until then enemies keep the road they had. A class never built yet
            // is built when first asked for.
            if (classDirty.Length != classFields.Count) { classDirty = new bool[classFields.Count]; classBuilt = new bool[classFields.Count]; }
            for (int i = 0; i < classDirty.Length; i++) classDirty[i] = true;
        }

        bool[] classBuilt = new bool[0];

        /// <summary>One stale road a tick: the shared one first, then the lowest class with an enemy on the map. Deterministic.</summary>
        void StepRoads()
        {
            if (classDirty.Length == 0) return;
            if (classDirty[0]) { BuildClass(0); return; }
            int best = int.MaxValue;
            for (int s = 0; s < Enemies.High; s++)
                if (Enemies.IsAlive(s)) { int c = kindClass[Enemies.kind[s]]; if (c >= 0 && c < best && classDirty[c]) best = c; }
            if (best != int.MaxValue) BuildClass(best);
        }

        bool[] classDirty = new bool[0];

        /// <summary>18 Nov, rules 46: how much dearer a wall that does not burn is on a shooter's road: dear enough that any way round wins.</summary>
        public const float ShooterFireproofScale = 100f;
        [NotSaved] Func<int, float> shooterWallScale;
        float ShooterWallScale(int wallId) => Walls.TryResolve(wallId, out int ws) && !Tables.Walls[Walls.items[ws].Kind].Burns ? ShooterFireproofScale : 1f;

        /// <summary>Builds this class's road now if it is stale (and the point walkers' road a wide class falls back on).</summary>
        void BuildClass(int i)
        {
            if (i < 0 || i >= classDirty.Length || !classDirty[i]) return;
            classDirty[i] = false;
            classBuilt[i] = true;
            if (goalSlot < 0) return;
            var f = classFields[i];
            if (f.Fallback != null) BuildClass(classFields.IndexOf(f.Fallback));
            ref readonly Building g = ref Buildings.items[goalSlot];
            f.CostPerHp = i == ghostClass ? 0f : Tables.BlockerCostPerHp >= 0 ? Tables.BlockerCostPerHp : classCostPerHp[i];
            bool shooters = ShooterClass(i);   // 18 Nov, rules 33 (his abbey run 00:59): archers' road crossed a wooden line a metre from its open end
            // 19 Nov night, rules 63 (his 02:05 run: runners heaped on a short wall with open ground at both ends): a class with piling kinds
            // weighs walls too, so they take a way round when there is one and pile only where there is none.
            bool pilers = Rules >= RulesPilersGoRound && PilerClass(i);
            f.WallCostPerHp = classSeeksWeakSpot[i] || WalkersWeighWalls || (classCharger[i] && !shooters && Rules >= RulesOxRoute) || (shooters && Rules >= RulesShooterPath) || pilers ? f.CostPerHp : Rules >= RulesOwnWay ? WallFlat : 0f;
            f.WallMinCost = pilers ? PilerDetourTiles * FlowField.StraightCost : 0; f.WallAddCost = Rules >= RulesOwnWay ? OpenWayFirst : 0; f.WideWalls = Rules >= RulesOwnWay;   // rules 117: any open way first
            // 18 Nov, rules 46 (Yassine via design, his abbey run 23:06: archers shooting stone and Ironbound all night): a shooter's road goes
            // round any wall its arrows cannot burn whenever there is a way round; only with none does it cross one (and shoot it, WallOnRoad).
            if (shooterWallScale == null) shooterWallScale = ShooterWallScale;
            f.WallScale = shooters && Rules >= RulesArcherBurnOnly ? shooterWallScale : null;
            long t = Profile ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            if (f.Swim == 2 && LandingCell >= 0)
            {
                var lc = Grid.CellCentre(LandingCell);
                float h = Grid.CellSize * 0.5f;
                f.Build(new Vec2(lc.x - h, lc.y - h), new Vec2(lc.x + h, lc.y + h), 0, lakesFrozen);
            }
            else f.Build(FootMin(g), FootMax(g), g.Id, lakesFrozen);
            if (Profile) { if (ClassTime.Length != classFields.Count) ClassTime = new long[classFields.Count]; ClassTime[i] += System.Diagnostics.Stopwatch.GetTimestamp() - t; ClassBuilds++; }
        }

        /// <summary>Tools: how many class roads were built in all (Profile).</summary>
        public int ClassBuilds;

        /// <summary>Tools: the time spent building each class's road (Profile), and that class's wide radius in cells.</summary>
        public long[] ClassTime = new long[0];
        public float ClassClearRadius(int i) => classFields[i].ClearRadius;
        public int ClassCount => classFields.Count;

        /// <summary>
        /// Where a swim only kind comes ashore (the mire eel, 8 Nov: it lands at the shore nearest the goal): the water tile with land beside it nearest the
        /// core. -1 on a map without water. Worked out once, when the map is laid (water never moves).
        /// </summary>
        public int LandingCell { get; private set; } = -2; // -2: not worked out yet

        void FindLandingCell()
        {
            LandingCell = -1;
            float best = float.MaxValue;
            var goal = GoalPos;
            for (int c = 0; c < Grid.CellCount; c++)
            {
                byte t = Grid.terrain[c];
                if (t != Grid.Water && t != Grid.FreezingWater) continue;
                bool shore = false;
                for (int d = 0; d < 4 && !shore; d++)
                {
                    int n = Neighbour(c, d);
                    if (n >= 0 && Grid.terrain[n] == Grid.Ground && !Grid.Solid(n, false)) shore = true;
                }
                if (!shore) continue;
                float d2 = Vec2.DistSq(Grid.CellCentre(c), goal);
                if (d2 < best) { best = d2; LandingCell = c; }
            }
        }

        /// <summary>The cost per hit point of a blocker for this kind: the seconds to break one hit point, in cells of walking.</summary>
        float CostPerHpFor(EnemyKind k)
        {
            if (Tables.BlockerCostPerHp >= 0) return Tables.BlockerCostPerHp;
            float dps = Math.Max(0.01f, k.Damage * k.AttacksPerSecond);
            float secondsPerCell = Grid.CellSize / Math.Max(0.1f, k.Speed);
            return FlowField.StraightCost / secondsPerCell / dps;
        }

        /// <summary>The field of the ghosts (walls cost nothing), or -1 when no ghost kind is loaded.</summary>
        int ghostClass = -1;

        void BuildBreakClasses()
        {
            kindClass = new int[Tables.Enemies.Count];
            classFields.Add(Flow);
            classCostPerHp.Add(Tables.BlockerCostPerHp >= 0 ? Tables.BlockerCostPerHp : 2f);
            classSeeksWeakSpot.Add(false); classCharger.Add(false);
            bool first = true;
            for (int i = 0; i < Tables.Enemies.Count; i++)
            {
                var k = Tables.Enemies[i];
                if (k.Flies || k.Stationary) { kindClass[i] = 0; continue; }
                if (k.Ethereal) { kindClass[i] = -1; continue; } // given its own field below
                float c = CostPerHpFor(k);
                if (k.Swims != 0)
                {
                    // Swimmers: a field of their own per way of swimming, water open to them (an eel's toward its landing tile, RefreshFlow).
                    int sw = -1;
                    for (int j = 1; j < classFields.Count; j++) if (classFields[j].Swim == k.Swims && classFields[j].Climbs == k.Climbs) { sw = j; break; }
                    if (sw < 0) { sw = classFields.Count; classFields.Add(new FlowField(Grid) { Swim = k.Swims, Climbs = k.Climbs }); classCostPerHp.Add(c); classSeeksWeakSpot.Add(k.SeeksWeakSpot); classCharger.Add(Charger(k)); }
                    kindClass[i] = sw;
                    continue;
                }
                int found = -1;
                // Same class (12 Nov): the same answer on climbing cliffs and on weighing walls. The cost per hit point of what stands in the way
                // no longer splits classes (it made 20 roads on the valley, each rebuilt at every change); the class takes its first kind's.
                for (int j = 0; j < classCostPerHp.Count; j++)
                    if (classFields[j].Climbs == k.Climbs && classSeeksWeakSpot[j] == k.SeeksWeakSpot && classCharger[j] == Charger(k) && classFields[j].Swim == 0 && classFields[j].ClearRadius == 0 && j != ghostClass) { found = j; break; }
                if (found < 0 && first) { classCostPerHp[0] = c; classFields[0].Climbs = k.Climbs; classSeeksWeakSpot[0] = k.SeeksWeakSpot; classCharger[0] = Charger(k); found = 0; }
                else if (found < 0) { found = classFields.Count; classFields.Add(new FlowField(Grid) { Climbs = k.Climbs }); classCostPerHp.Add(c); classSeeksWeakSpot.Add(k.SeeksWeakSpot); classCharger.Add(Charger(k)); }
                first = false;
                kindClass[i] = found;
            }
            // A walker wider than a tile keeps its whole body on ground: its own field, with the point walkers' field of its class to fall back on.
            for (int i = 0; i < kindClass.Length; i++)
            {
                if (kindClass[i] < 0) continue;
                var k = Tables.Enemies[i];
                if (k.Flies || k.Stationary || k.Swims != 0) continue;
                float r = k.Radius / Grid.CellSize;
                if (r < 1f) continue;
                if (Tramples(k)) r = 0f; // a trampler always has a way (Yassine, 8 Nov): it paths as a one tile walker, treading trees down, and breaks what it meets
                int point = kindClass[i], found = -1;
                for (int j = 0; j < classFields.Count; j++)
                    if (classFields[j].Fallback == classFields[point] && classFields[j].ClearRadius == r && classFields[j].IgnoreTrees == Tramples(k)) { found = j; break; }
                if (found < 0)
                {
                    found = classFields.Count;
                    classFields.Add(new FlowField(Grid) { Climbs = classFields[point].Climbs, ClearRadius = r, Fallback = classFields[point], IgnoreTrees = Tramples(k) });
                    classCostPerHp.Add(classCostPerHp[point]); classSeeksWeakSpot.Add(classSeeksWeakSpot[point]); classCharger.Add(classCharger[point]);
                }
                kindClass[i] = found;
            }
            // Ghosts pass through walls and buildings (they cost nothing to cross) but go round water and mountains like walkers.
            ghostClass = -1;
            for (int i = 0; i < kindClass.Length; i++)
            {
                if (kindClass[i] != -1) continue;
                if (ghostClass < 0) { ghostClass = classFields.Count; classFields.Add(new FlowField(Grid)); classCostPerHp.Add(0f); classSeeksWeakSpot.Add(false); classCharger.Add(false); }
                kindClass[i] = ghostClass;
            }
        }

        /// <summary>
        /// 19 Nov (content's bench: a state resumed into content with a new enemy kind crashed at its first spawn): the road classes worked out
        /// again for today's kinds, every road rebuilt. Only when the kinds outnumber the saved classes.
        /// </summary>
        public void KindsGained()
        {
            if (kindClass != null && kindClass.Length >= Tables.Enemies.Count) return;
            classFields.Clear(); classCostPerHp.Clear(); classSeeksWeakSpot.Clear(); classCharger.Clear();
            ghostClass = -1;
            BuildBreakClasses();
            classDirty = new bool[0]; classBuilt = new bool[0];
            MarkFlowDirty();
        }

        /// <summary>The field this enemy kind walks by.</summary>
        public FlowField FieldFor(int enemyKind) { EnsureBuilt(kindClass[enemyKind]); return classFields[kindClass[enemyKind]]; }

        /// <summary>A class never built yet is built now; a stale one keeps its old road until StepRoads reaches it.</summary>
        void EnsureBuilt(int i) { if (i >= 0 && i < classBuilt.Length && !classBuilt[i]) BuildClass(i); }

        /// <summary>The field an enemy of this kind standing in this cell walks by: a wide body's own, or the point walkers' where its own has no road.</summary>
        public FlowField FieldAt(int enemyKind, int cell)
        {
            EnsureBuilt(kindClass[enemyKind]);
            var f = classFields[kindClass[enemyKind]];
            return f.Fallback != null && f.dist[cell] == FlowField.Unreachable ? f.Fallback : f;
        }
        public int BreakClassCount => classFields.Count;
    }
}
