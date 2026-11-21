using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // The pyromancer's flame as a short jet (design, 9 Nov): when a unit fires a "flame" shot, a straight orange
    // flame from its staff tip to where the shot goes, full at once and thinning to nothing over JetSeconds, the same
    // look as the flame tower's jet. Follows the unit while it shows. Driven by FeelHooks.TowerFired, which carries
    // unit shots too (the shooter's id is a unit id).
    public sealed class UnitJets : MonoBehaviour
    {
        const float JetSeconds = 0.3f, JetWide = 0.3f, TipUp = 1.1f, TipSide = 0.3f;
        sealed class Jet { public Transform T; public int Unit; public Vector3 At; public float Born; }
        readonly List<Jet> jets = new List<Jet>();
        static Material mat;

        void OnEnable() { FeelHooks.TowerFired += Fired; }
        void OnDisable() { FeelHooks.TowerFired -= Fired; }

        void Fired(int id, string shot, int left, int target, Vector3 at)
        {
            if (!SimIds.IsUnit(id) || !FeelHooks.ConeShot(shot)) return;
            jets.RemoveAll(x => x.T == null);   // a restart can take the jets with the world's children (smoke 21:13, 14 Nov)
            Jet j = null;
            foreach (var x in jets) if (Time.time - x.Born >= JetSeconds) { j = x; break; }
            if (j == null)
            {
                if (mat == null) mat = WorldKit.Flat(new Color(1f, 0.55f, 0.15f, 0.85f));
                var g = new GameObject("unit_flame_jet");
                g.transform.SetParent(transform, false);
                g.AddComponent<MeshFilter>().sharedMesh = WorldKit.Primitive(PrimitiveType.Cylinder);
                var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                j = new Jet { T = g.transform };
                jets.Add(j);
            }
            j.Unit = id; j.At = at; j.Born = Time.time;
        }

        void LateUpdate()
        {
            foreach (var j in jets)
            {
                if (j.T == null) continue;
                float since = Time.time - j.Born;
                Vector3 pos = default; float face = 0f;
                bool on = since < JetSeconds && FeelHooks.UnitAt(j.Unit, out pos, out face);
                if (j.T.gameObject.activeSelf != on) j.T.gameObject.SetActive(on);
                if (!on) continue;
                var from = pos + WorldKit.Facing(face) * new Vector3(TipSide, TipUp, 0.1f);
                var dir = j.At - from; float len = dir.magnitude;
                if (len < 0.05f) { j.T.gameObject.SetActive(false); continue; }
                float k = Mathf.Clamp01(since / JetSeconds), w = JetWide * (1f - k * k * (3f - 2f * k)) + 0.02f;
                j.T.position = from + dir * 0.5f;
                j.T.rotation = Quaternion.FromToRotation(Vector3.up, dir / len);
                j.T.localScale = new Vector3(w, len * 0.5f, w);
            }
        }
    }
}
