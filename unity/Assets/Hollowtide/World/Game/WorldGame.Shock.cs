using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;
using System.Linq;

namespace Hollowtide.World
{
    // The shock (26 Nov, FTT-250, art's shock.json): a monster stunned by LIGHTNING (the rules' Effects.Shocked, never a stun arrow, never
    // a boss) flickers a blue glow, throws little bolts and sparks every flip, sized by its body height; and a lightning tower's zapped
    // shot (event ShotZapped) bursts in the air with a bolt from the tower, then its pieces fall as dust. No kind is named: the numbers are
    // the look table's "shock" block and each shot row's "zapped" block; a monster that needs it smaller says "shockSize" on its row.
    public sealed partial class WorldGame
    {
        public int ShockedDrawn { get; private set; }     // checks: monsters drawn shocked this frame
        public int ZapsDrawn { get; private set; }        // checks: zapped shots burst so far
        public static System.Action<Vector3> ZapBurst;    // checks: called the moment a zapped shot bursts, so a proof scene can stop the clock on that frame
        public Vector3 LastZapAt { get; private set; }    // checks: where in the air the last zapped shot burst (the pictures aim here)
        public int JoltsDrawn { get; private set; }       // checks: of the shocked ones, the short jolt (copper)
        readonly Dictionary<int, float> shockFlipAt = new Dictionary<int, float>();
        readonly Dictionary<int, bool> shockBright = new Dictionary<int, bool>();
        readonly List<int> shockGone = new List<int>();
        readonly List<Vector3> shockChain = new List<Vector3>();

        void ShockLooks(RenderSnapshot s)
        {
            if (WorldKit.JoltItem == null)
            {
                var itemNames = runner.Sim.ItemNames;
                var jolts = LookTable.Words(LookTable.Section("shock")?["jolt"], "items");
                WorldKit.JoltItem = item => item >= 0 && item < itemNames.Count && jolts.Contains(itemNames[item]);
            }
            ShockedDrawn = 0; JoltsDrawn = 0;
            var look = LookTable.Section("shock");
            if (look == null || CleanShot) { shockFlipAt.Clear(); return; }
            var en = s.Enemies;
            var body = look["body"];
            float flipEvery = LookTable.F(body, "flipSeconds", 0.07f);
            var kinds = runner.Sim.EnemyNames;
            foreach (var k in shockFlipAt.Keys) if (k >= en.High || !en.Alive[k] || (en.Effects[k] & (byte)Hollowtide.Core.Effects.Shocked) == 0) shockGone.Add(k);
            foreach (var k in shockGone) { shockFlipAt.Remove(k); shockBright.Remove(k); }
            shockGone.Clear();
            for (int i = 0; i < en.High; i++)
            {
                if (!en.Alive[i] || (en.Effects[i] & (byte)Hollowtide.Core.Effects.Shocked) == 0) continue;
                if (!FogRenderer.Revealed(s, en.X[i], en.Y[i])) continue;
                ShockedDrawn++;
                bool isJolt = WorldKit.IsJolt(en.ShockItem[i]);
                if (isJolt) JoltsDrawn++;
                string kind = en.Kind[i] >= 0 && en.Kind[i] < kinds.Count ? kinds[en.Kind[i]] : null;
                float height = 1.8f * LookTable.SizeShare(kind) * LookTable.F(LookTable.Row(kind), "shockSize", 1f);
                var foot = WorldKit.ToWorld(en.X[i], en.Y[i], 0f);
                bool fresh = !shockFlipAt.ContainsKey(i);
                if (fresh || Time.time >= shockFlipAt[i])
                {
                    shockFlipAt[i] = Time.time + flipEvery;
                    shockBright[i] = fresh || !shockBright[i];
                    ShockFlip(isJolt, foot, height);
                }
                // the glow under and round it, bright then dark with each flip
                marks.Now(GroundMarks.Kind.MoonGlow, foot + Vector3.up * 0.06f, 1.4f * height, shockBright[i] ? 0.9f : 0.35f);
            }
        }

