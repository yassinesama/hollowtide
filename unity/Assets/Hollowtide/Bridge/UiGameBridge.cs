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
            var map = runner.Map;
            foreach (var n in map.Nodes)
                State.nodes.Add(new UiNode { id = State.nodes.Count + 1, kind = n.Kind, pos = new Vector2(n.X, n.Y), radius = n.Radius, remaining = n.Amount });
            for (int i = 0; i < map.Rifts.Count; i++)
                State.rifts.Add(new UiRift { id = i + 1, pos = new Vector2(map.Rifts[i].x, map.Rifts[i].y) });
        }

        // No instant answer from the stub: the ghost stays neutral and the real answer comes with Send.
        public bool TryCheck(UiCommand command, out UiResult result) { result = default; return false; }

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

            st.hearthfire.pos = new Vector2(s.HearthX, s.HearthY);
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

            int n = 0;
            var e = s.Enemies;
            for (int i = 0; i < e.High && n < st.enemies.Length; i++)
            {
                if (!e.Alive[i]) continue;
                st.enemies[n].id = (e.Generation[i] << 16) | i;
                st.enemies[n].kind = Name(sim.EnemyNames, e.Kind[i]);
                st.enemies[n].pos = new Vector2(e.X[i], e.Y[i]);
                st.enemies[n].hp = e.Hp01[i];
                st.enemies[n].maxHp = 1;
                n++;
            }
            st.enemyCount = n;
            st.unitCount = 0;
        }

        static string Name(IReadOnlyList<string> list, int i) => i >= 0 && i < list.Count ? list[i] : null;

        // The bar's catalog: shift-ui's names and colours, with costs read from content/buildings.json.
        public static UiCatalog MakeCatalog(IReadOnlyDictionary<string, string> content)
        {
            var c = HollowtideCatalog.Create();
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
            }
            return c;
        }
    }
}
