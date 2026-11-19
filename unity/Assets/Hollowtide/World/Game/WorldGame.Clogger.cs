using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // 19 Nov (feel 889a083d): the bone clogger, a runner under a basket of skulls that lobs one onto our belts, drawn from feel's pose
    // table (pose_check: part axes within 2 cm). Walking: the 8 walk poses over a 0.8 s stride, paced by the ground it covers (2.6 m/s
    // at the table's pace). A throw: AttackWindup reaches (0.35 s) and winds (0.3 s), stretched to the sim's wind up; ShotFired lobs
    // (0.12 s) and follows (0.3 s), then back to walking (0.3 s). The held skull is hidden by the table's own "hide" from follows on;
    // the flying skull is the shot's own look (skull_rock at half size), landing as the belt item "skull" (item_skull).
    public sealed partial class WorldGame
    {
        const string CloggerKind = "bone_clogger";
        const float CloggerStride = 0.8f * 2.6f;   // metres per walk cycle
        PosedLook clogLook; int clogKind = -2; Material clogBody, clogGlow;
        sealed class Clog { public PosedLook.Body Body; public float Phase, WindAt = -1f, WindLen = 0.65f, LobAt = -1f; public Vector2 Last; public bool Seen; }
        readonly Dictionary<int, Clog> clogs = new Dictionary<int, Clog>();
        public int CloggersDrawn => clogs.Count;
        public static int CloggerLobs;
        static readonly string[] ClogWalk = { "walk_0.00", "walk_0.10", "walk_0.20", "walk_0.30", "walk_0.40", "walk_0.50", "walk_0.60", "walk_0.70" };

        bool ClogReady()
        {
            if (clogKind == -2)
            {
                clogKind = -1;
                var names = runner.Sim.EnemyNames;
                for (int i = 0; i < names.Count; i++) if (names[i] == CloggerKind) clogKind = i;
                if (clogKind >= 0)
                {
                    clogLook = PosedLook.Load(CloggerKind);
                    if (clogLook == null) clogKind = -1;
                    else
                    {
                        clogBody = new Material(CreatureLook.FlippedPalette());
                        clogGlow = WorldKit.Toon(new Color(0.45f, 0.88f, 1f), null, 0f, new Color(0.4f, 0.8f, 1.3f));
                        if (crowd != null) { crowd.SkipKinds ??= new HashSet<int>(); crowd.SkipKinds.Add(clogKind); }
                    }
                }
            }
            return clogKind >= 0;
        }

        // Rules 86 (sim 724c74d6): JunkThrown (83, Id the thrower, Pos where it lands on a belt) is a skull arcing from the thrower's
        // hand to the belt, 0.6 s; JunkDropped (84, Id the belt piece, Pos) a skull falling off an open belt end, 0.4 s. The skull then
        // rides the belt as the item "skull" (item_skull), drawn by the belts.
        sealed class Junk { public Transform T; public Vector3 From, To; public float At, Len, Arc; }
        readonly List<Junk> junk = new List<Junk>();
        public static int JunkThrownSeen, JunkDroppedSeen;
        void JunkFly(Vector3 from, Vector3 to, float len, float arc)
        {
            if (junk.Count > 64) return;
            var go = Oak.Has("skull_rock") ? Oak.Make(transform, "skull_rock") : null;
            if (go == null) return;
            go.transform.localScale *= 0.5f;
            junk.Add(new Junk { T = go.transform, From = from, To = to, At = Time.time, Len = len, Arc = arc });
        }
        void ShowJunk()
        {
            for (int i = junk.Count - 1; i >= 0; i--)
            {
                var j = junk[i]; float k = (Time.time - j.At) / j.Len;
                if (k >= 1f || j.T == null) { if (j.T != null) Destroy(j.T.gameObject); junk.RemoveAt(i); continue; }
                j.T.position = Vector3.Lerp(j.From, j.To, k) + Vector3.up * j.Arc * 4f * k * (1f - k);
                j.T.rotation = Quaternion.Euler(360f * k, 180f * k, 0f);
            }
        }

        void CloggerEvent(RenderSnapshot cur, WorldEvent e)
        {
            if (e.Type == 83)
            {
                JunkThrownSeen++;
                int s = SimIds.IsEnemy(e.Id) ? SimIds.Slot(e.Id) : -1;
                var to = WorldKit.ToWorld(e.X, e.Y, 0.3f);
                var from = s >= 0 && s < cur.Enemies.High ? WorldKit.ToWorld(cur.Enemies.X[s], cur.Enemies.Y[s], 1.6f) : to + Vector3.up * 3f;
                JunkFly(from, to, 0.6f, 2f);
                if (s >= 0 && clogs.TryGetValue(s, out var thrower)) { thrower.LobAt = Time.time; CloggerLobs++; }
                return;
            }
            if (e.Type == 84) { JunkDroppedSeen++; var at = WorldKit.ToWorld(e.X, e.Y, 0.4f); JunkFly(at, WorldKit.ToWorld(e.X, e.Y, 0f) + Vector3.down * 0.1f, 0.4f, 0.3f); return; }
            if (!ClogReady() || !SimIds.IsEnemy(e.Id)) return;
            if (!clogs.TryGetValue(SimIds.Slot(e.Id), out var c)) return;
            if (e.Type == EventTypes.AttackWindup) { c.WindAt = Time.time; c.WindLen = Mathf.Max(0.3f, e.Other / 20f); c.LobAt = -1f; }
            else if (e.Type == EventTypes.ShotFired) { c.LobAt = Time.time; CloggerLobs++; }
        }

        void ShowCloggers(RenderSnapshot prev, RenderSnapshot cur, float alpha)
        {
            ShowJunk();
            if (!ClogReady()) return;
            foreach (var c in clogs.Values) c.Seen = false;
            var en = cur.Enemies;
            float t = Time.time;
            for (int s = 0; s < en.High; s++)
            {
                if (!en.Alive[s] || en.Kind[s] != clogKind) continue;
                if (!clogs.TryGetValue(s, out var c)) { c = new Clog { Body = clogLook.Make(transform, clogBody, clogGlow), Last = new Vector2(en.X[s], en.Y[s]), Phase = (s * 0.29f) % 1f }; clogs[s] = c; }
                c.Seen = true;
                float x = en.X[s], y = en.Y[s];
                if (prev != null && s < prev.Enemies.High && prev.Enemies.Alive[s]) { x = Mathf.Lerp(prev.Enemies.X[s], x, alpha); y = Mathf.Lerp(prev.Enemies.Y[s], y, alpha); }
                var now2 = new Vector2(x, y);
                float moved = Vector2.Distance(now2, c.Last); c.Last = now2;
                string a, b; float k;
                float lob = c.LobAt >= 0f ? t - c.LobAt : 99f, wind = c.WindAt >= 0f ? t - c.WindAt : 99f;
                if (lob < 0.12f) { a = "throw_winds"; b = "throw_lobs"; k = lob / 0.12f; }
                else if (lob < 0.42f) { a = "throw_lobs"; b = "throw_follows"; k = (lob - 0.12f) / 0.3f; }
                else if (lob < 0.72f) { a = "throw_follows"; b = ClogWalk[0]; k = (lob - 0.42f) / 0.3f; }
                else if (c.LobAt < 0f && wind < c.WindLen + 2f)
                {
                    // Reach for a skull over the first half of the wind up, wind back over the rest, then hold until the lob.
                    float u = Mathf.Clamp01(wind / c.WindLen);
                    if (u < 0.54f) { a = ClogWalk[0]; b = "throw_reaches"; k = u / 0.54f; } else { a = "throw_reaches"; b = "throw_winds"; k = (u - 0.54f) / 0.46f; }
                }
                else
                {
                    c.LobAt = -1f; c.WindAt = -1f;
                    c.Phase = (c.Phase + moved / CloggerStride) % 1f;
                    float f = c.Phase * ClogWalk.Length; int i0 = Mathf.FloorToInt(f) % ClogWalk.Length;
                    a = ClogWalk[i0]; b = ClogWalk[(i0 + 1) % ClogWalk.Length]; k = f - Mathf.Floor(f);
                }
                c.Body.Root.transform.SetPositionAndRotation(WorldKit.ToWorld(x, y), WorldKit.Facing(en.Facing[s]));
                c.Body.Root.transform.position += clogLook.TableOffset;
                c.Body.Root.SetActive(FogRenderer.Revealed(cur, x, y));
                clogLook.Pose(c.Body, a, b, k);
                EnemyPresence.Show(s, c.Body.Root);
            }
            List<int> gone = null;
            foreach (var kv in clogs) if (!kv.Value.Seen) (gone ??= new List<int>()).Add(kv.Key);
            if (gone != null) foreach (var s in gone) { EnemyPresence.Release(s, clogs[s].Body.Root); clogs.Remove(s); }
        }
    }
}
