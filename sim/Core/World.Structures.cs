using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // Placing, removing and connecting buildings, belts, splitters and walls.
    // These run when a command arrives, not every tick, so they may allocate and may be slow-ish.
    public sealed partial class World
    {
        // ----- buildings -----

        /// <summary>Null when the building can go there, otherwise the short reason. nodeSlot is the node an extractor sits on.</summary>
        /// <summary>A building other than a junction on a belt only cell (the valley floor, 10 Nov).</summary>
        public const string BeltOnlyReason = "belt_only";

        /// <summary>Is any cell under this footprint belt only.</summary>
        bool OnBeltOnly(Vec2 min, Vec2 max)
        {
            int a = Grid.CellOf(new Vec2(min.x + 0.01f, min.y + 0.01f)), b = Grid.CellOf(new Vec2(max.x - 0.01f, max.y - 0.01f));
            if (a < 0 || b < 0) return false;
            int w = Grid.Width;
            for (int y = a / w; y <= b / w; y++)
                for (int x = a % w; x <= b % w; x++)
                    if (Grid.beltOnly[y * w + x]) return true;
            return false;
        }

        /// <summary>
        /// 12 Nov: the nodes an extractor working a circle would have in reach here, whatever else stands in its way (CheckBuilding stops at the
        /// first refusal, before it counts: a camp on a blocked spot among trees must still say how many trees). 0 for other kinds.
        /// </summary>
        /// <summary>12 Nov: what the last CheckBuilding found "blocked" by (the building, node, wall or belt tile in the way), null otherwise or when it is the map's edge.</summary>
        public Vec2? BlockedAt { get; private set; }

        public int InReachAt(int kind, Vec2 pos, int rotation = 0)
        {
            var k = Tables.Buildings[kind];
            if (k.Role != BuildingRole.Extractor || k.WorkRadius <= 0) return 0;
            CircleNode(pos, FootRadius(kind, rotation), k.WorkRadius, -1, out _, out int inReach, k);
            return inReach;
        }

        public string CheckBuilding(int kind, Vec2 pos, out int nodeSlot, int rotation = 0)
        {
            nodeSlot = -1;
            lastInReach = 0;
            BlockedAt = null;
            LockedItem = null;
            var k = Tables.Buildings[kind];
            var foot = FootHalf(kind, rotation);
            float half = FootRadius(kind, rotation);
            var min = new Vec2(pos.x - foot.x, pos.y - foot.y);
            var max = new Vec2(pos.x + foot.x, pos.y + foot.y);
            if (!Grid.InMap(min) || !Grid.InMap(max)) return "blocked";
            if (k.Role != BuildingRole.Merge && OnBeltOnly(min, max)) return BeltOnlyReason;
            if (BuildingInTheWay(min, max)) return "blocked";
            if (!NodeUnder(k, pos, ref nodeSlot)) return "blocked"; if (OnNodeNow(k) && OnNodeWhy(k, pos, foot, ref nodeSlot) is string onNode) return onNode;   // FTT-371
            int x0 = Grid.CellX(min.x + 0.01f), x1 = Grid.CellX(max.x - 0.01f), y0 = Grid.CellY(min.y + 0.01f), y1 = Grid.CellY(max.y - 0.01f);
            if (NodeInTheWay(nodeSlot, x0, x1, y0, y1)) return "blocked";
            string why = (OnNodeNow(k) ? null : ExtractorNodeWhy(k, pos, half, ref nodeSlot)) ?? FootprintGroundWhy(k, x0, x1, y0, y1);
            if (why != null) return why;
            if (FootprintHeld(x0, x1, y0, y1)) return "blocked";
            if (k.Role == BuildingRole.Unloader && !TouchesStore(x0, x1, y0, y1)) return "no_store";
            return null;
        }

        /// <summary>CheckBuilding: a building stands on the footprint (BlockedAt says which). One being moved does not stand in its own way.</summary>
        bool BuildingInTheWay(Vec2 min, Vec2 max)
        {
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Buildings.IsAlive(s)) continue;
                ref readonly Building b = ref Buildings.items[s];
                if (Lifted(b.Id)) continue; // the building being moved (or a moved group) does not stand in its own way
                if (RectsOverlap(min, max, FootMin(b), FootMax(b))) { BlockedAt = b.Pos; return true; }
            }
            return false;
        }

        /// <summary>CheckBuilding: the node an extractor placed on it would work (nodeSlot). False when another building already works it.</summary>
        bool NodeUnder(BuildingKind k, Vec2 pos, ref int nodeSlot)
        {
            for (int s = 0; s < Nodes.High; s++)
            {
                if (!Nodes.IsAlive(s)) continue;
                ref readonly Node n = ref Nodes.items[s];
                if (n.Kind < 0) continue;
                if (k.Role == BuildingRole.Extractor && k.Works(n.Kind) && Vec2.DistSq(pos, n.Pos) <= n.Radius * n.Radius)
                {
                    if (n.OccupiedBy != 0 && !Lifted(n.OccupiedBy)) { BlockedAt = n.Pos; return false; }
                    nodeSlot = s;
                }
            }
            return true;
        }

        /// <summary>CheckBuilding: a tree, rock or ore (other than the one worked, and its kind) holds a tile of the footprint.</summary>
        bool NodeInTheWay(int nodeSlot, int fx0, int fx1, int fy0, int fy1)
        {
            if (onBeltTile >= 0) return false;                                                   // 13 Nov evening ("I can't build the router"): a junction dropped on a belt tile stands where the belt already lies, deposit or not
            for (int s = 0; s < Nodes.High; s++)
            {
                if (!Nodes.IsAlive(s) || s == nodeSlot) continue;
                ref readonly Node n = ref Nodes.items[s];
                if (n.Kind < 0) continue;
                // A camp in a dense grove may stand on the trees of its own kind: that is how a cluster is cut down.
                if (nodeSlot >= 0 && n.Kind == Nodes.items[nodeSlot].Kind) continue;
                if (Blocks(n.Kind) && n.Remaining < 1f) continue; // a bare tree is free ground; it waits while something stands on it
                // A tree, rock or ore holds the tiles under it (NodeHolds) and no other: the tile beside them is free.
                NodeBox(n.Pos, n.Radius, out int nx0, out int ny0, out int nx1, out int ny1);
                bool hit = false;
                for (int y = Math.Max(ny0, fy0); y <= Math.Min(ny1, fy1) && !hit; y++)
                    for (int x = Math.Max(nx0, fx0); x <= Math.Min(nx1, fx1) && !hit; x++)
                        hit = NodeHolds(n.Pos, n.Radius, y * Grid.Width + x);
                if (hit) { BlockedAt = n.Pos; return true; }
            }
            return false;
        }

        /// <summary>CheckBuilding, an extractor: why it has nothing to work there, or null (nodeSlot is then the node it works).</summary>
        string ExtractorNodeWhy(BuildingKind k, Vec2 pos, float half, ref int nodeSlot)
        {
            if (k.Role != BuildingRole.Extractor) return null;
            if (k.WorkRadius <= 0) return nodeSlot < 0 ? "not_a_node" : null;
            // Working a circle: the nearest node to its centre fixes the kind; it needs one of that kind with something left in reach.
            nodeSlot = CircleNode(pos, half, k.WorkRadius, -1, out int circleKind, out lastInReach, k);
            if (lastInReach == 0) return LockedInReach(pos, k, out LockedItem) is int level ? "locked_" + level : "no_node"; // 11 Nov: an ore in reach not open yet says its level, not "nothing in reach"
            // 14 Nov (Yassine): at most Tables.MinesPerDeposit on one deposit; the nearest other in reach with room, else deposit_full.
            if (nodeSlot >= 0 && Tables.MinesPerDeposit > 0 && !OldDeposits && IsDeposit(Nodes.items[nodeSlot].Kind) && MinesOn(nodeSlot) >= Tables.MinesPerDeposit)
            {
                nodeSlot = DepositWithRoom(pos, half, k.WorkRadius, Nodes.items[nodeSlot].Kind);
                if (nodeSlot < 0) return "deposit_full";
            }
            return null;
        }

        /// <summary>CheckBuilding: why the ground under the footprint takes no building (water, unbuildable, astride a cliff, a pier not on the shore), or null.</summary>
        string FootprintGroundWhy(BuildingKind k, int x0, int x1, int y0, int y1)
        {
            int footLevel = Grid.level[y0 * Grid.Width + x0], top = footLevel;
            bool slope = Rules >= RulesRampBuild;
            int land = 0, wet = 0;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int c = y * Grid.Width + x;
                    if (k.ShorePlacement && OpenWater(c)) { wet++; continue; } // a pier stands half in the water
                    if (!Buildable(c)) return Unbuildable(c);
                    if (SlopeRefuses(k, c)) return SlopeReason; else land++;   // rules 127 to 129 only (World.Slope.cs); from 130 a slope is paid for
                    if (slope) top = Math.Max(top, Grid.level[c]);
                    else if (Grid.level[c] != footLevel) return "cliff"; // astride a cliff edge
                }
            if (slope && Astride(x0, x1, y0, y1, top)) return "cliff";
            if (k.ShorePlacement && (land == 0 || wet == 0)) return "not_shore"; // the harpoon pier: some of it on land, some on water
            return null;
        }

        /// <summary>CheckBuilding: a wall crosses the footprint, or a belt or fork holds one of its tiles (BlockedAt says where).</summary>
        bool FootprintHeld(int x0, int x1, int y0, int y1)
        {
            // A wall across the footprint (an edge between two of its tiles) stands in the way; one along its rim does not.
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int c = y * Grid.Width + x;
                    if ((x < x1 && Grid.WallBetween(c, c + 1) != 0) || (y < y1 && Grid.WallBetween(c, c + Grid.Width) != 0)) { BlockedAt = Grid.CellCentre(c); return true; }
                }
            // Belts and forks hold their tiles.
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int c = y * Grid.Width + x;
                    if (forkAt[c] > 0 || (beltAt[c] > 0 && c != onBeltTile && !beltsGiveWay && !LiftedBelt(c))) { BlockedAt = Grid.CellCentre(c); return true; }
                }
            return false;
        }

        /// <summary>A tile edge of this footprint touches a working building that holds the pile (a storehouse or the core). A corner does not count.</summary>
        bool TouchesStore(int x0, int x1, int y0, int y1)
        {
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    for (int side = 0; side < 4; side++)
                    {
                        int n = Neighbour(y * Grid.Width + x, side);
                        if (n >= 0 && buildingAt[n] > 0 && Working(buildingAt[n] - 1) && Tables.Buildings[Buildings.items[buildingAt[n] - 1].Kind].Role == BuildingRole.Storehouse) return true;
                    }
            return false;
        }

        /// <summary>Puts a building on the map without checks or payment (use CheckBuilding and Pay first). Returns its id.</summary>
        public int AddBuilding(int kind, Vec2 pos, int rotation, int nodeSlot)
        {
            if (!Buildings.slots.TryAlloc(out int slot, out int id)) throw new InvalidOperationException("too many buildings");
            var k = Tables.Buildings[kind];
            int items = Tables.Items.Count;
            Buildings.items[slot] = new Building
            {
                Id = id, Kind = kind, Pos = pos, Rotation = rotation,
                Hp = k.Hp, MaxHp = k.Hp, Half = k.Size * 0.5f,
                Stock = new int[items], Out = new int[items], Shots = new int[items], RecipeStartedAt = new int[k.Recipes?.Length ?? 0],
                Ammo = -1, LastShotItem = -1, Recipe = -1, Rule = TargetRule.ClosestToGoal, Rally = pos,
                RateScale = 1f, OutWays = new OutWay[8], InPieces = new int[4], NodeSlot = nodeSlot, InFrom = new int[4], InForks = new int[4],
                FedDelivered = new float[FedBuckets], FedPossible = new float[FedBuckets],
                Protected = !k.Removable,
                LightReason = LightReason.NotLit, LastOutSide = 255, StoodTick = Tick, ArrivedTick = Tick - LightWindowTicks - 1, WorkBits = new ulong[(LightWindowTicks + 63) / 64],
            };
            Buildings.items[slot].NodeKind = -1;
            Buildings.items[slot].UnloaderItem = -1;
            if (k.Role == BuildingRole.Barracks)
            {
                // Its units gather just outside its front (south at rotation 0), not on its own centre where the building hides them (9 Nov, his
                // 13:27 game: two pyromancers he never saw). A rally set by the player or the map replaces it.
                int front = Sides.FirstSide(Sides.Rotate(Sides.South, rotation));
                var dir = front == 0 ? new Vec2(0, 1) : front == 1 ? new Vec2(1, 0) : front == 2 ? new Vec2(0, -1) : new Vec2(-1, 0);
                var spot = pos + dir * (FootHalfTo(kind, rotation, front) + Grid.CellSize * 1.5f);
                if (Grid.InMap(spot) && !Grid.Solid(Grid.CellOf(spot), lakesFrozen)) Buildings.items[slot].Rally = spot;
            }
            if (k.Role == BuildingRole.Merge) Buildings.items[slot].Crossing = NewCrossing();
            if (k.Role == BuildingRole.Extractor && k.WorkRadius > 0 && nodeSlot >= 0 && !OnNodeNow(k))
            {
                // A camp put down in a grove: the trees under it are cleared away; it works the others in its circle.
                int nk = Nodes.items[nodeSlot].Kind;
                Buildings.items[slot].NodeKind = nk;
                var h = FootHalf(kind, rotation);
                if (Blocks(nk))
                    for (int s = 0; s < Nodes.High; s++)
                        if (Nodes.IsAlive(s) && Nodes.items[s].Kind == nk && Math.Abs(Nodes.items[s].Pos.x - pos.x) <= h.x && Math.Abs(Nodes.items[s].Pos.y - pos.y) <= h.y)
                        {
                            clearedNodes.Add((Nodes.items[s].Id, Nodes.items[s].Item, Nodes.items[s].Pos));
                            Nodes.slots.Free(s);
                        }
            }
            else if (nodeSlot >= 0) { Nodes.items[nodeSlot].OccupiedBy = id; if (OnNodeNow(k)) HoldNodeUnder(slot, nodeSlot); }
            StructureChanged(); FillBeltRuinsUnder(Buildings.items[slot]);   // rules 142: it takes the belt ruins' place under it
            TurnOpenEndsInto(slot);
            return id;
        }

        /// <summary>The nodes in reach found by the last CheckBuilding of an extractor working a circle (0 otherwise).</summary>
        public int lastInReach;

        /// <summary>
        /// For an extractor working a circle at pos: the nearest node with at least one left, of the given kind (or, with kind -1, of the
        /// kind of the node nearest the centre), within radius of the centre and not under the footprint (that one is cleared away).
        /// Returns its slot or -1; kind and the number of such nodes come out.
        /// </summary>
        /// <summary>The lowest unlock level among the nodes this extractor works that are in its reach but whose item is not open yet; null if none.</summary>
        /// <summary>12 Nov: the item of the ore that made the last CheckBuilding say locked_N (coal), null otherwise.</summary>
        public string LockedItem;

        int? LockedInReach(Vec2 pos, BuildingKind k, out string item)
        {
            int? best = null;
            item = null;
            for (int s = 0; s < Nodes.High; s++)
            {
                if (!Nodes.IsAlive(s)) continue;
                ref readonly Node n = ref Nodes.items[s];
                if (n.Kind < 0 || !k.Works(n.Kind) || n.Remaining < 1f || ItemOpen(n.Item) || n.Item >= Tables.ItemLevel.Length) continue;
                float reach = k.WorkRadius + n.Radius;
                if (Vec2.DistSq(n.Pos, pos) > reach * reach) continue;
                int level = Tables.ItemLevel[n.Item];
                if (best == null || level < best) { best = level; item = Tables.Items[n.Item]; }
            }
            return best;
        }

        int CircleNode(Vec2 pos, float half, float radius, int kind, out int nodeKind, out int inReach, BuildingKind works = null)
        {
            nodeKind = kind; inReach = 0;
            if (nodeKind < 0)
            {
                float bd = float.MaxValue;
                for (int s = 0; s < Nodes.High; s++)
                {
                    if (!Nodes.IsAlive(s) || Nodes.items[s].Kind < 0) continue;
                    if (works != null && !works.Works(Nodes.items[s].Kind)) continue; // a lumber camp only fixes on trees, a mine on rock
                    if (Nodes.items[s].Remaining < 1f || !ItemOpen(Nodes.items[s].Item)) continue;
                    float d = Vec2.DistSq(Nodes.items[s].Pos, pos);
                    float reach = radius + Nodes.items[s].Radius;
                    if (d <= reach * reach && d < bd) { bd = d; nodeKind = Nodes.items[s].Kind; }
                }
                if (nodeKind < 0) return -1;
            }
            int best = -1;
            float bestD = float.MaxValue;
            for (int s = 0; s < Nodes.High; s++)
            {
                if (!Nodes.IsAlive(s)) continue;
                ref readonly Node n = ref Nodes.items[s];
                if (n.Kind != nodeKind || n.Remaining < 1f || !ItemOpen(n.Item)) continue;
                // A tree under the footprint is cleared when the camp goes down; a rock seam under a drill is what it works.
                if (Blocks(n.Kind) && Math.Abs(n.Pos.x - pos.x) <= half && Math.Abs(n.Pos.y - pos.y) <= half) continue;
                // In reach when the circle touches the node's own edge, as drawn: a big rock counts once any of it is inside the ring.
                float d = Vec2.DistSq(n.Pos, pos);
                float reach = radius + n.Radius;
                if (d > reach * reach) continue;
                inReach++;
                if (d < bestD) { bestD = d; best = s; }
            }
            return best;
        }

        /// <summary>14 Nov: a node that is no tree (rock, ore): a mine's deposit.</summary>
        public bool IsDeposit(int nodeKind) => nodeKind >= 0 && !Blocks(nodeKind);

        /// <summary>14 Nov: a deposit never runs out (Tables.DepositsUnlimited); trees do.</summary>
        public bool Unlimited(int nodeKind) => Tables.DepositsUnlimited && !OldDeposits && IsDeposit(nodeKind);

        /// <summary>
        /// 14 Nov: the rules this game plays by, a level each rule since then checks (Rules* below). A new game and every test plays RulesNow; a log
        /// begun before says its level in the header ("rules", none: 0) and keeps those rules until its RulesUp line, written when it is resumed.
        /// </summary>
        [SaveAdded] public int Rules = RulesNow;
        /// <summary>1 the small build circle at night; 2 a cap of extractors per deposit, deposits never run out; 3 an enemy held up at a wall goes to another
        /// piece; 4 a building feeds a hand drawn belt leaving it; 5 the small build circle by day too in the cold months; 6 the player's own aim at
        /// what their shots can hurt before an enemy immune to them; 7 a line drawn from a building and let go beside a belt's way in runs on into it (and the other 14 Nov evening belt and router rules); 8 a
        /// building joined onto the side of a line's first tile with nothing coming in behind it makes that tile a corner (and the other 14 Nov evening
        /// rules); 9 routers: an item keeps the exit it chose, waits for it, a router passes what a belt passes (the router review, section C); 10 a router's
        /// item that has waited 1 s at an exit that cannot take it gives that exit up and slides back to choose another that can; 11 an enemy body stops 0.4 m short of a wall line (bodies drawn larger than their radius stay off the planks) and strikes from there; 12 enemy groups (15 Nov, Yassine: "organized huge groups"): no wave gathers by day, each group walks out of the wide portal in ranks and keeps its place across the floor clear of the canyon walls, and at dawn only a capped few shelter on the dead soil; 13 a building feeds a belt drawn out of it or one that begins in front of its output and runs straight away, never one passing by (HisBuilds 28); 14 one wood (15 Nov, Yassine: "merge wood and plank to wood only"): retired kinds are refused, and on the way up every plank turns into wood (two in the pile, one elsewhere), plank walls and gates into wooden ones, and a standing sawmill passes its wood straight through; 15 a step on foot changes level only between two ramp cells (16 Nov, his case 15: runners up the cliff beside the ramp); 16 a hand drawn line whose first tile takes in from a building's output is fed by it whichever way it then runs, not only when it runs straight away, and a junction or overflow dropped on a belt counts as his like any building he places (16 Nov, his overflow on the abbey); 17 no dawn burn and no dawn shelter: an enemy keeps a day form by day (a bit slower and weaker), the night form at night and always on its dead soil, and a full or blood moon form on those nights (Tables.FormValue, limits.json "enemyForms"; the map's "moons"); 18 a line drawn by hand takes over every belt tile it runs along, bends on or ends on (its last tile runs on straight), and belt lines never join by themselves: a tile hands on only into a tile whose own way in faces it (16 Nov, Yassine: "Don't join, overwrite the turning one with a straight one ... It's up to the player to add the junction"); 19 a night lasts until its wave is cleared, at most the cap (limits.json "nightCapSeconds", 300; a map's night "maxSeconds" is a shorter cap), reaching the cap is reported as a finding, and day waves come out by day (a night row's "day" block); 20 a change of floor acts like a wall everywhere: on or off a ramp's slope only along its axis, never over its sides (16 Nov, Yassine: "Never in the game can a unit go from floor 0 to floor 1 without the ramp"); 21 an enemy that shoots (bone archer) shoots a wall or gate on its road from its range, with no wait for room on the edge (17 Nov, Yassine: archers should shoot the walls too); 22 a charge throws aside and hurts the enemies in its way as it does our units (17 Nov, Yassine: "the ox charging should charge his own ally, not caring about them"); 23 a tower takes from a belt running past its side what it has room for, and the rest goes on (17 Nov, Yassine's choice B: "so we can loop back to a storage"); 24 planks are back as their own item (content 77b3db4) and a plank no longer pays for wood in a cost; 25 the build range: the day's by day and, from a chosen time of year on, shrinking through each night to the night's; a building, wall or repair ordered out of range is walked to and done; a repair needs the range too (17 Nov, from his play: run to get closer, then build); 26 one junction kind put on another swaps it in place, lines, items and marks kept, the price difference paid or given back; 27 a belt drawn not all in range is walked along and laid as it comes in range, in the order drawn.</summary>
        public const int RulesNightCircle = 1, RulesDeposits = 2, RulesWallQueue = 3, RulesFeedBeside = 4, RulesColdCircle = 5, RulesAimHurtable = 6, RulesRunOnIntoBelt = 7, RulesCornerJoin = 8, RulesRouterFlow = 9, RulesExitGiveUp = 10, RulesWallStandOff = 11, RulesGroups = 12, RulesOwnLine = 13, RulesOneWood = 14, RulesRampOnly = 15, RulesLineBegins = 16, RulesMoons = 17, RulesTakeOver = 18, RulesNightClear = 19, RulesFloorWalls = 20, RulesArcherWalls = 21, RulesOxTramples = 22, RulesTowerSideTake = 23, RulesPlanksOwn = 24, RulesWalkToBuild = 25, RulesSwapPieces = 26, RulesBeltWalk = 27, RulesRightOfWay = 28, RulesOxRoute = 29, RulesShooterOrder = 30, RulesSoilHold = 31, RulesGates = 32, RulesShooterPath = 33, RulesOxAim = 34, RulesStoneStopsFire = 35, RulesDoors = 36, RulesTrapSkip = 37, RulesOxFirst = 38, RulesWallRuins = 40, RulesOneStep = 41, RulesTrapPerTile = 42, RulesStillTake = 43, RulesOxAhead = 44, RulesNoPlainBlow = 45, RulesArcherBurnOnly = 46, RulesWholeGate = 47, RulesWallKindScale = 48, RulesClearRun = 50, RulesPile = 51, RulesWaveRows = 52, RulesSaboteur = 53, RulesMoonRise = 56, RulesAdviceRows = 57, RulesVs = 58, RulesBlastHurts = 59, RulesVsAll = 60, RulesPileRows = 61, RulesNoPlacedGates = 62, RulesPilersGoRound = 63, RulesMaterials = 64, RulesLobs = 65, RulesFlameAlong = 67, RulesThrow = 68, RulesShootUp = 69, RulesClub = 70, RulesEscort = 71, RulesPileSpread = 72, RulesPierceAir = 73, RulesStuckLob = 74, RulesOxBuildings = 76, RulesBloodAdvice = 77, RulesMakerSides = 78, RulesNightComing = 80, RulesDawnHurt = 81, RulesDayRows = 82, RulesBeltSteps = 83, RulesRampFootprint = 84, RulesSplitCarried = 85, RulesLeadAll = 87, RulesLaneHeld = 88, RulesLeadSeen = 91, RulesRampBuild = 92, RulesRepairWorth = 93, RulesRefundWorth = 94, RulesTowerSight = 95, RulesPace = 96, RulesPassFighters = 97, RulesTakes = 98, RulesMeteor = 99, RulesMeleeHeight = 100, RulesNightWork = 101, RulesRampSides = 102, RulesSplashBurns = 103, RulesCornerLine = 104, RulesFireNoMend = 105, RulesTargetRank = 106, RulesWallsOnly = 107, RulesDayByNight = 108, RulesBuildCap = 109, RulesSteeredGoalFirst = 110, RulesShotNoCliff = 111, RulesShotFlight = 112, RulesAllArrowsFly = 113, RulesClosedTile = 114, RulesDetMath = 115, RulesOwnWay = 117, RulesFinishBlow = 118, RulesTierStock = 119, RulesArmorFloor = 120, RulesNodeCap = 121, RulesRockTop = 122, RulesStoreStock = 123, RulesHeightReach = 124, RulesGiveRate = 125, RulesFrontJoins = 126, RulesNoSlope = 127, RulesRampPieces = 128, RulesRampTopFlat = 129, RulesSlopePrice = 130, RulesBeltTiers = 131, RulesSummonScale = 132, RulesNewMonsters = 133, RulesLightning = 134, RulesDrumRoad = 135, RulesShock = 136, RulesFilterHolds = 137, RulesDayMend = 138, RulesSummonAtLife = 139, RulesStoreDoor = 140, RulesStepWork = 141, RulesNow = RulesHoldNotSlow;   // 116: GameRules.RulesNightWalls; 142 RulesBeltRuins, 143 RulesRushOut, 144 RulesKeepApart (World.Pace.cs); 150 RulesOnePort (World.Ports.cs)
        bool OldDeposits => Rules < RulesDeposits;

        /// <summary>14 Nov: the extractors working this node (standing or rising, not ruins; the one being moved not counted).</summary>
        public int MinesOn(int nodeSlot)
        {
            int count = 0;
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Buildings.IsAlive(s)) continue;
                ref readonly Building b = ref Buildings.items[s];
                if (b.NodeSlot == nodeSlot && !b.Wrecked && !Lifted(b.Id) && Tables.Buildings[b.Kind].Role == BuildingRole.Extractor) count++;
            }
            return count;
        }

        /// <summary>14 Nov: per node slot, the extractors working it (as MinesOn, all at once); counts must hold Nodes.High.</summary>
        public void MinesPerNode(int[] counts)
        {
            Array.Clear(counts, 0, counts.Length);
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Buildings.IsAlive(s)) continue;
                ref readonly Building b = ref Buildings.items[s];
                if (b.NodeSlot >= 0 && b.NodeSlot < counts.Length && !b.Wrecked && Tables.Buildings[b.Kind].Role == BuildingRole.Extractor) counts[b.NodeSlot]++;
            }
        }

        /// <summary>The nearest node of this kind in reach with something left and room for one more mine; -1 when none.</summary>
        int DepositWithRoom(Vec2 pos, float half, float radius, int nodeKind)
        {
            int best = -1;
            float bestD = float.MaxValue;
            for (int s = 0; s < Nodes.High; s++)
            {
                if (!Nodes.IsAlive(s)) continue;
                ref readonly Node n = ref Nodes.items[s];
                if (n.Kind != nodeKind || n.Remaining < 1f || !ItemOpen(n.Item)) continue;
                float d = Vec2.DistSq(n.Pos, pos), reach = radius + n.Radius;
                if (d > reach * reach || d >= bestD || MinesOn(s) >= Tables.MinesPerDeposit) continue;
                bestD = d; best = s;
            }
            return best;
        }

        /// <summary>While CheckMove runs: the building that counts as not there.</summary>
        int moveIgnore;

        /// <summary>
        /// Can this building stand at pos instead (turned to its new rotation)? The same check as placing it (CheckSpot, FTT-288: over belts too),
        /// with its own old footprint counted free. not_movable for the base, wrecked for a ruin, no_target for an unknown id. Read only.
        /// </summary>
        public string CheckMove(int id, Vec2 pos, out SpotPlan plan, int rotation = 0)
        {
            plan = new SpotPlan { NodeSlot = -1, NotTaken = -1, MergeRotation = rotation };
            if (!Buildings.TryResolve(id, out int s)) return "no_target";
            ref readonly Building b = ref Buildings.items[s];
            if (b.Protected) return "not_movable";
            if (b.Wrecked) return "wrecked";
            return CheckSpot(b.Kind, pos, rotation, id, out plan);
        }

        /// <summary>
        /// Moves a building (checked first): new place and rotation, everything inside it kept. Belts that touched its old sockets are
        /// cut there (they become open ends); an extractor leaves its old node for the new one.
        /// </summary>
        public void MoveBuilding(int id, Vec2 pos, int rotation, int nodeSlot)
        {
            if (!Buildings.TryResolve(id, out int s)) return;
            ref Building b = ref Buildings.items[s];
            if (b.NodeSlot >= 0 && Nodes.IsAlive(b.NodeSlot) && Nodes.items[b.NodeSlot].OccupiedBy == id) Nodes.items[b.NodeSlot].OccupiedBy = 0;
            b.Pos = pos;
            b.Rotation = rotation;
            b.Rally = pos;
            b.NodeSlot = nodeSlot;
            if (nodeSlot >= 0) Nodes.items[nodeSlot].OccupiedBy = id;
            StructureChanged();
            TurnOpenEndsInto(s);
        }

        // ----- walls -----

        /// <summary>Null when one wall piece can stand on the edge from a to b (one tile long), otherwise the reason. A wall may run along rock or water on one side.</summary>
        public string CheckWall(int kind, Vec2 a, Vec2 b)
        {
            if (!Grid.EdgeAt(a, b, out int cell, out bool north)) return Vec2.Dist(a, b) > Grid.CellSize * 1.01f || Vec2.Dist(a, b) < 0.5f ? "bad_shape" : "blocked";
            int other = Neighbour(cell, north ? 0 : 1);
            if (!Buildable(cell) && !Buildable(other)) return Unbuildable(cell);            if (!Tables.Walls[kind].BeltsCross && BeltCrosses(cell, other)) return "blocked";
            return null;
        }

        /// <summary>A belt goes from one of these touching tiles into the other, so a wall between them must be a gate.</summary>
        bool BeltCrosses(int a, int b)
        {
            int s = SideToward(a, b);
            bool Over(int from, int to, int side)
            {
                if (OutOn(from, side) == side) return true;
                int o = OutOn(to, Opposite(side));
                return forkAt[from] > 0 && o >= 0 && InSide(to, o) == Opposite(side);
            }
            return Over(a, b, s) || Over(b, a, Opposite(s));
        }

        /// <summary>A wall that is no gate stands between these touching tiles: nothing on a belt passes.</summary>
        bool WallBars(int a, int b) => Grid.EdgeWall(a, b) != 0 && !Grid.EdgeIsGate(a, b);

        /// <summary>How many steps of its ladder each building has taken, by building id (none: 0).</summary>
        [SaveAdded(26)] Dictionary<int, int> towerTier;
        /// <summary>The steps of its ladder this building has taken (0 none).</summary>
        public int TierCount(int buildingId) => towerTier != null && towerTier.TryGetValue(buildingId, out int n) ? n : 0;
        internal void SetTier(int buildingId, int tier) => (towerTier ??= new Dictionary<int, int>())[buildingId] = tier;
        /// <summary>The step of its ladder a building stands at (its row's tiers), null as built.</summary>
        public TowerTier TierOf(in Building b, BuildingKind k) { int n = TierCount(b.Id); return n > 0 && k.Tiers != null && n <= k.Tiers.Length ? k.Tiers[n - 1] : null; }
        /// <summary>The next step of its ladder for this building, null at the top or with no ladder.</summary>
        public TowerTier NextTier(in Building b) { var k = Tables.Buildings[b.Kind]; int n = TierCount(b.Id); return k.Tiers != null && n < k.Tiers.Length ? k.Tiers[n] : null; }
        /// <summary>
        /// Of the steps a building has taken (taken: true) or of its whole ladder (false), how many keep its material. The picture for the
        /// screen counts these as its "tier" and shows the material apart (its level): two faces of the one ladder.
        /// </summary>
        public int PlainTiers(in Building b, bool taken)
        {
            var tiers = Tables.Buildings[b.Kind].Tiers;
            if (tiers == null) return 0;
            int upTo = taken ? Math.Min(TierCount(b.Id), tiers.Length) : tiers.Length, n = 0;
            for (int i = 0; i < upTo; i++) if (tiers[i].Material == 0) n++;
            return n;
        }

        /// <summary>
        /// 19 Nov night, rules 83 (Yassine: "A belt can't teleport resources. It can't handle more than a certain height ... Just don't go that
        /// way"): what keeps two tiles' belt link apart: a wall, or ground steeper than a ramp between them (a cliff). Belt to belt, a building
        /// handing onto a belt or a belt into a building alike; a belt laid before the ground rose stops carrying there.
        /// </summary>
        bool BeltBars(int a, int b) => WallBars(a, b) || (Rules >= RulesBeltSteps && Grid.CliffBetween(a, b) && !ElevatorJoins(a, b));   // rules 147: an elevator's two tiles pass things across

        /// <summary>What one piece costs: a fixed price, or the kind's price per tile.</summary>
        public Cost WallCost(int kind, Vec2 from, Vec2 to, out float scale)
        {
            var k = Tables.Walls[kind];
            scale = 1f;
            if (k.FixedCost.IsFree) return k.CostPerTile;
            // 18 Nov, rules 47 (his abbey run 23:06: a gate into his Ironbound line charged the whole gate's price for each of its three
            // pieces, ran out of iron and left one piece): a gate's "cost" is for the whole gate, each piece pays its share (rounded up).
            if (Rules >= RulesWholeGate && k.FixedLength > 0) scale = 1f / Math.Max(1, (int)Math.Round(k.FixedLength));
            return k.FixedCost;
        }

        /// <summary>Hand repair: one item onto a damaged wall. Returns the hit points mended, 0 when it does not take it (wrong item, already whole).</summary>
        public float RepairWall(int wallId, int item)
        {
            if (!Walls.TryResolve(wallId, out int s)) return 0;
            ref Wall w = ref Walls.items[s];
            var k = Tables.Walls[w.Kind];
            if (item != k.RepairItem || w.Hp >= w.MaxHp) return 0;
            float before = w.Hp;
            w.Hp = Math.Min(w.MaxHp, w.Hp + k.RepairPerItem);
            return w.Hp - before;
        }

        public int AddWall(int kind, Vec2 from, Vec2 to)
        {
            if (!Grid.EdgeAt(from, to, out int cell, out bool north)) throw new InvalidOperationException("a wall piece is one tile edge");
            if (!Walls.slots.TryAlloc(out int slot, out int id)) throw new InvalidOperationException("too many walls");
            float hp = Tables.Walls[kind].Hp;
            Walls.items[slot] = new Wall { Id = id, Kind = kind, From = from, To = to, Cell = cell, North = north, Hp = hp, MaxHp = hp, UpgradedFrom = -1 };
            ClearRuinOn(cell, north);   // rules 40: a wall laid on a ruin's edge takes its place
            StructureChanged();
            return id;
        }

        /// <summary>Fills a tower with its plainest ammo, this share of its store; a maker or barracks with this share of what its recipes need. Anything else is left as it is.</summary>
        public void FillTower(int id, float share)
        {
            if (!Buildings.TryResolve(id, out int s)) return;
            ref Building b = ref Buildings.items[s];
            var k = Tables.Buildings[b.Kind];
            share = Math.Max(0f, Math.Min(1f, share));
            if ((k.Role == BuildingRole.Refiner || k.Role == BuildingRole.Barracks) && k.Recipes != null)
            {
                // A maker or barracks (9 Nov): each item its open recipes use, share times what they need of it together, up to its input cap.
                // At 1.0 each recipe can run once, one after the other (an item two recipes use gets both amounts).
                for (int item = 0; item < b.Stock.Length; item++)
                {
                    int need = 0;
                    for (int r = 0; r < k.Recipes.Length; r++)
                    {
                        var rec = k.Recipes[r];
                        if (!RecipeOpen(rec)) continue;
                        for (int i = 0; i < rec.In.Length; i++) if (rec.In[i] == item) need += rec.InCount[i];
                    }
                    int put = Math.Min(k.InputCap, (int)Math.Round(need * share)) - b.Stock[item];
                    if (put <= 0) continue;
                    b.Stock[item] += put; b.StockTotal += put;
                }
                return;
            }
            if (k.Role != BuildingRole.Tower) return;
            for (int i = k.FeedPriority.Length - 1; i >= 0; i--)
            {
                int item = k.FeedPriority[i];
                if (item < 0 || k.FeedByItem[item] == null) continue;
                var feed = k.FeedByItem[item];
                if (feed.StoreMax > 0) b.Shots[item] = (int)Math.Round(StoreOf(b, k, item) * share);
                else { b.Stock[item] = (int)Math.Round(k.HopperMax * share); b.StockTotal += b.Stock[item]; }
                return;
            }
        }

        /// <summary>A wall with its own full health in place of its kind's (a prebuilt wall).</summary>
        public void SetWallHealth(int id, float hp)
        {
            Walls.TryResolve(id, out int s);
            Walls.items[s].Hp = Walls.items[s].MaxHp = hp;
            StructureChanged();
        }

        /// <summary>A wall of another kind in this one's place, with the same share of its health. Nothing is paid here. Returns the new id.</summary>
        public int SwapWall(int id, int kind)
        {
            Walls.TryResolve(id, out int s);
            ref readonly Wall old = ref Walls.items[s];
            float share = old.Hp / old.MaxHp;
            Vec2 from = old.From, to = old.To;
            Walls.slots.Free(s);
            int made = AddWall(kind, from, to);
            Walls.TryResolve(made, out int m);
            Walls.items[m].Hp = Walls.items[m].MaxHp * share;
            return made;
        }

        // ----- removing -----

        /// <summary>
        /// Takes a thing off the map. When refund is true (the player dismantles it), the full cost and anything inside go back to the pile.
        /// Returns null on success or the reason.
        /// </summary>
        public string Remove(int id, bool refund, EventBuffer events)
        {
            switch (Ids.Kind(id))
            {
                case Ids.KindBuilding:
                    {
                        if (!Buildings.TryResolve(id, out int s)) return "no_target";
                        ref Building b = ref Buildings.items[s];
                        if (b.Protected) return "not_removable";
                        if (refund)
                        {
                            // An intact building gives everything back; clearing a ruin gives back half its cost (rounded up). Rules 92: with
                            // its slope extra where it stands over a ramp, what it was paid (PriceAt). Rules 94 (his pick, refund-upgrades):
                            // and every step of its ladder it took (Worth), at the same share.
                            Refund(Rules >= RulesRefundWorth ? Worth(b) : PriceAt(b.Kind, b.Pos), b.Wrecked ? 0.5f : 1f, b.Id, b.Pos);
                            EmptyStore(ref b, keep: true); for (int i = 0; i < b.Stock.Length; i++) AddToPile(i, b.Stock[i] + b.Out[i], b.Id, b.Pos); RefundLaneTwo(b);   // rules 148: lane two's too; rules 123: a store's own stock stays in the pile, at the goal
                        }
                        if (b.Wrecked) wrecks.Remove(b.Id);
                        DestroyBuilding(s, events, false);
                        return null;
                    }
                case Ids.KindBelt:
                    {
                        if (!BeltPieces.TryResolve(id, out int s)) return "no_target";
                        var mid = BeltPieces.items[s].Pos;
                        if (refund)
                        {
                            if (RefundElevator(s, id, mid)) { } else if (BeltPieces.items[s].Bridge) Refund(Tables.Belt.BridgeCost, 1f, id, mid);
                            else if (BeltPieces.items[s].Water) Refund(Tables.Belt.WaterCost, 1f, id, mid);
                            else { RefundTiles(1, id, mid); RefundBeltSteps(s, id, mid); }   // rules 131: its steps too
                        }
                        FreeBeltTile(s, refund, id, mid);
                        return null;
                    }
                case Ids.KindSplitter:
                    {
                        if (!Splitters.TryResolve(id, out int s)) return "no_target";
                        if (refund)
                        {
                            Refund(Tables.Belt.SplitterCost, 1f, id, Splitters.items[s].Pos);
                            for (int i = 0; i < Splitters.items[s].CrossCount; i++) AddToPile(Splitters.items[s].Crossing[i].Item, 1, id, Splitters.items[s].Pos);
                        }
                        FreeForkTile(s);
                        return null;
                    }
                case Ids.KindWall:
                    {
                        if (!Walls.TryResolve(id, out int s)) return "no_target";
                        ref Wall w = ref Walls.items[s];
                        if (refund)
                        {
                            var c = WallCost(w.Kind, w.From, w.To, out float scale);
                            Refund(c, scale, id, (w.From + w.To) * 0.5f);
                        }
                        Walls.slots.Free(s);
                        StructureChanged();
                        return null;
                    }
                case Ids.KindTrap: return RemoveTrap(id, refund, events);
                default:
                    return "not_removable";
            }
        }

        /// <summary>Enemies destroyed it: it stays as a ruin on the spot (same id, kind, place, rotation) with nothing inside.</summary>
        void WreckBuilding(int slot, EventBuffer events)
        {
            ref Building b = ref Buildings.items[slot];
            int burnt = b.BurnLeft > 0 ? 1 : 0;
            b.Wrecked = true;
            b.Rising = false;
            b.Hp = 0;
            EmptyStore(ref b, keep: false); Array.Clear(b.Stock, 0, b.Stock.Length);   // rules 123: a store's own stock is lost with it
            Array.Clear(b.Shots, 0, b.Shots.Length);
            Array.Clear(b.Out, 0, b.Out.Length);
            b.StockTotal = 0; b.OutTotal = 0; b.Ammo = -1; b.Recipe = -1; b.Progress = 0; b.Cooldown = 0; b.FrozenLeft = 0; b.BurnLeft = 0; b.BurnDps = 0; b.TargetId = 0; b.HoldFire = HoldFire.None;
            b.PendingDamage = 0; b.ExtractCarry = 0; b.FedPercent = 0;
            Stats.BuildingsLost++;
            if (Tables.Buildings[b.Kind].Role == BuildingRole.Tower) Stats.TowersLost++;
            wrecks.Add(b.Id);
            events.Add(CoreEvents.BuildingDestroyed, b.Id, b.Kind, burnt, 0, b.Pos);
            StructureChanged(fell: true);
        }

        /// <summary>Null when the ruin can be rebuilt (the caller pays the normal cost), otherwise the reason.</summary>
        public string CheckRebuild(int id)
        {
            if (!Buildings.TryResolve(id, out int s)) return "no_target";
            ref readonly Building b = ref Buildings.items[s];
            if (!b.Wrecked) return "not_a_ruin";
            // Rubble can be walked on: nothing goes up on top of an enemy standing there.
            for (int e = 0; e < Enemies.High; e++)
                if (Enemies.IsAlive(e) && InFoot(b, new Vec2(Enemies.x[e], Enemies.y[e]))) return "under_attack";
            return null;
        }

        /// <summary>Puts a ruin back up at full hit points, empty, with its old settings.</summary>
        public void Rebuild(int id)
        {
            if (!Buildings.TryResolve(id, out int s)) return;
            ref Building b = ref Buildings.items[s];
            if (!b.Wrecked) return;
            b.Wrecked = false;
            b.Hp = b.MaxHp;
            StartLight(ref b, Tick);
            Array.Clear(b.FedDelivered, 0, b.FedDelivered.Length);
            Array.Clear(b.FedPossible, 0, b.FedPossible.Length);
            wrecks.Remove(id);
            Stats.WrecksRebuilt++;
            StructureChanged();
        }

        void DestroyBuilding(int slot, EventBuffer events, bool byDamage)
        {
            ref Building b = ref Buildings.items[slot];
            if (b.NodeSlot >= 0 && Nodes.IsAlive(b.NodeSlot)) Nodes.items[b.NodeSlot].OccupiedBy = 0; EmptyStore(ref b, keep: false);   // rules 123: what a store still holds goes with it
            if (byDamage)
            {
                Stats.BuildingsLost++;
                events.Add(CoreEvents.BuildingDestroyed, b.Id, b.Kind, b.BurnLeft > 0 ? 1 : 0, 0, b.Pos);
            }
            Buildings.slots.Free(slot);
            StructureChanged();
        }

        /// <summary>Goes up by one every time a building, belt, splitter or wall is added, removed, wrecked or rebuilt.</summary>
        public int LayoutVersion { get; private set; }

        void LinksChanged() { linksDirty = true; LayoutVersion++; }
        /// <summary>
        /// 19 Nov night (design: so world can prove its drawn ground matches): every ramp tile, its centre, its level and its rise (0 at the foot,
        /// 1 at the top), in cell order. The ground is level plus rise on a ramp; two tiles are a cliff apart when Grid.CliffBetween says so.
        /// </summary>
        public void RampCells(List<(Vec2 at, int level, float rise)> into)
        {
            into.Clear();
            for (int c = 0; c < Grid.CellCount; c++) if (Grid.ramp[c]) into.Add((Grid.CellCentre(c), Grid.level[c], Grid.RampRise[c]));
        }

        /// <summary>The belt links worked out again next tick (the ground under them changed: tests, a map edit).</summary>
        internal void MarkLinksDirty() => LinksChanged();

        void FreeForkTile(int slot)
        {
            forkAt[Splitters.items[slot].Cell] = 0;
            Splitters.slots.Free(slot);
            LinksChanged();
        }

        /// <summary>Something went up or came down. fell: enemies broke it. A road that does not weigh what stands on it stays as it is then, so a battle does not rebuild the fields at every wall.</summary>
        internal void StructureChanged(bool fell = false)
        {
            LayoutVersion++;
            StampBuildingTiles();
            Grid.ClearBlockers();
            StampTrees();
            const float perHp = 1f; // the grid holds hit points; each field turns them into time
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Working(s)) continue; // a ruin is rubble: walked over, not a blocker
                ref readonly Building b = ref Buildings.items[s];
                if (Tables.Buildings[b.Kind].Role == BuildingRole.Merge) continue; // like a belt or a fork: walked over
                Grid.StampRect(FootMin(b), FootMax(b), b.Id, (int)(b.MaxHp * perHp));
            }
            // Walls stand on the edges between tiles.
            for (int s = 0; s < Walls.High; s++)
            {
                if (!Walls.IsAlive(s)) continue;
                ref readonly Wall w = ref Walls.items[s];
                Grid.StampEdge(w.Cell, w.North, w.Id, (int)(w.MaxHp * perHp), Tables.Walls[w.Kind].BeltsCross);
            }
            // Blocking units standing still (a soldier holding a gap) are obstacles too, worth their hit points.
            for (int i = 0; i < blockingCount; i++)
            {
                int c = blockingCells[i];
                if (Grid.blocker[c] == 0) { Grid.blocker[c] = blockingIds[i]; Grid.blockerCost[c] = blockingHp[i]; }
            }
            if (!fell || classSeeksWeakSpot.Contains(true) || (Rules >= RulesOxRoute && classCharger.Contains(true))) flowDirty = true;
            LinksChanged();
            structureVersion++;
        }

        // The blocking units as they stood at the last check, sorted by unit slot.
        int[] blockingCells, blockingIds, blockingHp, scratchCells;
        internal int blockingCount;   // internal: FTT-323 GarrisonNightTests reads it

        /// <summary>Once a second: if a blocking unit has stopped, moved or died since the last check, the obstacles are stamped again.</summary>
        void CheckBlockingUnits()
        {
            if (blockingCells == null)
            {
                int cap = Units.Capacity;
                blockingCells = new int[cap]; blockingIds = new int[cap]; blockingHp = new int[cap]; scratchCells = new int[cap];
            }
            int n = 0;
            bool changed = false;
            for (int s = 0; s < Units.High; s++)
            {
                if (!Units.IsAlive(s) || Units.special[s] || !Tables.Units[Units.kind[s]].Blocks || IsSoldier(Units.IdOf(s))) continue;   // FTT-323: a soldier never blocks the road
                if (Units.state[s] == (byte)UnitState.Walking) continue;
                int c = Grid.CellOf(Units.x[s], Units.y[s]);
                if (n >= blockingCount || blockingCells[n] != c || blockingIds[n] != Units.IdOf(s)) changed = true;
                scratchCells[n] = c;
                blockingIds[n] = Units.IdOf(s);
                blockingHp[n] = (int)Units.hp[s];
                n++;
            }
            if (n != blockingCount) changed = true;
            if (!changed) return;
            Array.Copy(scratchCells, blockingCells, n);
            blockingCount = n;
            StructureChanged();
        }

        /// <summary>Goes up every time the belt links are worked out again (after a layout change, at the next tick).</summary>
        public int LinkVersion { get; private set; }

        /// <summary>
        /// Marks the path cells under every standing tree (a blocking node kind with at least one item left and no camp on it): the cell
        /// holding its centre and any cell whose centre lies within its radius. A camp on it is a building, a blocker of its own.
        /// </summary>
        void StampTrees()
        {
            Array.Clear(Grid.tree, 0, Grid.tree.Length);
            treeCount = 0;
            if (Tables.BlockingNodeKinds.Length == 0) return;
            for (int s = 0; s < Nodes.High; s++)
            {
                if (!Nodes.IsAlive(s)) continue;
                ref readonly Node n = ref Nodes.items[s];
                if (!TreeStands(n)) continue;
                treeCount++;
                NodeBox(n.Pos, n.Radius, out int x0, out int y0, out int x1, out int y1);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                        if (NodeHolds(n.Pos, n.Radius, y * Grid.Width + x)) Grid.tree[y * Grid.Width + x] = true;
            }
        }

        /// <summary>
        /// A node holds the tile under its centre and every tile whose centre lies within its radius: a tree of radius 1 on a tile corner
        /// holds the four tiles round that corner.
        /// </summary>
        public bool NodeHolds(Vec2 pos, float radius, int cell) => Grid.CellOf(pos) == cell || Vec2.DistSq(Grid.CellCentre(cell), pos) <= radius * radius;

        /// <summary>The cells that may hold a node at pos (NodeHolds says which do), clamped to the map.</summary>
        void NodeBox(Vec2 pos, float radius, out int x0, out int y0, out int x1, out int y1)
        {
            x0 = Grid.CellX(pos.x - radius); x1 = Grid.CellX(pos.x + radius); y0 = Grid.CellY(pos.y - radius); y1 = Grid.CellY(pos.y + radius);
        }

        /// <summary>The smallest box round the cells a node at pos holds.</summary>
        void HeldBox(Vec2 pos, float radius, out int x0, out int y0, out int x1, out int y1)
        {
            NodeBox(pos, radius, out int bx0, out int by0, out int bx1, out int by1);
            x0 = bx1; y0 = by1; x1 = bx0; y1 = by0;
            for (int y = by0; y <= by1; y++)
                for (int x = bx0; x <= bx1; x++)
                    if (NodeHolds(pos, radius, y * Grid.Width + x)) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
        }

        /// <summary>Something built on any tile the node holds.</summary>
        bool BuiltOnNode(in Node n)
        {
            NodeBox(n.Pos, n.Radius, out int x0, out int y0, out int x1, out int y1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    if (NodeHolds(n.Pos, n.Radius, y * Grid.Width + x) && !TileEmpty(y * Grid.Width + x)) return true;
            return false;
        }

        int treeCount;

        /// <summary>A node kind that stands in the way (a tree).</summary>
        public bool Blocks(int nodeKind) => Array.IndexOf(Tables.BlockingNodeKinds, nodeKind) >= 0;

        bool TreeStands(in Node n)
        {
            if (n.Kind < 0 || n.Remaining < 1f || n.OccupiedBy != 0) return false;
            return Array.IndexOf(Tables.BlockingNodeKinds, n.Kind) >= 0;
        }

        /// <summary>Scale on every node's regrowth (the game sets it per period; 0: nothing grows).</summary>
        public float RegrowMultiplier = 1f;

        /// <summary>
        /// Once a second: nodes that regrow gain their second's worth, up to their most; a bare one that has one again says so. A stump with
        /// something built on its tile is gone. Groves fill their gaps. A tree back on its feet takes its tile at once, so nothing is laid there in the meantime.
        /// </summary>
        void StepRegrow(EventBuffer events)
        {
            bool grew = false;
            for (int s = 0; s < Nodes.High; s++)
            {
                if (!Nodes.IsAlive(s)) continue;
                ref Node n = ref Nodes.items[s];
                bool wasBare = n.Remaining < 1f; if (n.OccupiedBy != 0 && Rules >= RulesOnNode) continue;   // FTT-371: a node a gatherer stands on neither regrows nor goes; its gatherer pulls the next one
                if (wasBare && Blocks(n.Kind) && BuiltOnNode(n)) { RemoveNode(s, events); continue; }
                if (RegrowMultiplier <= 0 || n.RegrowPerSecond <= 0 || n.Remaining >= n.MaxAmount) continue;
                n.Remaining = Math.Min(n.MaxAmount, n.Remaining + n.RegrowPerSecond * RegrowMultiplier);
                // 23 Nov, rules 114 (the stuck leader: a tree grew back on the tile he stood on): it waits while one of ours or a monster stands there
                if (wasBare && n.Remaining >= 1f && Rules >= RulesClosedTile && Blocks(n.Kind) && SomeoneOnNode(n)) { n.Remaining = 0.99f; continue; }
                if (wasBare && n.Remaining >= 1f)
                {
                    events.Add(CoreEvents.NodeRegrown, n.Id, n.Item, 0, 0, n.Pos);
                    grew = grew || Blocks(n.Kind);
                }
            }
            if (RegrowMultiplier > 0 && StepGroves(events)) grew = true;
            if (grew) StructureChanged();
        }

        /// <summary>Trees a camp cleared when it went up (placing has no event buffer): the next tick says so.</summary>
        readonly List<(int id, int item, Vec2 pos)> clearedNodes = new List<(int, int, Vec2)>();

        /// <summary>The map as it starts says nothing about what it lost on the way: call after the pieces placed at load.</summary>
        public void ForgetClearedNodes() => clearedNodes.Clear();

        void SayClearedNodes(EventBuffer events)
        {
            for (int i = 0; i < clearedNodes.Count; i++) events.Add(CoreEvents.NodeRemoved, clearedNodes[i].id, clearedNodes[i].item, 0, 0, clearedNodes[i].pos);
            clearedNodes.Clear();
        }

        /// <summary>Takes a tree off the map: its tile is free at once, and its grove may sprout another later.</summary>
        public void TakeDownNode(int slot, EventBuffer events)
        {
            RemoveNode(slot, events);
            StructureChanged();
        }

        void RemoveNode(int slot, EventBuffer events)
        {
            ref readonly Node n = ref Nodes.items[slot];
            events.Add(CoreEvents.NodeRemoved, n.Id, n.Item, 0, 0, n.Pos);
            Nodes.slots.Free(slot);
        }

        // ----- groves -----

        // A grove is trees placed together. It holds the count it started with: a tree gone for good is replaced at one tree's regrowth
        // time, on a free tile touching one of its trees with wood, so a wood spreads back from its edge and never under what was built.

        readonly List<int> groveMost = new List<int>();
        readonly List<float> groveRate = new List<float>(), groveCarry = new List<float>();
        readonly List<Vec2> sproutSpots = new List<Vec2>();
        int[] groveTrees = new int[0];
        bool[] nodeOnTile;

        /// <summary>A new empty grove: its index for JoinGrove.</summary>
        public int AddGrove()
        {
            groveMost.Add(0); groveRate.Add(0); groveCarry.Add(0);
            groveTrees = new int[groveMost.Count];
            return groveMost.Count - 1;
        }

        /// <summary>At map load: this tree belongs to the grove, whose most and pace (its share of a tree's wood back per second) come from its trees.</summary>
        public void JoinGrove(int nodeId, int grove)
        {
            if (!Nodes.TryResolve(nodeId, out int s)) return;
            ref Node n = ref Nodes.items[s];
            n.Grove = grove;
            groveMost[grove]++;
            if (n.MaxAmount > 0) groveRate[grove] = n.RegrowPerSecond / n.MaxAmount;
        }

        /// <summary>True when a tree sprouted. A stump still counts toward the most, it grows back by itself; it just cannot seed a neighbour.</summary>
        bool StepGroves(EventBuffer events)
        {
            if (groveMost.Count == 0) return false;
            Array.Clear(groveTrees, 0, groveTrees.Length);
            for (int s = 0; s < Nodes.High; s++)
                if (Nodes.IsAlive(s) && Nodes.items[s].Grove >= 0) groveTrees[Nodes.items[s].Grove]++;
            bool sprouted = false, tilesKnown = false;
            for (int g = 0; g < groveMost.Count; g++)
            {
                if (groveTrees[g] >= groveMost[g] || groveTrees[g] == 0) { groveCarry[g] = 0; continue; }
                groveCarry[g] = Math.Min(1f, groveCarry[g] + groveRate[g] * RegrowMultiplier);
                if (groveCarry[g] < 1f) continue;
                if (!tilesKnown) { StampNodeTiles(); tilesKnown = true; }
                if (!Sprout(g, events)) continue;                // no room: it waits with its tree ready
                groveCarry[g] = 0;
                sprouted = true;
            }
            return sprouted;
        }

        void StampNodeTiles()
        {
            nodeOnTile = nodeOnTile ?? new bool[Grid.CellCount];
            Array.Clear(nodeOnTile, 0, nodeOnTile.Length);
            for (int s = 0; s < Nodes.High; s++)
                if (Nodes.IsAlive(s) && Nodes.items[s].Kind >= 0) MarkNodeTiles(Nodes.items[s].Pos, Nodes.items[s].Radius);
        }

        void MarkNodeTiles(Vec2 pos, float radius)
        {
            NodeBox(pos, radius, out int x0, out int y0, out int x1, out int y1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    if (NodeHolds(pos, radius, y * Grid.Width + x)) nodeOnTile[y * Grid.Width + x] = true;
        }

        /// <summary>Every tile a tree at pos would hold is free to sprout on, and inside the map.</summary>
        bool SproutFits(Vec2 pos, float radius)
        {
            if (!Grid.InMap(pos)) return false;
            NodeBox(pos, radius, out int x0, out int y0, out int x1, out int y1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    if (NodeHolds(pos, radius, y * Grid.Width + x) && !SproutFree(y * Grid.Width + x)) return false;
            return true;
        }

        /// <summary>
        /// A new tree one tree's width from a standing one of the grove (a tree of radius 1 holds 2 by 2 tiles, so it lands 2 tiles away,
        /// on the same corner grid), on ground where every tile it would hold is free and shutting them costs no road end its way.
        /// </summary>
        bool Sprout(int grove, EventBuffer events)
        {
            sproutSpots.Clear();
            int parent = -1;
            for (int s = 0; s < Nodes.High; s++)
            {
                if (!Nodes.IsAlive(s) || Nodes.items[s].Grove != grove || Nodes.items[s].Remaining < 1f) continue;
                parent = s;
                ref readonly Node t = ref Nodes.items[s];
                float step = Math.Max(1, (int)Math.Round(2f * t.Radius / Grid.CellSize)) * Grid.CellSize;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        var at = new Vec2(t.Pos.x + dx * step, t.Pos.y + dy * step);
                        bool seen = false;
                        for (int i = 0; i < sproutSpots.Count && !seen; i++) seen = Vec2.DistSq(sproutSpots[i], at) < 1e-4f;
                        if (!seen && SproutFits(at, t.Radius)) sproutSpots.Add(at);
                    }
            }
            if (parent < 0) return false;
            float radius = Nodes.items[parent].Radius;
            // A spot that would cost an open road end its way to the goal stays free, for now.
            int pick = -1;
            while (pick < 0 && sproutSpots.Count > 0)
            {
                int i = Rng.NextInt(sproutSpots.Count);
                HeldBox(sproutSpots[i], radius, out int x0, out int y0, out int x1, out int y1);
                if (RoadsHold(x0, y0, x1, y1)) pick = i;
                else sproutSpots.RemoveAt(i);
            }
            if (pick < 0) return false;
            var spot = sproutSpots[pick];
            ref readonly Node p = ref Nodes.items[parent];
            int id = AddNode(p.Kind, p.Item, spot, p.Radius, p.MaxAmount, p.Purity);
            Nodes.TryResolve(id, out int made);
            ref Node n = ref Nodes.items[made];
            n.RegrowPerSecond = p.RegrowPerSecond; n.MaxAmount = p.MaxAmount; n.SecondsPerItem = p.SecondsPerItem; n.Grove = grove;
            MarkNodeTiles(spot, n.Radius);
            events.Add(CoreEvents.NodeSprouted, id, n.Item, 0, 0, n.Pos);
            return true;
        }

        /// <summary>Ground with nothing on it: no node, nothing built, no wall on its edges, nobody of ours standing there.</summary>
        bool SproutFree(int cell)
        {
            if (nodeOnTile[cell] || !Buildable(cell) || !TileEmpty(cell)) return false;
            for (int side = 0; side < 4; side++)
            {
                int n = Neighbour(cell, side);
                if (n >= 0 && Grid.EdgeWall(cell, n) != 0) return false;
            }
            for (int s = 0; s < Units.High; s++)
                if (Units.IsAlive(s) && Grid.CellOf(new Vec2(Units.x[s], Units.y[s])) == cell) return false;
            return true;
        }

        /// <summary>Once a second: a tree cut down to nothing frees its ground (the flow fields are redone).</summary>
        void CheckTreesFelled()
        {
            if (Tables.BlockingNodeKinds.Length == 0 || Tick % SimTime.TicksPerSecond != 0) return;
            int standing = 0;
            for (int s = 0; s < Nodes.High; s++) if (Nodes.IsAlive(s) && TreeStands(Nodes.items[s])) standing++;
            if (standing != treeCount) StructureChanged();
        }

        /// <summary>Ground, or a lake while it is frozen: while it holds, the ice is ground and what is built on it stays.</summary>
        bool Buildable(int cell) => Grid.terrain[cell] == Grid.Ground || (Grid.terrain[cell] == Grid.FreezingWater && lakesFrozen);

        /// <summary>Where a plain belt may stand: buildable ground (no water since 8 Nov evening: water takes the water belt).</summary>
        bool BeltGround(int cell) => Buildable(cell);

        /// <summary>Why a belt tile cannot stand on this cell for its kind: a plain belt never on water ("water"), a water belt only on water, the shore tile at either end of its line excepted ("not_water"). Null when it may.</summary>
        string BeltWaterWhy(int cell, bool water, bool end)
        {
            bool wet = OpenWater(cell);
            if (!water) return wet ? "water" : null;
            if (wet) return null;
            return end && Buildable(cell) ? null : "not_water";
        }

        /// <summary>Water a shore building may stand half in: lake or river, not a ford.</summary>
        bool OpenWater(int cell) => (Grid.terrain[cell] == Grid.Water || Grid.terrain[cell] == Grid.FreezingWater) && !Grid.walkway[cell];

        /// <summary>Why a cell cannot be built on, in the player's words: rock, forest, or blocked (water).</summary>
        string Unbuildable(int cell) => Grid.terrain[cell] == Grid.Mountain ? "rock" : Grid.terrain[cell] == Grid.Forest ? "forest" : "blocked";

        public bool TakesInput(int kind)
        {
            var r = Tables.Buildings[kind].Role;
            return r == BuildingRole.Tower || r == BuildingRole.Refiner || r == BuildingRole.Storehouse || r == BuildingRole.Barracks || r == BuildingRole.Sink || r == BuildingRole.Merge;
        }

        public bool GivesOutput(int kind)
        {
            var r = Tables.Buildings[kind].Role;
            return r == BuildingRole.Extractor || r == BuildingRole.Refiner || r == BuildingRole.Merge || r == BuildingRole.Unloader || OwnStore(Tables.Buildings[kind]);   // rules 123: a store with its own stock gives
        }

        // ----- small geometry helpers -----

        static bool RectsOverlap(Vec2 aMin, Vec2 aMax, Vec2 bMin, Vec2 bMax)
            => aMin.x < bMax.x && aMax.x > bMin.x && aMin.y < bMax.y && aMax.y > bMin.y;

        static bool CircleRectOverlap(Vec2 c, float r, Vec2 min, Vec2 max)
        {
            float x = Math.Max(min.x, Math.Min(c.x, max.x)), y = Math.Max(min.y, Math.Min(c.y, max.y));
            float dx = c.x - x, dy = c.y - y;
            return dx * dx + dy * dy < r * r;
        }

        public static float DistPointSegment(Vec2 p, Vec2 a, Vec2 b)
        {
            var ab = b - a;
            float l2 = ab.LengthSq;
            if (l2 < 1e-8f) return Vec2.Dist(p, a);
            float t = ((p.x - a.x) * ab.x + (p.y - a.y) * ab.y) / l2;
            t = t < 0 ? 0 : (t > 1 ? 1 : t);
            return Vec2.Dist(p, new Vec2(a.x + ab.x * t, a.y + ab.y * t));
        }

    }
}
