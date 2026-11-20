using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.UI
{
    // The real models under the placement ghost. A wall line: shift-world's maker (WorldGame.MakeWallLook) lays the exact
    // pieces for one line (palisade, stone with merlons, a gate per material), and the ghost's see through tint stays drawn
    // over them. A line keeps its pieces while it stays on screen; a line not shown in a frame is thrown away, so a drag only
    // builds the pieces that changed. A building (20 Nov, his ask): its own model in its own colours, lighter and see through
    // with a soft pulse (HollowtideGhostLook), red only when the game says no; one model per kind, hidden between uses.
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

        public void Begin() { used.Clear(); buildingUsed = null; }

        // The world's building maker (WorldGame.MakeLook): kind, stone, parent; null for a kind with no model.
        public System.Func<string, bool, Transform, GameObject> MakeBuilding;
        readonly Dictionary<string, GameObject> buildings = new Dictionary<string, GameObject>();
        string buildingUsed;
        static readonly Dictionary<Material, Material> ghostOf = new Dictionary<Material, Material>();
        static Shader ghostShader;
        static MaterialPropertyBlock block;
        static readonly int RefusedId = Shader.PropertyToID("_Refused"), BaseMapId = Shader.PropertyToID("_BaseMap"),
            BaseColorId = Shader.PropertyToID("_BaseColor"), ColorId = Shader.PropertyToID("_Color");

        // One building's model standing at foot (world point), turned yaw degrees; red when refused. False when there is no maker
        // or the kind has no model (the plain boxes stay then).
        public bool Building(string kind, Vector3 foot, float yaw, bool refused)
        {
            if (MakeBuilding == null || string.IsNullOrEmpty(kind)) return false;
            if (!buildings.TryGetValue(kind, out var g))
            {
                if (root == null) root = new GameObject("WallLooks").transform;
                g = MakeBuilding(kind, false, root);
                if (g != null) { foreach (var c in g.GetComponentsInChildren<Collider>()) Object.Destroy(c); Ghostly(g); }
                buildings[kind] = g;
            }
            if (g == null) return false;
            g.transform.SetPositionAndRotation(foot, Quaternion.Euler(0, yaw, 0));
            block ??= new MaterialPropertyBlock();
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
            {
                r.GetPropertyBlock(block);   // keeps what the world set on it (its colour stamp)
                block.SetFloat(RefusedId, refused ? 1f : 0f);
                r.SetPropertyBlock(block);
            }
            if (!g.activeSelf) g.SetActive(true);
            buildingUsed = kind;
            return true;
        }

        // Every material of the model swapped for its ghost copy: the same texture and tint, drawn lighter and see through.
        static void Ghostly(GameObject g)
        {
            ghostShader ??= Shader.Find("Hollowtide/GhostLook");
            if (ghostShader == null) return;
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) if (mats[i] != null) mats[i] = GhostOf(mats[i]);
                r.sharedMaterials = mats;
            }
        }

        static Material GhostOf(Material source)
        {
            if (ghostOf.TryGetValue(source, out var m)) return m;
            m = new Material(ghostShader) { name = source.name + " (ghost)" };
            if (source.HasProperty(BaseMapId)) { m.SetTexture(BaseMapId, source.GetTexture(BaseMapId)); m.SetTextureScale(BaseMapId, source.GetTextureScale(BaseMapId)); m.SetTextureOffset(BaseMapId, source.GetTextureOffset(BaseMapId)); }
            if (source.HasProperty(BaseColorId)) m.SetColor(BaseColorId, source.GetColor(BaseColorId));
            else if (source.HasProperty(ColorId)) m.SetColor(BaseColorId, source.GetColor(ColorId));
            ghostOf[source] = m;
            return m;
        }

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
            foreach (var kv in buildings) if (kv.Value != null && kv.Key != buildingUsed && kv.Value.activeSelf) kv.Value.SetActive(false);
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

        // The wall's own gate: a stone wall gets a stone gate, a wooden one the plain gate.
        public static string GateOf(string wall) => wall == "stone" ? "gate_stone" : "gate";
    }
}
