using System.Collections.Generic;
using UnityEngine;
using Hollowtide.Bridge;

namespace Hollowtide.World
{
    // 19 Nov (sim rules 49, Yassine: "a nice animation of a transparent dome maybe in light blue"): the shield husk's dome. DomeUp
    // (Id the holder, Amount its radius in metres) raises a see through light blue dome round it, growing from the ground with a small
    // overshoot; it follows the holder; DomeDown shrinks it away. An arrow stopped on it (Bounced at a monster sheltering in a dome)
    // flashes the dome and leaves a short spark where it hit. The shader is World/WorldDome.
    public sealed partial class WorldGame
    {
        sealed class Dome { public int Holder; public float Radius; public Transform Root; public Material Mat; public float Born, Died = -1f, Cracked = -1f; public Vector3 At; }
        readonly Dictionary<int, Dome> domes = new Dictionary<int, Dome>();
        static Mesh domeMesh;
        // A new game after a lost one: the old game's dome objects are destroyed with the scene but stayed in the table, so ShowDomes
        // moved a dead Transform (NullReference at step 23). Each new run clears them.
        static readonly bool newRunDomes = PerRun(w => w.ClearDomes());
        public int DomesShown => domes.Count;
        // checks (FTT-326): the width across of the widest dome standing steady, in metres: it must be twice the rules' radius, whatever the row says.
        public float DomeWidthDrawn { get { float w = 0f; foreach (var d in domes.Values) if (d.Died < 0f && d.Root != null && Time.time - d.Born > DomeRise + 0.3f) w = Mathf.Max(w, d.Root.localScale.x * 2f); return w; } }
        public static int DomesCracked;   // checks
        public static int DomeFlashes;   // arrows seen stopping on a dome (checks)
        public static int DomePierces;   // tower hits through a dome on a sheltering monster (the ballista mast; checks)
        public static System.Action<Vector2> DomePierced;   // sound plays its DomePierced row here (sim ground coordinates)
        const float DomeRise = 0.45f, DomeFall = 0.3f;

        void DomeEvent(RenderSnapshot cur, WorldEvent e)
        {
            if (e.Type == (int)Hollowtide.Game.EventType.DomeUp) RaiseDome(e.Id, e.Amount, WorldKit.ToWorld(e.X, e.Y));   // DomeUp
            // Rules 90 (sim f4d9123a): a catapult's rock cracks the dome (85): it flashes, flickers and drops, and stays down (a second
            // rock keeps it down) until DomeRestored (86), when it rises again.
            else if (e.Type == (int)Hollowtide.Game.EventType.DomeCracked)
            {
                if (domes.TryGetValue(e.Id, out var d) && d.Died < 0f) { if (d.Cracked < 0f) d.Cracked = Time.time; d.Mat.SetFloat("_Flash", 1f); DomesCracked++; }
            }
            else if (e.Type == (int)Hollowtide.Game.EventType.DomeRestored)
            {
                if (domes.TryGetValue(e.Id, out var d) && d.Died < 0f && d.Cracked >= 0f) { d.Cracked = -1f; d.Born = Time.time; d.Root.gameObject.SetActive(true); }
            }
            else if (e.Type == (int)Hollowtide.Game.EventType.DomeDown)   // DomeDown
            {
                if (domes.TryGetValue(e.Id, out var d) && d.Died < 0f) d.Died = Time.time;
            }
            else if (e.Type == EventTypes.Hit && SimIds.IsEnemy(e.Id) && SimIds.IsBuilding(e.Other))
            {
                // A tower's hit on a monster sheltering in a dome: only a tower that pierces domes gets one (the ballista mast); the
                // dome flashes and sound plays its DomePierced row (sim has no event of its own for it).
                int s = SimIds.Slot(e.Id);
                if (s < 0 || s >= cur.Enemies.High || cur.Enemies.ShelterOf == null) return;
                int holder = cur.Enemies.ShelterOf[s];
                if (holder == 0 || !domes.TryGetValue(holder, out var d) || d.Died >= 0f) return;
                d.Mat.SetFloat("_Flash", 1.4f);
                DomePierces++;
                DomePierced?.Invoke(new Vector2(e.X, e.Y));
            }
            else if (e.Type == EventTypes.Bounced && SimIds.IsEnemy(e.Id))
            {
                int s = SimIds.Slot(e.Id);
                if (s < 0 || s >= cur.Enemies.High || cur.Enemies.ShelterOf == null) return;
                int holder = cur.Enemies.ShelterOf[s];
                if (holder == 0 && domes.ContainsKey(e.Id)) holder = e.Id;   // the holder itself
                if (holder == 0 || !domes.TryGetValue(holder, out var d) || d.Died >= 0f) return;
                d.Mat.SetFloat("_Flash", 1f);
                DomeFlashes++;
                // The spark where the arrow met the dome: on the dome's skin, on the shooter's side of the hit.
                var hit = WorldKit.ToWorld(e.X, e.Y, 0.9f);
                var toHit = hit - d.At; toHit.y = 0f;
                var onSkin = d.At + (toHit.sqrMagnitude > 1e-4f ? toHit.normalized : Vector3.forward) * d.Radius * 0.95f + Vector3.up * 0.9f;
                if (FogRenderer.Revealed(cur, e.X, e.Y)) marks.Spawn(GroundMarks.Kind.Spark, onSkin, 0.6f, 0.55f, 0.85f, 1f, 0.2f);
            }
        }

