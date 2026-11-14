using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.UI
{
    // The real wall pieces under the wall ghost: shift-world's maker (WorldGame.MakeWallLook) lays the
    // exact pieces for one line (palisade, plank, stone with merlons, a gate per material), and the
    // ghost's see through tint stays drawn over them. A line keeps its pieces while it stays on screen;
    // a line not shown in a frame is thrown away, so a drag only builds the pieces that changed.
    public class WallLooks
    {
        // kind, from, to (world points), parent: the pieces, or null for a kind with no look.
        public System.Func<string, Vector3, Vector3, Transform, GameObject> Make;
        // World's refit (WorldGame.RefitWallLook): an old holder fitted to new ends, false when it cannot (then Make).
        // 14 Nov, the leak rule: a holder no longer shown is hidden and kept for the next line, never destroyed.
        public System.Func<GameObject, string, Vector3, Vector3, bool> Refit;
        readonly List<GameObject> spare = new List<GameObject>();
        public const int MaxSpare = 64;
        public int SpareCount => spare.Count;   // shots

        Transform root;
        readonly Dictionary<string, GameObject> shown = new Dictionary<string, GameObject>();
        readonly HashSet<string> used = new HashSet<string>();
        readonly List<string> gone = new List<string>();

        public void Begin() => used.Clear();

        // One line of real pieces from a to b (sim metres). False when there is no maker or no look.
        public bool Line(string kind, Vector2 a, Vector2 b)
        {
            if (Make == null || string.IsNullOrEmpty(kind)) return false;
            string key = kind + "|" + a.x.ToString("F2") + "," + a.y.ToString("F2") + "|" + b.x.ToString("F2") + "," + b.y.ToString("F2");
            if (!shown.TryGetValue(key, out var g))
            {
                if (root == null) root = new GameObject("WallLooks").transform;
                g = null;
                while (spare.Count > 0 && g == null)
                {
                    var old = spare[spare.Count - 1]; spare.RemoveAt(spare.Count - 1);
                    if (old == null) continue;
                    if (Refit != null && Refit(old, kind, Ghost.Ground(a), Ghost.Ground(b))) g = old;
                    else { spare.Add(old); break; }   // this one cannot be refitted: keep it, make a new one
                }
                if (g == null) g = Make(kind, Ghost.Ground(a), Ghost.Ground(b), root);
                if (g != null) foreach (var c in g.GetComponentsInChildren<Collider>()) Object.Destroy(c);   // never in the way of a click
                shown[key] = g;
            }
            used.Add(key);
            if (g == null) return false;
            if (!g.activeSelf) g.SetActive(true);
            return true;
        }

        public void End()
        {
            if (shown.Count == 0) return;
            gone.Clear();
            foreach (var kv in shown) if (!used.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (var k in gone)
            {
                var g = shown[k]; shown.Remove(k);
                if (g == null) continue;
                // Kept for the next line; only past the cap is one let go (a wall drag uses a handful).
                if (spare.Count < MaxSpare && Refit != null) { g.SetActive(false); spare.Add(g); }
                else Object.Destroy(g);
            }
        }

        // The wall's own gate: a plank wall gets a plank gate, a stone wall a stone gate.
        public static string GateOf(string wall) => wall == "plank" ? "gate_plank" : wall == "stone" ? "gate_stone" : "gate";
    }
}
