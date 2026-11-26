using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // 19 Nov, shift-audit: the posed monsters. Every posed kind is drawn by ONE presenter (PosedPresenter) from the "present" block of
    // its pose table; this file only hands it the game's frames and events. It replaced WorldGame.Clogger.cs, Catapult.cs,
    // Drakeling.cs, Ram.cs and Giant.cs (five copies of the same loop). What stays here is an effect that is no body: the thrown skulls.
    public sealed partial class WorldGame
    {
        // A new run starts this part again (WorldGame.PerRun: each part declares its own reset, beside its state).
        static readonly bool newRunPosed = PerRun(w => { w.posed?.NewRun(); w.junk.Clear(); });

        PosedPresenter posed;
        PosedPresenter Posed => posed ??= new PosedPresenter(transform, () => runner.Sim.EnemyNames,
            kind => { if (crowd != null) { crowd.SkipKinds ??= new HashSet<int>(); crowd.SkipKinds.Add(kind); } }, PosedImpact, (slot, fx, at, size) => crowd?.StatusLooks(slot, fx, false, at, size, Time.time));
        /// <summary>The posed monsters, for the proof scenes (bodies drawn, parts, counters by kind).</summary>
        public PosedPresenter PosedBodies => Posed;

        // A posed monster's strike lands: the spark, the dust and the camera shake its pose table asks for ("impact").
        void PosedImpact(PosedPresenter.Impact hit)
        {
            if (hit.Spark != null && hit.Spark.Length == 5) marks.Spawn(GroundMarks.Kind.Spark, hit.Point, hit.Spark[0], hit.Spark[1], hit.Spark[2], hit.Spark[3], hit.Spark[4]);
            if (hit.Dust) dusts?.Spawn(hit.Point);
            if (hit.Shake != null && hit.Shake.Length == 2)
            {
                if (hit.ShakeThere) ShakeAt(hit.Point, hit.Shake[0], hit.Shake[1]); else rig?.Shake(hit.Shake[0], hit.Shake[1]);
            }
        }

        static readonly int JunkThrown = (int)Hollowtide.Game.EventType.JunkThrown, JunkDropped = (int)Hollowtide.Game.EventType.JunkDropped;

        void ShowPosed(RenderSnapshot prev, RenderSnapshot cur, float alpha)
        {
            EnemyPresence.Keep();   // the click pick, the flight over rock and the left bodies, shared with the crowd
            ShowJunk();
            Posed.Show(prev, cur, alpha);
        }

        void PosedEvent(RenderSnapshot cur, WorldEvent e)
        {
            if (e.Type == JunkThrown || e.Type == JunkDropped) JunkEvent(cur, e);
            Posed.Event(cur, e);
        }

        // Rules 86 (sim 724c74d6): JunkThrown (Id the thrower, Pos where it lands on a belt) is a skull arcing from the thrower's hand
        // to the belt, 0.6 s; JunkDropped (Id the belt piece, Pos) a skull falling off an open belt end, 0.4 s. The skull then rides
        // the belt as the item "skull" (item_skull), drawn by the belts.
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

        void JunkEvent(RenderSnapshot cur, WorldEvent e)
        {
            if (e.Type == JunkThrown)
            {
                JunkThrownSeen++;
                int s = SimIds.IsEnemy(e.Id) ? SimIds.Slot(e.Id) : -1;
                var to = WorldKit.ToWorld(e.X, e.Y, 0.3f);
                var from = s >= 0 && s < cur.Enemies.High ? WorldKit.ToWorld(cur.Enemies.X[s], cur.Enemies.Y[s], 1.6f) : to + Vector3.up * 3f;
                JunkFly(from, to, 0.6f, 2f);
            }
            else
            {
                JunkDroppedSeen++;
                var at = WorldKit.ToWorld(e.X, e.Y, 0.4f);
                JunkFly(at, WorldKit.ToWorld(e.X, e.Y, 0f) + Vector3.down * 0.1f, 0.4f, 0.3f);
            }
        }
    }
}