        // 19 Nov night (Yassine: "When you click on it, it shows the circle at its feet so you know which one it is in the crowd. Showing
        // the range can be on hover."): the clicked enemy (ui's EnemyCardId) gets a bright red circle at its feet, sized to its body and
        // gently pulsing, following it; the hovered one (ui's hovered enemy, the world or its card) shows its reach ring, and a dome
        // holder its dome's radius in blue.
        public static System.Func<int> EnemySelected, EnemyHovered;
        public static int EnemyRingsDrawn, EnemyFeetDrawn;   // checks
        bool EnemySpot(RenderSnapshot prev, RenderSnapshot cur, float alpha, int id, out int slot, out Vector3 at)
        {
            slot = -1; at = default;
            if (id == 0 || !SimIds.IsEnemy(id)) return false;
            int s = SimIds.Slot(id); var en = cur.Enemies;
            if (s < 0 || s >= en.High || !en.Alive[s]) return false;
            float x = en.X[s], y = en.Y[s];
            if (prev != null && s < prev.Enemies.High && prev.Enemies.Alive[s]) { x = Mathf.Lerp(prev.Enemies.X[s], x, alpha); y = Mathf.Lerp(prev.Enemies.Y[s], y, alpha); }
            slot = s; at = WorldKit.ToWorld(x, y, 0.06f);
            return true;
        }
        // 26 Nov (FTT-295, his night 9 abbey shot: a huge thick yellow band across the screen): the reach ring under a hovered monster was
        // the yellow ring PICTURE scaled to the reach, so its band grew with the radius (a catapult's long reach: a band metres thick). It is
        // now a mesh of the same 0.1 m width at any radius, the way the hero's ring is, seen from the normal camera as a thin line.
        static readonly Dictionary<int, Mesh> reachMeshes = new Dictionary<int, Mesh>();
        Material reachMat;
        void ReachRing(Vector3 at, float radius, RenderSnapshot cur)
        {
            int key = Mathf.Max(1, Mathf.RoundToInt(radius * 2f));
            if (!reachMeshes.TryGetValue(key, out var mesh) || mesh == null)
            {
                float r = key * 0.5f;
                reachMeshes[key] = mesh = HeroLook.RingMesh(Mathf.Max(0f, 1f - HeroLook.AuraWidth / r), 1f, 96);
            }
            if (reachMat == null) { reachMat = WorldKit.Flat(new Color(1f, 0.82f, 0.2f, 0.8f)); reachMat.renderQueue = 2001; }
            float rr = key * 0.5f;
            Graphics.DrawMesh(mesh, Matrix4x4.TRS(at + Vector3.up * 0.04f, Quaternion.identity, new Vector3(rr, 1f, rr)), reachMat, 0);
        }

