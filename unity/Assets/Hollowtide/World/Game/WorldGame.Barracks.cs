using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // 27 Nov (FTT-310, his "the barracks shows how many are inside by day, the doors open when they go out, the bell rings when they go to a
    // monster"): a barracks whose look row has a "garrisonLook" block shows its garrison from the rules' own picture (snapshot
    // BuildingGarrisonUnit and BuildingGarrisonInside per entry, BuildingDoorOpen, BuildingBellRinging; nothing is worked out here):
    //   counts: "prefix:unit, ..." each part of the model whose name starts with the prefix (numbered 01, 02 ...) shows while its number is
    //          within the count of that unit inside (a shield for each warrior, a bow for each archer, a lantern for each mage);
    //   doors: "part:degrees, ..." open about their hinge while a soldier goes in or out, shut when none, over "openSeconds";
    //   wheels: "prefix:degrees a second" turn while the doors move or stand open;
    //   bell:  "part:degrees:swings a second" swings while the night call is on.
    // No kind is named: the words are the row's.
    public sealed partial class WorldGame
    {
        sealed class GarrisonTemplate { public string[] WallPrefix, WallUnit, DoorName, WheelPrefix; public float[] DoorDeg; public float WheelRate, BellDeg, BellRate, OpenSeconds; public string Bell; }
        sealed class GarrisonParts
        {
            public Transform Root; public Transform[][] Walls; public int[] WallKind;
            public Transform[] Doors; public Quaternion[] DoorRest; public Transform[] Wheels; public Quaternion[] WheelRest; public Transform Bell; public Quaternion BellRest;
            public float Open, WheelAngle, BellAmp;
        }

        readonly Dictionary<int, GarrisonTemplate> garrisonTemplates = new Dictionary<int, GarrisonTemplate>();   // by building kind index; null: this kind has none
        readonly Dictionary<int, GarrisonParts> garrisonParts = new Dictionary<int, GarrisonParts>();           // by building id
        static readonly bool newRunBarracks = PerRun(w => { w.garrisonTemplates.Clear(); w.garrisonParts.Clear(); });
        public int GarrisonWallsShown { get; private set; }   // checks: wall parts showing this frame, all barracks

        // checks: how many wall parts of this unit show on this barracks, how far its doors are open (0 to 1), how far its bell swings (0 to 1)
        public int WallShown(int buildingId, string unit)
        {
            if (!garrisonParts.TryGetValue(buildingId, out var g) || !garrisonTemplates.TryGetValue(KindOfBuilding(buildingId), out var t)) return -1;
            int shown = 0;
            for (int w = 0; w < g.Walls.Length; w++)
                if (t.WallUnit[w] == unit) foreach (var part in g.Walls[w]) if (part != null && part.gameObject.activeSelf) shown++;
            return shown;
        }
        public float DoorsOpen(int buildingId) => garrisonParts.TryGetValue(buildingId, out var g) ? g.Open : -1f;
        public float BellSwing(int buildingId) => garrisonParts.TryGetValue(buildingId, out var g) ? g.BellAmp : -1f;
        int KindOfBuilding(int id) { var s = SimRunner.Instance != null ? SimRunner.Instance.Cur : null; if (s == null) return -1; for (int i = 0; i < s.BuildingCount; i++) if (s.BuildingId[i] == id) return s.BuildingKind[i]; return -1; }

        GarrisonTemplate TemplateOf(int kind, IReadOnlyList<string> names)
        {
            if (garrisonTemplates.TryGetValue(kind, out var have)) return have;
            GarrisonTemplate t = null;
            var block = kind >= 0 && kind < names.Count ? LookTable.Building(names[kind])?["garrisonLook"] : null;
            if (block != null)
            {
                t = new GarrisonTemplate { WheelRate = LookTable.F(block, "wheelRate", 180f), OpenSeconds = Mathf.Max(0.1f, LookTable.F(block, "openSeconds", 0.5f)), BellDeg = LookTable.F(block, "bellDegrees", 25f), BellRate = LookTable.F(block, "bellRate", 5f), Bell = LookTable.S(block, "bell") };
                SplitPairs(LookTable.S(block, "counts"), out t.WallPrefix, out t.WallUnit);
                SplitPairs(LookTable.S(block, "doors"), out t.DoorName, out var deg);
                t.DoorDeg = new float[deg.Length];
                for (int i = 0; i < deg.Length; i++) float.TryParse(deg[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out t.DoorDeg[i]);
                t.WheelPrefix = new[] { LookTable.S(block, "wheels") };
            }
            garrisonTemplates[kind] = t;
            return t;
        }

        static void SplitPairs(string word, out string[] left, out string[] right)
        {
            var l = new List<string>(); var r = new List<string>();
            if (word != null) foreach (var one in word.Split(',')) { var bits = one.Trim().Split(':'); if (bits.Length >= 2) { l.Add(bits[0]); r.Add(bits[1]); } }
            left = l.ToArray(); right = r.ToArray();
        }

        static Transform[] NumberedParts(Transform root, string prefix)
        {
            var found = new List<Transform>();
            if (!string.IsNullOrEmpty(prefix)) foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith(prefix)) found.Add(t);
            found.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return found.ToArray();
        }

        GarrisonParts PartsOf(int id, Transform root, GarrisonTemplate t, IReadOnlyList<string> units)
        {
            if (garrisonParts.TryGetValue(id, out var g) && g.Root == root) return g;
            g = new GarrisonParts { Root = root, Walls = new Transform[t.WallPrefix.Length][], WallKind = new int[t.WallPrefix.Length] };
            for (int w = 0; w < t.WallPrefix.Length; w++)
            {
                g.Walls[w] = NumberedParts(root, t.WallPrefix[w]);
                g.WallKind[w] = -1;
                for (int u = 0; u < units.Count; u++) if (units[u] == t.WallUnit[w]) g.WallKind[w] = u;
            }
            g.Doors = new Transform[t.DoorName.Length]; g.DoorRest = new Quaternion[t.DoorName.Length];
            for (int d = 0; d < g.Doors.Length; d++) { g.Doors[d] = Oak.Find(root, t.DoorName[d]); if (g.Doors[d] != null) g.DoorRest[d] = g.Doors[d].localRotation; }
            g.Wheels = NumberedParts(root, t.WheelPrefix[0]); g.WheelRest = new Quaternion[g.Wheels.Length];
            for (int w = 0; w < g.Wheels.Length; w++) g.WheelRest[w] = g.Wheels[w].localRotation;
            g.Bell = t.Bell != null ? Oak.Find(root, t.Bell) : null; if (g.Bell != null) g.BellRest = g.Bell.localRotation;
            garrisonParts[id] = g;
            return g;
        }

        void ShowGarrisons(RenderSnapshot cur)
        {
            GarrisonWallsShown = 0;
            if (cur.BuildingGarrisonUnit == null || cur.BuildingGarrisonUnit.Length == 0) return;
            var names = runner.Sim.BuildingNames; var units = runner.Sim.UnitNames;
            float dt = Time.deltaTime;
            for (int i = 0; i < cur.BuildingCount; i++)
            {
                if (cur.BuildingWrecked[i]) continue;
                var t = TemplateOf(cur.BuildingKind[i], names);
                if (t == null) continue;
                var root = buildings.Find(cur.BuildingId[i]);
                if (root == null) continue;
                var g = PartsOf(cur.BuildingId[i], root, t, units);
                GarrisonWallsShown += ShowWalls(cur, i, g);
                MoveDoors(cur, i, g, t, dt);
            }
        }

        // The counting wall: the first parts of each row, as many as the rules say are inside of that unit.
        static int ShowWalls(RenderSnapshot cur, int b, GarrisonParts g)
        {
            int shown = 0;
            for (int w = 0; w < g.Walls.Length; w++)
            {
                int inside = 0;
                for (int e = 0; e < RenderSnapshot.MaxGarrison; e++)
                    if (g.WallKind[w] >= 0 && cur.BuildingGarrisonUnit[b * RenderSnapshot.MaxGarrison + e] == g.WallKind[w]) inside += cur.BuildingGarrisonInside[b * RenderSnapshot.MaxGarrison + e];
                for (int n = 0; n < g.Walls[w].Length; n++)
                {
                    bool on = n < inside;
                    if (g.Walls[w][n] != null && g.Walls[w][n].gameObject.activeSelf != on) g.Walls[w][n].gameObject.SetActive(on);
                    if (on) shown++;
                }
            }
            return shown;
        }

        // The doors open while the rules say a soldier is at them, the wheels turn while they move or stand open, the bell swings in the night call.
        static void MoveDoors(RenderSnapshot cur, int b, GarrisonParts g, GarrisonTemplate t, float dt)
        {
            g.Open = Mathf.MoveTowards(g.Open, cur.BuildingDoorOpen[b] ? 1f : 0f, dt / t.OpenSeconds);
            for (int d = 0; d < g.Doors.Length; d++)
                if (g.Doors[d] != null) g.Doors[d].localRotation = Quaternion.AngleAxis(t.DoorDeg[d] * g.Open, Vector3.up) * g.DoorRest[d];
            if (g.Open > 0.01f) g.WheelAngle = Mathf.Repeat(g.WheelAngle + t.WheelRate * dt, 360f);
            for (int w = 0; w < g.Wheels.Length; w++) g.Wheels[w].localRotation = g.WheelRest[w] * Quaternion.AngleAxis((w % 2 == 0 ? 1f : -1f) * g.WheelAngle, Vector3.forward);
            g.BellAmp = Mathf.MoveTowards(g.BellAmp, cur.BuildingBellRinging[b] ? 1f : 0f, dt * 2f);
            if (g.Bell != null) g.Bell.localRotation = g.BellRest * Quaternion.AngleAxis(t.BellDeg * g.BellAmp * Mathf.Sin(Time.time * t.BellRate * Mathf.PI * 2f), Vector3.right);
        }
    }
}
