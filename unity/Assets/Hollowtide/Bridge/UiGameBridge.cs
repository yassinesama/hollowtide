using System;
using System.Collections.Generic;
using Hollowtide.UI;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Hollowtide.Bridge
{
    // The UI's door into the game (IUiGame, defined by shift-ui in UI/Scripts/UiModel.cs).
    // Refresh() fills the UI's state in place from the current snapshot once per frame; Send passes
    // a command to the sim through the runner and calls back on the main thread with the answer.
    public sealed class UiGameBridge : IUiGame
    {
        readonly SimRunner runner;
        public UiState State { get; } = new UiState();

        public UiGameBridge(SimRunner runner)
        {
            this.runner = runner;
            FillStatic();
        }

        void FillStatic()
        {
            State.nodes.Clear(); State.rifts.Clear(); State.buildings.Clear(); State.belts.Clear();
            State.enemyCount = 0; State.unitCount = 0;
            var map = runner.Map;
            foreach (var n in map.Nodes)
                State.nodes.Add(new UiNode { id = n.SimId != 0 ? n.SimId : State.nodes.Count + 1, kind = n.Kind, pos = new Vector2(n.X, n.Y), radius = n.Radius, remaining = n.Amount });
            for (int i = 0; i < map.Rifts.Count; i++)
                State.rifts.Add(new UiRift { id = i + 1, pos = new Vector2(map.Rifts[i].x, map.Rifts[i].y) });
        }

        // An instant answer is only safe when the sim is not ticking on another thread (the web build).
        // On desktop the ghost stays neutral and the real answer comes with Send.
        public bool TryCheck(UiCommand command, out UiResult result)
        {
            result = default;
            if (runner.IsThreaded || runner.Sim == null) return false;
            bool ok = runner.Sim.Check(command, out var reason);
            result = new UiResult { ok = ok, reason = reason };
            return true;
        }

        // Play again: a fresh run on the same map with a new seed, then the UI clears itself.
        public void Restart(Action done)
        {
            runner.Restart(runner.Seed + 1, () => { FillStatic(); done?.Invoke(); });
        }

        public void Send(UiCommand command, Action<UiResult> done)
        {
            if (command is SetSpeed sp) runner.SetSpeed(sp.speed);
            runner.Send(command, (ok, reason) => done?.Invoke(new UiResult { ok = ok, reason = reason }));
        }

        // Called once per frame by the Main scene, after the runner took its snapshot for the frame.
        public void Refresh()
        {
            var s = runner.Cur;
            var sim = runner.Sim;
            var st = State;
            st.clock.day = s.Day;
            st.clock.phase = (UiPhase)s.Phase;
            st.clock.secondsLeftInPhase = s.SecondsLeftInPhase;
            st.clock.season = (UiSeason)s.Season;
            st.result = (UiRunResult)s.Outcome;

            var names = sim.ItemNames;
            for (int i = 0; i < names.Count && i < s.Pile.Length; i++) st.pile[names[i]] = s.Pile[i];

            st.hearthfire.id = s.HearthId;
            st.hearthfire.pos = new Vector2(s.HearthX, s.HearthY);
            var h = st.hero;
            h.pos = new Vector2(s.HeroX, s.HeroY);
            h.hp = s.HeroHp01; h.maxHp = 1;
            h.weapon = (UiWeapon)s.HeroWeapon;
            h.stackItem = s.HeroStackCount > 0 ? Name(names, s.HeroStackItem) : null;
            h.stackCount = s.HeroStackCount;
            h.stackMax = s.HeroStackMax;
            h.dead = s.HeroState == 6;
            h.respawnIn = s.HeroRespawnIn;
            h.leadingUnits = s.HeroLeading;
            st.hearthfire.level = s.HearthLevel;
            st.hearthfire.lit = s.HearthLit;

            while (st.buildings.Count < s.BuildingCount) st.buildings.Add(new UiBuilding());
            if (st.buildings.Count > s.BuildingCount) st.buildings.RemoveRange(s.BuildingCount, st.buildings.Count - s.BuildingCount);
            for (int i = 0; i < s.BuildingCount; i++)
            {
                var b = st.buildings[i];
                b.id = s.BuildingId[i];
                b.kind = Name(sim.BuildingNames, s.BuildingKind[i]);
                b.pos = new Vector2(s.BuildingX[i], s.BuildingY[i]);
                b.rotation = s.BuildingRotation[i];
                b.maxHp = 1; b.hp = s.BuildingHp01[i];
                b.hasHopper = s.BuildingHopperMax[i] > 0;
                b.hopper.count = s.BuildingHopper[i];
                b.hopper.item = s.BuildingHopper[i] > 0 ? Name(names, s.BuildingHopperItem[i]) : null;
                b.fedPercent = s.BuildingFed[i];
                b.hopper.max = s.BuildingHopperMax[i];
                b.progress = s.BuildingProgress[i];
            }

            while (st.belts.Count < s.BeltCount) st.belts.Add(new UiBelt());
            if (st.belts.Count > s.BeltCount) st.belts.RemoveRange(s.BeltCount, st.belts.Count - s.BeltCount);
            for (int i = 0; i < s.BeltCount; i++)
            {
                st.belts[i].id = i + 1;
                st.belts[i].from = new Vector2(s.BeltFromX[i], s.BeltFromY[i]);
                st.belts[i].to = new Vector2(s.BeltToX[i], s.BeltToY[i]);
            }

            // Only what the fog shows reaches the UI, so no health bar, alarm or name can appear over a
            // body the world does not draw (the same fog bytes the world renderers test).
            int n = 0;
            var e = s.Enemies;
            for (int i = 0; i < e.High && n < st.enemies.Length; i++)
            {
                if (!e.Alive[i] || !Visible(s, e.X[i], e.Y[i])) continue;
                st.enemies[n].id = (e.Generation[i] << 20) | (1 << 16) | i;   // the sim's id layout: generation, kind 1 (enemy), slot
                st.enemies[n].kind = Name(sim.EnemyNames, e.Kind[i]);
                st.enemies[n].pos = new Vector2(e.X[i], e.Y[i]);
                st.enemies[n].hp = e.Hp01[i];
                st.enemies[n].maxHp = 1;
                n++;
            }
            st.enemyCount = n;
            n = 0;
            var u = s.Units;
            for (int i = 0; i < u.High && n < st.units.Length; i++)
            {
                if (!u.Alive[i]) continue;
                st.units[n].id = (u.Generation[i] << 20) | (3 << 16) | i;   // kind 3 (unit)
                st.units[n].kind = Name(sim.UnitNames, u.Kind[i]);
                st.units[n].pos = new Vector2(u.X[i], u.Y[i]);
                st.units[n].hp = u.Hp01[i];
                st.units[n].maxHp = 1;
                n++;
            }
            st.unitCount = n;
        }

        // Is this sim point revealed by the fog? One test for the world and the UI layer.
        public static bool Visible(RenderSnapshot s, float x, float y)
        {
            if (s.FogWidth == 0) return true;
            int cx = (int)((x - s.FogOriginX) / s.FogCell), cy = (int)((y - s.FogOriginY) / s.FogCell);
            if (cx < 0 || cy < 0 || cx >= s.FogWidth || cy >= s.FogHeight) return false;
            return s.Fog[cy * s.FogWidth + cx] != 0;
        }

        static string Name(IReadOnlyList<string> list, int i) => i >= 0 && i < list.Count ? list[i] : null;

        // The bar's catalog: shift-ui's names and colours, with costs read from content/buildings.json.
        public static UiCatalog MakeCatalog(IReadOnlyDictionary<string, string> content, int maxRing = int.MaxValue)
        {
            var c = HollowtideCatalog.Create();
            c.maxRing = maxRing;
            if (!content.TryGetValue("buildings", out var text)) return c;
            var b = JObject.Parse(text);
            foreach (var row in c.rows)
            {
                JToken spec = b[row.kind];
                if (spec == null && b["walls"] != null) spec = b["walls"][row.kind];
                if (spec == null) continue;
                var cost = spec["cost"] ?? spec["costPerMetre"];
                if (cost is JObject co)
                {
                    row.cost.Clear();
                    foreach (var p in co.Properties()) row.cost[p.Name] = (int)p.Value;
                    row.costIsPerMetre = spec["costPerMetre"] != null && spec["cost"] == null;
                }
                if (spec["size"] != null) row.size = (float)spec["size"];
                // The ring the row belongs to; walls carry it per kind, the rest at the top level.
                if (spec["ring"] != null) row.ring = (int)spec["ring"];
                else if (b["walls"]?["ring"] != null) row.ring = (int)b["walls"]["ring"];
            }
            return c;
        }
    }
}