        void ShowEnemyRing(RenderSnapshot prev, RenderSnapshot cur, float alpha)
        {
            var en = cur.Enemies;
            if (EnemySpot(prev, cur, alpha, EnemySelected != null ? EnemySelected() : 0, out int s, out var at))
            {
                // 03:06 picture: a thin ring the body's width hid under its own feet. Wider than the body, a red glow inside, two rings.
                float body = CrowdScale * 2.8f * (en.Size != null && s < en.Size.Length && en.Size[s] > 0f ? en.Size[s] : 1f);
                float pulse = 1f + 0.08f * Mathf.Sin(Time.time * 6f);
                marks.Now(GroundMarks.Kind.BloodGlow, at, body * 1.1f, 0.9f);
                marks.Now(GroundMarks.Kind.WarnRing, at, body * pulse, 1f);
                marks.Now(GroundMarks.Kind.WarnRing, at, body * 1.15f * pulse, 0.7f);
                EnemyFeetDrawn++;
            }
            if (EnemySpot(prev, cur, alpha, EnemyHovered != null ? EnemyHovered() : 0, out s, out at))
            {
                float reach = en.Range != null && s < en.Range.Length ? en.Range[s] : 0f;
                ReachRing(at, Mathf.Max(0.6f, reach), cur);
                float dome = DomeRadiusOf(en.Kind[s]);
                if (dome > 0f) marks.Now(GroundMarks.Kind.FrostRing, at, dome * 2f, 0.7f);
                EnemyRingsDrawn++;
            }
        }

        void RaiseDome(int holder, float radius, Vector3 at)
        {
            if (domes.TryGetValue(holder, out var old) && old.Died < 0f) { old.Radius = Mathf.Max(0.5f, radius); return; }
            if (old != null) KillDome(old);
            var d = new Dome { Holder = holder, Radius = Mathf.Max(0.5f, radius), Born = Time.time, At = at };
            var go = new GameObject("dome " + holder);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = domeMesh ??= MakeDomeMesh();
            var r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            d.Mat = new Material(Resources.Load<Shader>("World/WorldDome"));
            r.sharedMaterial = d.Mat;
            d.Root = go.transform;
            domes[holder] = d;
        }

        // A kind's dome radius in metres (0: it holds none), from the rules' tables: the live sim's, or in a film the sim made on
        // the film's own content.
        float DomeRadiusOf(int kind)
        {
            var sim = runner.Sim is RealSim rs ? rs.Sim : runner.Sim is FilmSource fs ? fs.ContentSim : null;
            if (sim == null) return 0f;
            var kinds = sim.Content.Tables.Enemies;
            return kind >= 0 && kind < kinds.Count && kinds[kind] is Hollowtide.Game.GameEnemyKind g ? g.DomeRadius : 0f;
        }

        // 23 Nov (him, in a bot film: "In the replay I can't see the shield from the giant"): DomeUp comes once, when the dome rises;
        // a film started or jumped past that moment never saw it. So the picture raises it too: every live holder of a dome kind with
        // its shield not burnt away (the rules' own HoldsDome) stands under its dome, and a dome whose holder is gone, changed (a
        // jump back gives the slot to another) or lost its shield comes down. The live game gets the same, so a resumed save does too.
        void DomesFromPicture(RenderSnapshot cur)
        {
            var en = cur.Enemies;
            if (en.ShieldGone == null) return;
            for (int s = 0; s < en.High; s++)
            {
                if (!en.Alive[s] || en.ShieldGone[s] || en.Hp01[s] <= 0f) continue;
                float r = DomeRadiusOf(en.Kind[s]);
                if (r <= 0f) continue;
                int id = SimIds.Enemy(s, en.Generation[s]);
                if (domes.TryGetValue(id, out var d) && d.Died < 0f) continue;
                RaiseDome(id, r, WorldKit.ToWorld(en.X[s], en.Y[s]));
                DomesFromPictureRaised++;
            }
        }
        public static int DomesFromPictureRaised;   // checks: domes the picture raised with no DomeUp seen

