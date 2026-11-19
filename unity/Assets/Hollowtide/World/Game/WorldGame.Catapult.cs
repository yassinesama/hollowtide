using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // 19 Nov (feel 4e8716b8, Yassine's bone catapult, thin outline): the skeleton catapult from feel's pose table. Pushed: the 8 push
    // poses over 1.2 s paced by the ground covered, the wheels turned from the real distance (radius 0.38). A throw: AttackWindup pulls
    // the arm back over the wind up (stop, then pulled back); ShotFired swings it (0.1 s) to thrown (0.08 s), the rock in its cup hidden
    // until the arm is back down (1.2 s). The skull rock in flight is the shots' own (skullRock). Outline width 1 (Yassine: "thin
    // outline plz"), a look setting of this kind.
    public sealed partial class WorldGame
    {
        const string CatapultKind = "skeleton_catapult";
        const float CatapultPushPeriod = 1.2f, CatapultWheel = 0.38f, CatapultOutline = 1f;
        PosedLook catLook; int catKind = -2; Material catBody, catGlow;
        sealed class Cat { public PosedLook.Body Body; public Transform[] Wheels; public Transform Rock; public float Phase, Roll; public Vector2 Last; public bool Seen; public float WindAt = -1f, WindLen, ThrowAt = -1f; }
        readonly Dictionary<int, Cat> cats = new Dictionary<int, Cat>();
        public int CatapultsDrawn => cats.Count;
        public static int CatapultThrows;
        static readonly string[] CatPush = { "push_0.00", "push_0.15", "push_0.30", "push_0.45", "push_0.60", "push_0.75", "push_0.90", "push_1.05" };

        bool CatReady()
        {
            if (catKind == -2)
            {
                catKind = -1;
                var names = runner.Sim.EnemyNames;
                for (int i = 0; i < names.Count; i++) if (names[i] == CatapultKind) catKind = i;
                if (catKind >= 0)
                {
                    catLook = PosedLook.Load(CatapultKind);
                    if (catLook == null) catKind = -1;
                    else
                    {
                        catBody = new Material(CreatureLook.FlippedPalette());
                        if (catBody.HasProperty("_OutlineWidth")) catBody.SetFloat("_OutlineWidth", CatapultOutline);
                        catGlow = WorldKit.Toon(new Color(0.45f, 0.88f, 1f), null, 0f, new Color(0.4f, 0.8f, 1.3f));
                        if (crowd != null) { crowd.SkipKinds ??= new HashSet<int>(); crowd.SkipKinds.Add(catKind); }
                    }
                }
            }
            return catKind >= 0;
        }

        void CatapultEvent(RenderSnapshot cur, WorldEvent e)
        {
            if (!CatReady() || !SimIds.IsEnemy(e.Id)) return;
            int s = SimIds.Slot(e.Id);
            if (!cats.TryGetValue(s, out var c)) return;
            if (e.Type == EventTypes.AttackWindup) { c.WindAt = Time.time; c.WindLen = Mathf.Max(0.3f, e.Other / 20f); c.ThrowAt = -1f; }
            else if (e.Type == EventTypes.ShotFired) { c.ThrowAt = Time.time; CatapultThrows++; }
        }

        void ShowCatapults(RenderSnapshot prev, RenderSnapshot cur, float alpha)
        {
            if (!CatReady()) return;
            foreach (var c in cats.Values) c.Seen = false;
            var en = cur.Enemies;
            for (int s = 0; s < en.High; s++)
            {
                if (!en.Alive[s] || en.Kind[s] != catKind) continue;
                if (!cats.TryGetValue(s, out var c))
                {
                    c = new Cat { Body = catLook.Make(transform, catBody, catGlow), Last = new Vector2(en.X[s], en.Y[s]) };
                    c.Wheels = new[] { catLook.Part(c.Body, "skeleton_catapult_wheel_fl"), catLook.Part(c.Body, "skeleton_catapult_wheel_fr"), catLook.Part(c.Body, "skeleton_catapult_wheel_bl"), catLook.Part(c.Body, "skeleton_catapult_wheel_br") };
                    c.Rock = catLook.Part(c.Body, "skeleton_catapult_rock");
                    // The cup loaded with the skull it throws (feel's skull_rock), not a stone.
                    var skull = ArtTable.Model("skull_rock");
                    var skullMf = skull != null ? skull.GetComponentInChildren<MeshFilter>() : null;
                    var cupMf = c.Rock != null ? c.Rock.GetComponentInChildren<MeshFilter>() : null;
                    if (skullMf != null && cupMf != null) cupMf.sharedMesh = skullMf.sharedMesh;
                    cats[s] = c;
                }
                c.Seen = true;
                float x = en.X[s], y = en.Y[s];
                if (prev != null && s < prev.Enemies.High && prev.Enemies.Alive[s]) { x = Mathf.Lerp(prev.Enemies.X[s], x, alpha); y = Mathf.Lerp(prev.Enemies.Y[s], y, alpha); }
                var now2 = new Vector2(x, y);
                float moved = Vector2.Distance(now2, c.Last); c.Last = now2;
                c.Roll += moved / CatapultWheel * Mathf.Rad2Deg;
                string a, b; float k; float t = Time.time;
                bool rockShown = true;
                if (c.ThrowAt >= 0f && t - c.ThrowAt < 0.18f + 1.2f)
                {
                    float v = t - c.ThrowAt;
                    if (v < 0.1f) { a = "throw_pulled_back"; b = "throw_swing"; k = v / 0.1f; }
                    else if (v < 0.18f) { a = "throw_swing"; b = "throw_thrown"; k = (v - 0.1f) / 0.08f; }
                    else { a = "throw_thrown"; b = "throw_stop"; k = Mathf.Clamp01((v - 0.18f) / 1.2f); }
                    rockShown = v >= 0.18f + 1.1f;
                }
                else if (c.WindAt >= 0f && t - c.WindAt < c.WindLen + 2f)
                {
                    float u = Mathf.Clamp01((t - c.WindAt) / c.WindLen);
                    if (u < 0.3f) { a = "throw_stop"; b = "throw_stop"; k = 0f; } else { a = "throw_stop"; b = "throw_pulled_back"; k = (u - 0.3f) / 0.7f; }
                }
                else
                {
                    c.ThrowAt = -1f; c.WindAt = -1f;
                    c.Phase = (c.Phase + moved / 0.6f / CatapultPushPeriod) % 1f;   // 0.6 m/s pushing
                    float f = c.Phase * CatPush.Length; int i0 = Mathf.FloorToInt(f) % CatPush.Length;
                    a = CatPush[i0]; b = CatPush[(i0 + 1) % CatPush.Length]; k = f - Mathf.Floor(f);
                }
                c.Body.Root.transform.SetPositionAndRotation(WorldKit.ToWorld(x, y), WorldKit.Facing(en.Facing[s]));
                c.Body.Root.SetActive(FogRenderer.Revealed(cur, x, y));
                catLook.Pose(c.Body, a, b, k);
                foreach (var w in c.Wheels) if (w != null) w.Rotate(Vector3.right, c.Roll, Space.Self);   // on top of the pose: the real roll
                if (c.Rock != null) c.Rock.gameObject.SetActive(rockShown);
                EnemyPresence.Show(s, c.Body.Root);
            }
            List<int> gone = null;
            foreach (var kv in cats) if (!kv.Value.Seen) (gone ??= new List<int>()).Add(kv.Key);
            if (gone != null) foreach (var s in gone) { EnemyPresence.Release(s, cats[s].Body.Root); cats.Remove(s); }
        }
    }
}