        // One flip of a shocked body: a fresh set of little bolts (a short jolt has one) and sparks (a short jolt a few).
        void ShockFlip(bool isJolt, Vector3 foot, float height)
        {
            var look = LookTable.Section("shock"); var jolt = look["jolt"]; var arcs = look["arcs"]; var sparks = look["sparks"];
            int arcCount = Mathf.RoundToInt(LookTable.F(isJolt ? jolt : arcs, isJolt ? "arcs" : "count", 3f));
            int sparkCount = Mathf.RoundToInt(LookTable.F(isJolt ? jolt : sparks, isJolt ? "sparks" : "perFlip", 4f));
            if (!LookTable.Pair(arcs, "reach", out float reachLo, out float reachHi)) { reachLo = 0.25f; reachHi = 0.6f; }
            int zigs = Mathf.RoundToInt(LookTable.F(arcs, "zigs", 6f)); float jag = LookTable.F(arcs, "jag", 0.22f) * height;
            for (int a = 0; a < arcCount; a++)
            {
                var p0 = foot + new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(0.15f, 0.85f) * height, Random.Range(-0.3f, 0.3f));
                var dir = Random.onUnitSphere; dir.y = Mathf.Abs(dir.y) * 0.4f;
                var p1 = p0 + dir.normalized * Random.Range(reachLo, reachHi) * height;
                shockChain.Clear(); shockChain.Add(p0);
                for (int z = 1; z < zigs; z++) shockChain.Add(Vector3.Lerp(p0, p1, z / (float)zigs) + Random.insideUnitSphere * jag * 0.5f);
                shockChain.Add(p1);
                bolts?.Fire(shockChain);
            }
            for (int sp = 0; sp < sparkCount; sp++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                marks.Spawn(GroundMarks.Kind.Spark, foot + Vector3.up * Random.Range(0.2f, 0.9f) * height, 0.18f * height, 0.05f, LookTable.F(sparks, "sparkSeconds", 0.15f) * 2f,
                    0.2f, 0.1f, new Vector3(Mathf.Cos(ang), 0.6f, Mathf.Sin(ang)) * Random.Range(0.08f, 0.3f) * height * 6f);
            }
        }

        // A lightning tower shot a stone or a meteor out of the air (ShotZapped: Id the tower, Kind the projectile, X Y where it was).
        void Zapped(RenderSnapshot s, WorldEvent e)
        {
            if (e.Type != (int)Hollowtide.Game.EventType.ShotZapped || CleanShot) return;
            var names = runner.Sim.ProjectileNames;
            string shot = e.Kind >= 0 && e.Kind < names.Count ? names[e.Kind] : null;
            var z = LookTable.Shot(shot)?["zapped"];
            if (z == null) return;
            ZapsDrawn++;
            float height = LookTable.F(z, "height", 4f);
            var air = WorldKit.ToWorld(e.X, e.Y, height);
            var ground = WorldKit.ToWorld(e.X, e.Y, 0f);
            LastZapAt = air;
            ZapBurst?.Invoke(air);
            shockChain.Clear();
            var from = TowerTop(s, e.Id, e.X, e.Y); var to = air;
            shockChain.Add(from);
            for (int k = 1; k < 6; k++) shockChain.Add(Vector3.Lerp(from, to, k / 6f) + Random.insideUnitSphere * 0.35f);
            shockChain.Add(to);
            bolts?.Fire(shockChain);
            var burst = z["burst"];
            float flash = LookTable.F(burst, "flash", 0.5f);
            Flash(air, LookTable.Colour(burst?["flashColour"], Color.white), LookTable.F(z, "flashSeconds", 0.08f) * 2f);
            marks.Spawn(GroundMarks.Kind.FireBurst, air, flash, flash * 2.2f, 0.35f, 0.35f, 0.3f);
            int pieces = Mathf.RoundToInt(LookTable.F(burst, "pieces", 6f)); float spread = LookTable.F(burst, "spread", 1.5f);
            for (int p = 0; p < pieces; p++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                marks.Spawn(GroundMarks.Kind.Chip, air, 0.3f * LookTable.F(z, "pieceScale", 1f) + 0.2f, 0.25f, 1.1f, 0f, 0.4f,
                    new Vector3(Mathf.Cos(ang), 0.5f, Mathf.Sin(ang)) * spread, -height * 0.9f);
            }
            int embers = Mathf.RoundToInt(LookTable.F(burst, "embers", LookTable.F(burst, "dust", 0f)));
            for (int m = 0; m < embers; m++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                marks.Spawn(GroundMarks.Kind.Star, air, 0.14f, 0.05f, 0.5f, 0.2f, 0.3f, new Vector3(Mathf.Cos(ang), Random.Range(0.2f, 1f), Mathf.Sin(ang)) * spread * 1.2f);
            }
            var land = z["land"];
            float dust = LookTable.F(land, "dustSize", 0.25f);
            for (int d = 0; d < Mathf.RoundToInt(LookTable.F(land, "dustPuffs", 1f)); d++)
                marks.Spawn(GroundMarks.Kind.DustRing, ground + Vector3.up * 0.05f, dust, dust * 3f, LookTable.F(land, "stays", 2f) * 0.5f, 0.6f, 0.5f);
        }
    }
}