        void ShowDomes(RenderSnapshot prev, RenderSnapshot cur, float alpha)
        {
            ShowEnemyRing(prev, cur, alpha);
            ShowWallGaps(cur);
            ShowGarrisons(cur);
            DomesFromPicture(cur);
            if (domes.Count == 0) return;
            List<int> gone = null;
            foreach (var d in domes.Values)
            {
                int s = SimIds.Slot(d.Holder);
                if (s >= 0 && s < cur.Enemies.High && cur.Enemies.Alive[s] && SimIds.Enemy(s, cur.Enemies.Generation[s]) == d.Holder && !(cur.Enemies.ShieldGone != null && cur.Enemies.ShieldGone[s]))
                {
                    float x = cur.Enemies.X[s], y = cur.Enemies.Y[s];
                    if (prev != null && s < prev.Enemies.High && prev.Enemies.Alive[s]) { x = Mathf.Lerp(prev.Enemies.X[s], x, alpha); y = Mathf.Lerp(prev.Enemies.Y[s], y, alpha); }
                    d.At = WorldKit.ToWorld(x, y);
                }
                else if (d.Died < 0f) d.Died = Time.time;   // its holder is gone without a DomeDown
                float k;
                if (d.Died >= 0f)
                {
                    k = 1f - Mathf.Clamp01((Time.time - d.Died) / DomeFall);
                    if (k <= 0f) { (gone ??= new List<int>()).Add(d.Holder); continue; }
                }
                else
                {
                    // Up from the ground with a small overshoot (ease out back), then a slow breath.
                    float t = Mathf.Clamp01((Time.time - d.Born) / DomeRise);
                    float c = 1.7f; k = 1f + (c + 1f) * Mathf.Pow(t - 1f, 3f) + c * Mathf.Pow(t - 1f, 2f);
                    if (t >= 1f) k = 1f + 0.015f * Mathf.Sin((Time.time - d.Born) * 2.2f);
                }
                d.Root.position = d.At;
                if (d.Cracked >= 0f && d.Died < 0f)
                {
                    // Cracked: 0.5 s of flicker while it sinks to a low broken ring, then gone until restored.
                    float c = Time.time - d.Cracked;
                    bool on = c < 0.5f && Mathf.Repeat(c * 14f, 1f) < 0.55f;
                    if (d.Root.gameObject.activeSelf != on) d.Root.gameObject.SetActive(on);
                    if (on) k = Mathf.Lerp(1f, 0.2f, c / 0.5f);
                }
                // Tall enough to clear the giant's horns and its raised shield (design: about 4.5 m high), as wide as the sim's radius.
                float high = Mathf.Max(d.Radius, 4.5f);
                d.Root.localScale = new Vector3(d.Radius, high * Mathf.Max(0.05f, k), d.Radius) * Mathf.Max(0.05f, Mathf.Min(1.05f, 0.6f + 0.4f * k));
                float f = d.Mat.GetFloat("_Flash");
                if (f > 0f) d.Mat.SetFloat("_Flash", Mathf.Max(0f, f - Time.deltaTime * 5f));
            }
            if (gone != null) foreach (var id in gone) { KillDome(domes[id]); domes.Remove(id); }
        }

        void KillDome(Dome d)
        {
            if (d.Root != null) Destroy(d.Root.gameObject);
            if (d.Mat != null) Destroy(d.Mat);
        }

        void ClearDomes() { foreach (var d in domes.Values) KillDome(d); domes.Clear(); }

        // A half sphere of radius 1 standing on y = 0 (the top half only, with its normals), 32 around and 12 up.
        static Mesh MakeDomeMesh()
        {
            const int around = 32, up = 12;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var tri = new List<int>();
            for (int j = 0; j <= up; j++)
            {
                float lat = Mathf.PI * 0.5f * j / up;
                for (int i = 0; i <= around; i++)
                {
                    float lon = 2f * Mathf.PI * i / around;
                    var p = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
                    v.Add(p); n.Add(p);
                }
            }
            for (int j = 0; j < up; j++)
                for (int i = 0; i < around; i++)
                {
                    int a = j * (around + 1) + i, b = a + around + 1;
                    tri.Add(a); tri.Add(b); tri.Add(a + 1);
                    tri.Add(a + 1); tri.Add(b); tri.Add(b + 1);
                }
            var m = new Mesh { name = "dome" };
            m.SetVertices(v); m.SetNormals(n); m.SetTriangles(tri, 0); m.RecalculateBounds();
            return m;
        }
    }
}
