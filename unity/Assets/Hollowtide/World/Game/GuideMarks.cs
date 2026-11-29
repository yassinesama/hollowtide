using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // The guided start in the world: gentle hints only (12 Nov, Yassine after playing guided-wood: the steps are free, any trees,
    // any belt route; sim dropped guided_spot and the enforced belt line). No gold square on a forced tile and no enforced strip.
    // What stays: the thing the step talks about (LookAt, a building: the stalled camp, the tower to feed) gets a gold arrow
    // bobbing over its roof and a gold ring at its foot; a belt step may show a faint dashed suggestion line he is free to ignore.
    // The trees a held lumber camp would reach blink in the world itself (WorkReach, WorldGame.ShowNodes), not here.
    public sealed class GuideMarks
    {
        // A muted gold for the suggestion dashes: a hint beside the bright arrow, never a rule.
        static readonly Color Muted = new Color(0.78f, 0.68f, 0.38f, 1f);
        const float Line = 0.14f, Lift = 0.06f;
        readonly Transform root;
        readonly System.Collections.Generic.List<Transform> strips = new System.Collections.Generic.List<Transform>();
        readonly Material faint;

        public GuideMarks(Transform parent)
        {
            root = new GameObject("guide marks").transform;
            root.SetParent(parent, false);
            faint = WorldKit.Flat(Muted);
            Hide();
        }

        void Hide()
        {
            foreach (var s in strips) if (s.gameObject.activeSelf) s.gameObject.SetActive(false);
        }

        // What was drawn this frame, for the parade check: the building given the arrow (0 none), the suggestion dashes.
        public static int ArrowOn, SuggestDashes; public static bool HeroArrow;   // HeroArrow: the arrow over the hero was drawn this frame (FTT-469)

        public void Show(RenderSnapshot cur, GroundMarks marks, BuildingRenderer buildings)
        {
            Hide();
            ArrowOn = 0; SuggestDashes = 0; HeroArrow = false;
            if (cur == null || !cur.TutActive || cur.TutFinished) return;
            // FTT-469 (his shot 28 Nov 19:46: at "Learn to move" the hero stood in the circle so small he could not see it): the first step puts a bobbing arrow over the hero's head, and takes it off the moment the step is done.
            HeroArrow = cur.TutStep == 0 && marks != null;
            if (cur.TutStep == 0) marks?.Now(GroundMarks.Kind.TargetArrow, new Vector3(cur.HeroX, Ground.At(cur.HeroX, cur.HeroY) + 2.6f + 0.2f * Mathf.Sin(Time.time * 4f), cur.HeroY), 0.9f, 1f);
            if (cur.TutHasSpot && cur.TutIsLine)
            {
                // A suggestion, not a rule: short thin dashes along content's optional helper path (sim's BeltLine, never
                // enforced), a muted gold, no end rings. No path given: nothing drawn (no made-up straight line).
                var line = cur.TutBeltLine;
                int dash = 0;
                for (int i = 1; i < line.Count; i++) Dashes(ref dash, WorldKit.ToWorld(line[i - 1].x, line[i - 1].y, Lift), WorldKit.ToWorld(line[i].x, line[i].y, Lift));
                SuggestDashes = dash;
            }
            if (cur.TutLookAt != 0 && buildings != null && buildings.Roof(cur.TutLookAt, out var mid, out float top, out _))
            {
                // The thing the step talks about: an arrow over its roof, a ring at its foot as wide as its footprint.
                marks?.Now(GroundMarks.Kind.GuideArrow, new Vector3(mid.x, top + 1.2f + 0.15f * Mathf.Sin(Time.time * 4f), mid.z), 0.7f, 1f);
                ArrowOn = cur.TutLookAt;
                float half = 1.5f;
                for (int i = 0; i < cur.BuildingCount; i++) if (cur.BuildingId[i] == cur.TutLookAt) { half = Mathf.Max(WorldKit.FootHalf(cur, i).x, WorldKit.FootHalf(cur, i).y); break; }
                marks?.Now(GroundMarks.Kind.GuideRing, new Vector3(mid.x, Ground.At(mid.x, mid.z) + Lift, mid.z), half * 2.4f + 0.3f * (0.55f + 0.45f * Mathf.Sin(Time.time * 4f)), 0.9f);
            }
        }

        // Dashes 0.5 m long every 1.2 m from a to b, from a pool that grows as long lines need it.
        void Dashes(ref int i, Vector3 a, Vector3 b)
        {
            var d = b - a; d.y = 0f;
            float len = d.magnitude;
            if (len < 0.01f) return;
            var dir = d / len; var rot = Quaternion.LookRotation(dir);
            for (float at = 0.3f; at < len; at += 1.2f, i++)
            {
                while (strips.Count <= i) strips.Add(WorldKit.Box(root, Vector3.zero, Quaternion.identity, Vector3.one, faint).transform);
                var s = strips[i];
                s.gameObject.SetActive(true);
                s.SetPositionAndRotation(a + dir * (at + 0.25f), rot);
                s.localScale = new Vector3(0.12f, Line * 0.3f, 0.5f);
            }
        }

        static void Place(Transform t, Vector3 at, Vector3 size)
        {
            t.gameObject.SetActive(true);
            t.SetPositionAndRotation(at, Quaternion.identity);
            t.localScale = size;
        }
    }
}
