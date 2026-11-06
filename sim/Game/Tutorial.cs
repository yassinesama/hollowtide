using System;
using System.Collections.Generic;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    /// <summary>A named spot of tutorial.json in world units: a point with a radius, or a line (From to To) with a radius.</summary>
    public sealed class TutorialPlace
    {
        public Vec2 Pos, From, To;
        public float Radius;
        public bool IsLine;
        public bool Holds(Vec2 p) => (IsLine ? World.DistPointSegment(p, From, To) : Vec2.Dist(p, Pos)) <= Radius;
    }

    /// <summary>The pointer of one step, for the screen.</summary>
    public sealed class TutorialHelper
    {
        public string Kind, Text, TouchText, Place, Building, GhostAt, GhostLine, From, To;
    }

    public sealed class TutorialStep
    {
        public string Id, Icon, Text, TouchText;
        public float Seconds;
        /// <summary>The kinds the build bar shows on this step.</summary>
        public string[] Bar = new string[0];
        // What passes it.
        public string Trigger, Item, Kind, Place, Button;
        public int Count;
        // What follows: next, night, dawn or openRealGame.
        public string Do, ThenEnemy, ThenFrom, ThenText;
        public int ThenCount, ThenGroups = 1, WallBreakPercent, WallBreakGroup;
        public float SecondsApart;
        public TutorialHelper Helper;
    }

    /// <summary>content/tutorial.json, lengths turned into world units.</summary>
    public sealed class TutorialPlan
    {
        public string Name;
        public int Ring;
        public float SightRadius, NightMaxSeconds, DawnSeconds, HeroRespawnSeconds, StallSeconds;
        public bool CoreCanDie = true;
        public Dictionary<string, int> StartPile = new Dictionary<string, int>();
        public Prebuilt Prebuilt = new Prebuilt();
        public readonly Dictionary<string, TutorialPlace> Places = new Dictionary<string, TutorialPlace>();
        public readonly List<TutorialStep> Steps = new List<TutorialStep>();

        static Vec2 P(JToken t) => new Vec2((float)t[0] * GameContent.TileSize, (float)t[1] * GameContent.TileSize);

        public static TutorialPlan Read(JObject j)
        {
            var t = new TutorialPlan { Name = J.S(j, "name"), Ring = J.I(j, "ring", 0), SightRadius = J.F(j, "sightTiles", 10) * GameContent.TileSize };
            if (j["startPile"] is JObject pile) t.StartPile = J.ItemMap(pile);
            if (j["clock"] is JObject clock) { t.NightMaxSeconds = J.F(clock, "nightMaxSeconds", 45); t.DawnSeconds = J.F(clock, "dawnSeconds", 3); }
            if (j["rules"] is JObject rules)
            {
                t.CoreCanDie = J.B(rules, "coreCanDie", true);
                t.HeroRespawnSeconds = J.F(rules, "heroRespawnSeconds", 3);
                t.StallSeconds = J.F(rules, "stallSeconds", 20);
            }
            if (j["prebuilt"] is JObject pb)
            {
                if (pb["buildings"] is JArray bs) foreach (JObject b in bs) t.Prebuilt.Buildings.Add((J.S(b, "kind"), P(b["pos"]), J.I(b, "rotation", 0)));
                if (pb["splitters"] is JArray ss) foreach (JObject s in ss) t.Prebuilt.Splitters.Add((P(s["pos"]), J.I(s, "rotation", 0)));
                if (pb["belts"] is JArray bl)
                    foreach (var line in bl)
                    {
                        var pts = new List<Vec2>();
                        foreach (var pt in (JArray)line) pts.Add(P(pt));
                        t.Prebuilt.Belts.Add(pts);
                    }
            }
            if (j["places"] is JObject places)
                foreach (var kv in places.Properties())
                {
                    var o = (JObject)kv.Value;
                    var place = new TutorialPlace { Radius = J.F(o, "radius", 1) * GameContent.TileSize };
                    if (o["from"] != null) { place.IsLine = true; place.From = P(o["from"]); place.To = P(o["to"]); place.Pos = (place.From + place.To) * 0.5f; }
                    else place.Pos = P(o["pos"]);
                    t.Places[kv.Name] = place;
                }
            if (j["steps"] is JArray steps)
                foreach (JObject s in steps)
                {
                    var step = new TutorialStep { Id = J.S(s, "id"), Icon = J.S(s, "icon"), Text = J.S(s, "text"), TouchText = J.S(s, "touchText"), Seconds = J.F(s, "seconds", 0) };
                    if (s["bar"] is JArray bar) { step.Bar = new string[bar.Count]; for (int i = 0; i < bar.Count; i++) step.Bar[i] = (string)bar[i]; }
                    if (s["pass"] is JObject pass)
                    {
                        step.Trigger = J.S(pass, "trigger"); step.Item = J.S(pass, "item"); step.Kind = J.S(pass, "kind");
                        step.Place = J.S(pass, "place"); step.Button = J.S(pass, "button"); step.Count = J.I(pass, "count", 1);
                    }
                    if (s["then"] is JObject then)
                    {
                        step.Do = J.S(then, "do"); step.ThenEnemy = J.S(then, "enemy"); step.ThenFrom = J.S(then, "from"); step.ThenText = J.S(then, "text");
                        step.ThenCount = J.I(then, "count", 0); step.ThenGroups = J.I(then, "groups", 1); step.SecondsApart = J.F(then, "secondsApart", 0);
                        if (then["wallBreaks"] is JObject wb) { step.WallBreakPercent = J.I(wb, "percent", 50); step.WallBreakGroup = J.I(wb, "byGroup", 1); }
                    }
                    if (s["helper"] is JObject h)
                        step.Helper = new TutorialHelper
                        {
                            Kind = J.S(h, "kind"), Text = J.S(h, "text"), TouchText = J.S(h, "touchText"), Place = J.S(h, "place"), Building = J.S(h, "building"),
                            GhostAt = J.S(h, "ghostAt"), GhostLine = J.S(h, "ghostLine"), From = J.S(h, "from"), To = J.S(h, "to"),
                        };
                    t.Steps.Add(step);
                }
            return t;
        }
    }

    /// <summary>What the screen shows of the tutorial. Active false outside it.</summary>
    public sealed class TutorialView
    {
        public bool Active;
        /// <summary>Step index and how many there are.</summary>
        public int Step, Steps;
        public string Id, Text, Icon;
        /// <summary>The touch words for Text and HelperText. Empty when the content has none: the screen falls back to the plain ones.</summary>
        public string TouchText = "", TouchHelperText = "";
        /// <summary>The step just passed: true for about a second, for the tick mark, before the next one shows.</summary>
        public bool Done;
        /// <summary>No pass for stallSeconds: show the helper's text and pointer.</summary>
        public bool Stalled;
        /// <summary>The last action's words ("Night! ..."), until the next step passes.</summary>
        public string Say;
        /// <summary>The kinds the bar shows on this step.</summary>
        public string[] Bar = new string[0];
        /// <summary>The pointer: helper kind and text, the kind on the bar it points at, and the spot on the map (HasSpot), with Line for a wall.</summary>
        public string HelperKind, HelperText, BarKind;
        public bool HasSpot, IsLine;
        public Vec2 Spot, From, To;
        /// <summary>All done or skipped. WantsRealGame: the screen starts the first map at level 1 with the ladder.</summary>
        public bool Finished, WantsRealGame;
    }

    // The tutorial: steps from content, each passed by something the player really does, each followed by an action. There are no waves
    // and no clock: the day waits for the player, and a step starts the night.
    public sealed partial class Sim
    {
        internal TutorialPlan tutorial;
        int tutStep, tutHanded, tutStallTicks, tutDoneTicks, tutWaitTicks, tutNightTicks;
        string tutSay;
        bool tutHurtWall;
        bool tutFinished, tutWantsGame, tutButton;

        TutorialStep TutStep => tutStep < tutorial.Steps.Count ? tutorial.Steps[tutStep] : null;

        /// <summary>Runs in place of the calendar.</summary>
        void TutorialAfterStep()
        {
            if (phase == Phase.Night && ++tutNightTicks > tutorial.NightMaxSeconds * SimTime.TicksPerSecond) SetPhase(Phase.Day); // dawn burns whoever is left
            if (World.MarchTag != 0) WatchTheWall();
            if (tutFinished) return;
            var step = TutStep;
            if (step == null) { FinishTutorial(); return; }
            if (tutWaitTicks > 0) { tutWaitTicks--; return; }
            if (tutDoneTicks > 0)
            {
                if (--tutDoneTicks == 0) { Act(step); tutStep++; tutHanded = 0; tutStallTicks = 0; tutButton = false; }
                return;
            }
            tutStallTicks++;
            if (Passed(step) || AlreadyAhead(step)) tutDoneTicks = SimTime.TicksPerSecond;
        }

        /// <summary>The hero's unload landed. A step that waits for his wood at the core counts it here: events are for the screen and may drop.</summary>
        void TutorialHeardUnload(int item, int targetId)
        {
            if (tutorial == null || tutFinished || targetId != hearthfireId) return;
            var step = TutStep;
            if (step != null && step.Trigger == "handedToCore" && Content.Tables.Items[item] == step.Item) tutHanded++;
        }

        /// <summary>A walk step is only the way to the trees: a player who chopped other trees first is past it, not stuck on it.</summary>
        bool AlreadyAhead(TutorialStep s)
        {
            if (s.Trigger != "heroNear" || tutStep + 1 >= tutorial.Steps.Count) return false;
            var next = tutorial.Steps[tutStep + 1];
            return next.Trigger == "heroCarrying" && Passed(next);
        }

        bool Passed(TutorialStep s)
        {
            var place = s.Place != null && tutorial.Places.TryGetValue(s.Place, out var found) ? found : null;
            switch (s.Trigger)
            {
                case "heroNear": return place != null && place.Holds(heroPos);
                case "heroCarrying":
                    {
                        int item = Content.Tables.Items.Find(s.Item), slot = SlotHolding(item);
                        return slot >= 0 && slotCount[slot] >= s.Count;
                    }
                case "handedToCore": return tutHanded >= s.Count;
                case "buildingPlaced":
                    {
                        var b = World.Buildings;
                        for (int i = 0; i < b.High; i++)
                            if (b.IsAlive(i) && Content.Tables.Buildings[b.items[i].Kind].Name == s.Kind && (place == null || place.Holds(b.items[i].Pos))) return true;
                        return false;
                    }
                case "towerFed":
                    {
                        int fed = 0;
                        var b = World.Buildings;
                        for (int i = 0; i < b.High; i++)
                            if (b.IsAlive(i) && Content.Tables.Buildings[b.items[i].Kind].Name == s.Kind && b.items[i].Ammo >= 0) fed++;
                        return fed >= s.Count;
                    }
                case "enemiesDead": return World.PendingSpawns == 0 && WalkingEnemies() == 0;
                case "wallEdges":
                    {
                        int edges = 0;
                        var w = World.Walls;
                        for (int i = 0; i < w.High; i++)
                            if (w.IsAlive(i) && Content.Tables.Walls[w.items[i].Kind].Name == s.Kind && (place == null || place.Holds((w.items[i].From + w.items[i].To) * 0.5f))) edges++;
                        return edges >= s.Count;
                    }
                case "wallMended":
                    {
                        var w = World.Walls;
                        for (int i = 0; i < w.High; i++)
                            if (w.IsAlive(i) && w.items[i].Hp < w.items[i].MaxHp && (place == null || place.Holds((w.items[i].From + w.items[i].To) * 0.5f))) return false;
                        return true;
                    }
                case "buttonPressed": return tutButton;
                default: return false;
            }
        }

        void Act(TutorialStep s)
        {
            tutSay = s.ThenText;
            switch (s.Do)
            {
                case "night":
                    {
                        int enemy = Content.Tables.FindEnemy(s.ThenEnemy);
                        if (enemy < 0 || !tutorial.Places.TryGetValue(s.ThenFrom, out var from)) break;
                        tutNightTicks = 0;
                        tutHurtWall = s.WallBreakPercent > 0;
                        tutBreakPercent = s.WallBreakPercent;
                        SetPhase(Phase.Night);
                        int edge = tutHurtWall ? TargetEdge() : -1;
                        if (edge >= 0) { World.MarchTag = BreakerTag; World.MarchPoint = (World.Walls.items[edge].From + World.Walls.items[edge].To) * 0.5f; }
                        World.AddSpawnGroups(from.Pos, enemy, s.ThenCount, s.ThenGroups, s.SecondsApart, 1, s.WallBreakGroup - 1, BreakerTag);
                        events.Add((int)EventType.WaveStarted, 0, -1, s.ThenCount, 0, from.Pos);
                        break;
                    }
                case "dawn":
                    if (phase != Phase.Day) SetPhase(Phase.Day);
                    day++;
                    tutWaitTicks = (int)(tutorial.DawnSeconds * SimTime.TicksPerSecond);
                    World.MarchTag = 0;
                    if (tutHurtWall) HurtOneWall();                                            // the group fell before it got there
                    HealOtherEdges();
                    GiveMendingWood();
                    break;
                case "openRealGame":
                    FinishTutorial();
                    tutWantsGame = true;
                    break;
            }
        }

        int tutBreakPercent, tutHurtEdge = -1;
        const int BreakerTag = 2;

        /// <summary>The edge of the wall line nearest its middle, or -1.</summary>
        int TargetEdge()
        {
            string name = tutorial.Steps.Find(x => x.Trigger == "wallMended")?.Place;
            if (name == null) return -1;
            var place = tutorial.Places[name];
            var w = World.Walls;
            int best = -1;
            float bd = float.MaxValue;
            for (int i = 0; i < w.High; i++)
            {
                if (!w.IsAlive(i)) continue;
                var mid = (w.items[i].From + w.items[i].To) * 0.5f;
                if (!place.Holds(mid)) continue;
                float d = Vec2.Dist(mid, place.Pos);
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        /// <summary>The marked group reached the wall: it takes the hit now and they go on down the road.</summary>
        void WatchTheWall()
        {
            var e = World.Enemies;
            for (int s = 0; s < e.High; s++)
                if (e.IsAlive(s) && e.tag[s] == BreakerTag && Vec2.Dist(new Vec2(e.x[s], e.y[s]), World.MarchPoint) <= 2f)
                {
                    HurtOneWall();
                    World.MarchTag = 0;
                    return;
                }
        }

        void HurtOneWall()
        {
            tutHurtWall = false;
            int edge = TargetEdge();
            if (edge < 0) return;
            ref Wall wall = ref World.Walls.items[edge];
            wall.Hp = Math.Min(wall.Hp, wall.MaxHp * tutBreakPercent / 100f);
            tutHurtEdge = edge;
        }

        /// <summary>Dawn: the night's walkers break what stands on their road, so other edges may be hit too. The lesson is one edge to mend.</summary>
        void HealOtherEdges()
        {
            if (tutHurtEdge < 0) return;
            var w = World.Walls;
            for (int i = 0; i < w.High; i++) if (w.IsAlive(i) && i != tutHurtEdge) w.items[i].Hp = w.items[i].MaxHp;
        }

        /// <summary>Dawn: the hero gets the wood the wall takes, so the lesson is the mending and not the fetching.</summary>
        void GiveMendingWood()
        {
            if (tutHurtEdge < 0 || !World.Walls.IsAlive(tutHurtEdge)) return;
            ref Wall wall = ref World.Walls.items[tutHurtEdge];
            var kind = Content.Tables.Walls[wall.Kind];
            int need = (int)Math.Ceiling((wall.MaxHp - wall.Hp) / Math.Max(1f, kind.RepairPerItem));
            int slot = SlotFor(kind.RepairItem);
            if (slot >= 0) { slotItem[slot] = kind.RepairItem; slotCount[slot] = Math.Min(Content.Hero.StackMax, slotCount[slot] + need); }
            tutHurtEdge = -1;
        }

        void FinishTutorial()
        {
            if (tutFinished) return;
            tutFinished = true;
            events.Add((int)EventType.TutorialFinished, 0, 0, 0, 0, Map.Hearthfire);
        }

        Result DoTutorialEnd(bool apply)
        {
            if (tutorial == null) return Result.Fail("no_tutorial");
            if (!apply) return Result.Success;
            FinishTutorial();
            tutWantsGame = true;
            return Result.Success;
        }

        internal void FillTutorialView(TutorialView v)
        {
            v.Active = tutorial != null;
            if (tutorial == null) return;
            v.Finished = tutFinished;
            v.WantsRealGame = tutWantsGame;
            v.Steps = tutorial.Steps.Count;
            v.Step = tutStep;
            v.Done = tutDoneTicks > 0;
            v.Say = tutSay;
            v.Stalled = tutStallTicks > tutorial.StallSeconds * SimTime.TicksPerSecond;
            var s = TutStep;
            v.Id = s?.Id; v.Text = s?.Text; v.Icon = s?.Icon; v.TouchText = s?.TouchText ?? "";
            v.Bar = s?.Bar ?? v.Bar;
            var h = s?.Helper;
            v.HelperKind = h?.Kind; v.HelperText = h?.Text; v.TouchHelperText = h?.TouchText ?? ""; v.BarKind = h?.Building;
            if (h?.From != null && h.To != null && tutorial.Places.ContainsKey(h.From) && tutorial.Places.ContainsKey(h.To))
            {
                v.HasSpot = v.IsLine = true;
                v.From = PlacePos(h.From); v.To = PlacePos(h.To);
                v.Spot = (v.From + v.To) * 0.5f;
                return;
            }
            string name = h?.GhostLine ?? h?.GhostAt ?? h?.Place ?? h?.To;
            v.HasSpot = name != null && tutorial.Places.ContainsKey(name);
            if (!v.HasSpot) return;
            var p = tutorial.Places[name];
            v.Spot = PlacePos(name); v.IsLine = p.IsLine; v.From = p.From; v.To = p.To;
        }

        const string TowerPlace = "towerSpot", TowerKind = "arrow_tower";

        /// <summary>Where a named place is now: towerSpot follows the arrow tower once one stands (the nearest to it), wherever the player put it.</summary>
        internal Vec2 PlacePos(string name)
        {
            var at = tutorial.Places[name].Pos;
            if (name != TowerPlace) return at;
            var b = World.Buildings;
            Vec2 best = at;
            float bd = float.MaxValue;
            for (int i = 0; i < b.High; i++)
            {
                if (!World.Working(i) || Content.Tables.Buildings[b.items[i].Kind].Name != TowerKind) continue;
                float d = Vec2.DistSq(b.items[i].Pos, at);
                if (d < bd) { bd = d; best = b.items[i].Pos; }
            }
            return best;
        }

        /// <summary>In a tutorial with a night: where its enemies come from and their kind, the road the player must see. False otherwise.</summary>
        internal bool TutorialRoad(out Vec2 start, out int kind)
        {
            start = default; kind = -1;
            if (tutorial == null) return false;
            for (int i = 0; i < tutorial.Steps.Count; i++)
            {
                var s = tutorial.Steps[i];
                if (s.Do != "night" || s.ThenFrom == null || !tutorial.Places.TryGetValue(s.ThenFrom, out var from)) continue;
                start = from.Pos;
                kind = Content.Tables.FindEnemy(s.ThenEnemy);
                return true;
            }
            return false;
        }
    }
}
