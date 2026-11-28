using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "archerground" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_archerground = Scene("archerground", "maps/test-flat-arena", "proof", "-", "-", p => p.ArcherGroundScene());

        // archerground (23 Nov, design: the smallest scene for the blue archer's crossbow under the ground, before any more fixes): one
        // red and one blue archer on flat ground, 20 m out, a stone wall and a sawmill 7 m ahead of them to shoot at (so they stand,
        // aim and reload). Each is measured 8 s as a LIVE body (camera close) and 8 s as the BAKED crowd body (camera far): every
        // frame, each drawn part's deepest point under the ground, kept per kind, path and part. The log says which part, which
        // path, how deep. The check: nothing deeper than 2 cm.
        IEnumerator ArcherGroundScene()
        {
            // parade limit: 120
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugHeroGodMode { on = true }, "hero immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugBuildRadius { tiles = 60f }, "radius");
            foreach (var it in new[] { "wood", "plank", "stone", "block", "iron" }) Send(new DebugGive { item = it, count = 9000 }, it);
            yield return new WaitForSeconds(0.5f);
            var names = runner.Sim.EnemyNames;
            int red = -1, blue = -1; for (int i = 0; i < names.Count; i++) { if (names[i] == "bone_archer") red = i; if (names[i] == "bone_archer_blue") blue = i; }
            Check("both archers in this run", red >= 0 && blue >= 0, $"red {red}, blue {blue}");
            if (red < 0 || blue < 0) yield break;
            // Flat ground: the first spot 18 to 30 m out whose 12 m square varies under 5 cm.
            float hx = Cur.HearthX, hy = Cur.HearthY; Vector2 spot = default; bool flat = false; Vector2 dir = default;
            foreach (var d in new[] { new Vector2(1, 0), new Vector2(-1, 0), new Vector2(0, 1), new Vector2(0, -1), new Vector2(0.7f, 0.7f), new Vector2(-0.7f, 0.7f), new Vector2(0.7f, -0.7f), new Vector2(-0.7f, -0.7f) })
                for (float r = 18f; r <= 30f && !flat; r += 4f)
                {
                    var c = new Vector2(hx, hy) + d * r; float lo = 1e9f, hi = -1e9f;
                    for (float ox = -6f; ox <= 6f; ox += 1f) for (float oy = -6f; oy <= 6f; oy += 1f) { float g = Ground.At(c.x + ox, c.y + oy); lo = Mathf.Min(lo, g); hi = Mathf.Max(hi, g); }
                    if (hi - lo < 0.05f) { spot = c; dir = d; flat = true; }
                }
            Check("flat ground found", flat, flat ? $"({spot.x:0}, {spot.y:0})" : "none 18 to 30 m out");
            if (!flat) yield break;
            // Something for each to shoot at, between them and the fire: a stone wall for the blue, a sawmill for the red.
            var ahead = spot - dir * 7f; var side = new Vector2(-dir.y, dir.x);
            Send(new PlaceWall { kind = "stone", from = ahead + side * 1f, to = ahead + side * 4f }, "wall");
            Send(new PlaceBuilding { kind = "sawmill", pos = RealSim.SnapBuilding(ahead - side * 3f, 3f), byPlayer = true }, "sawmill");
            yield return new WaitForSeconds(6f);
            Spawn("bone_archer", (spot - side * 2f).x, (spot - side * 2f).y, 1, 1f);
            Spawn("bone_archer_blue", (spot + side * 2f).x, (spot + side * 2f).y, 1, 1f);
            yield return new WaitForSeconds(1f);
            var rig = WorldGame.Current.Rig; rig.Locked = false;
            var worst = new Dictionary<string, (float deep, string part)>();
            var parts = new List<(Mesh mesh, Matrix4x4 place)>(); var vs = new List<Vector3>();
            foreach (var (path, distance) in new[] { ("live", 8f), ("baked", 70f) })
            {
                rig.Jump(WorldKit.ToWorld(spot.x, spot.y), distance);
                for (float t0 = Time.time; Time.time - t0 < 8f; )
                {
                    FrameCap.Stir();
                    var en = Cur.Enemies;
                    for (int s = 0; s < en.High; s++)
                    {
                        if (!en.Alive[s] || (en.Kind[s] != red && en.Kind[s] != blue)) continue;
                        EnemyPresence.EnemyParts(s, parts);
                        string who = (en.Kind[s] == red ? "red" : "blue") + " " + path + (parts.Count > 1 ? "" : " (one mesh)");
                        for (int i = 0; i < parts.Count; i++)
                        {
                            var (pm, pl) = parts[i]; if (pm == null || !pm.isReadable) continue;
                            pm.GetVertices(vs); float under = float.MinValue;
                            foreach (var v in vs) { var w = pl.MultiplyPoint3x4(v); under = Mathf.Max(under, Ground.At(w.x, w.z) - w.y); }
                            string pn = i < EnemyPresence.PartNames.Count ? EnemyPresence.PartNames[i] : "the baked body";
                            if (!worst.TryGetValue(who, out var was) || under > was.deep) worst[who] = (under, pn);
                        }
                    }
                    yield return null;
                }
            }
            var lines = new List<string>(); float deepest = 0f;
            foreach (var kv in worst) { lines.Add($"{kv.Key}: {kv.Value.part} {kv.Value.deep * 100f:+0;-0} cm"); deepest = Mathf.Max(deepest, kv.Value.deep); }
            // Parked 23 Nov (his words: "Just park it for now."): a report, not a check, until the crossbow work is taken up again.
            Debug.Log($"parade {scene}: REPORT, not a check: each archer, live and baked, deepest part under the ground: " + string.Join("; ", lines));
            yield return PhotoAround(ShotDir("archerground"), "pair", WorldKit.ToWorld(spot.x, spot.y) + Vector3.up * 0.6f, 6f);
        }
    }
}
