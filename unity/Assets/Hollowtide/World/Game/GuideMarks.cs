using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // The guided start in the world (12 Nov, docs/DESIGN.md "the guided start"; sim 425fc3f, TutorialView): while a step wants a
    // building at one place, a gold square pulses on those tiles (only that place is accepted); while it wants a belt, a gold strip
    // runs from its start to its end with a ring at each end; the thing the step talks about (LookAt, a building: the stalled
    // camp, the tower to feed) gets a gold arrow bobbing over its roof and a gold ring at its foot. Gold, never the red of enemies.
    public sealed class GuideMarks
    {
        static readonly Color Gold = new Color(1f, 0.82f, 0.2f, 1f);
        const float Line = 0.14f, Lift = 0.06f;
        readonly Transform root;
        readonly Transform[] sides = new Transform[4];
        readonly System.Collections.Generic.List<Transform> strips = new System.Collections.Generic.List<Transform>();
        readonly Material mat;

        public GuideMarks(Transform parent)
        {
            root = new GameObject("guide marks").transform;
            root.SetParent(parent, false);
            mat = WorldKit.Flat(Gold);
            for (int i = 0; i < 4; i++) sides[i] = WorldKit.Box(root, Vector3.zero, Quaternion.identity, Vector3.one, mat).transform;
            Hide();
        }

        void Hide()
        {
            foreach (var s in sides) if (s.gameObject.activeSelf) s.gameObject.SetActive(false);
            foreach (var s in strips) if (s.gameObject.activeSelf) s.gameObject.SetActive(false);
        }

        // What was drawn this frame, for the parade check: the square's centre and side (null none), the building given the arrow (0 none).
        public static Vector3? SquareAt; public static float SquareSide; public static int ArrowOn;

        public void Show(RenderSnapshot cur, GroundMarks marks, BuildingRenderer buildings)
        {
            Hide();
            SquareAt = null; ArrowOn = 0;
            if (cur == null || !cur.TutActive || cur.TutFinished) return;
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 4f);
            if (cur.TutHasSpot && !cur.TutIsLine)
            {
                // The square on the step's tiles: its side the building's size, a little wider as it pulses.
                float side = Mathf.Max(1, cur.TutTiles) * RenderSnapshot.TileSize + 0.2f * pulse;
                float h = Ground.At(cur.TutSpotX, cur.TutSpotY) + Lift;
                var c = new Vector3(cur.TutSpotX, h, cur.TutSpotY);
                float half = side * 0.5f;
                Place(sides[0], c + new Vector3(0f, 0f, half), new Vector3(side + Line, Line * 0.5f, Line));
                Place(sides[1], c - new Vector3(0f, 0f, half), new Vector3(side + Line, Line * 0.5f, Line));
                Place(sides[2], c + new Vector3(half, 0f, 0f), new Vector3(Line, Line * 0.5f, side + Line));
                Place(sides[3], c - new Vector3(half, 0f, 0f), new Vector3(Line, Line * 0.5f, side + Line));
                marks?.Now(GroundMarks.Kind.GuideArrow, c + Vector3.up * (1.6f + 0.15f * Mathf.Sin(Time.time * 4f)), 0.6f, 1f);
                SquareAt = c; SquareSide = side;
            }
            else if (cur.TutHasSpot && cur.TutIsLine)
            {
                // The belt to draw: the step's tile line when sim gives it (the same points ui's belt ghost draws, round its
                // corners), else straight from its start to its end; a ring at each end.
                var line = cur.TutBeltLine;
                Vector3 a, b;
                if (line.Count >= 2)
                {
                    for (int i = 1; i < line.Count; i++) Segment(i - 1, WorldKit.ToWorld(line[i - 1].x, line[i - 1].y, Lift), WorldKit.ToWorld(line[i].x, line[i].y, Lift), pulse);
                    a = WorldKit.ToWorld(line[0].x, line[0].y, Lift); b = WorldKit.ToWorld(line[line.Count - 1].x, line[line.Count - 1].y, Lift);
                }
                else
                {
                    a = WorldKit.ToWorld(cur.TutFromX, cur.TutFromY, Lift); b = WorldKit.ToWorld(cur.TutToX, cur.TutToY, Lift);
                    Segment(0, a, b, pulse);
                }
                marks?.Now(GroundMarks.Kind.GuideRing, a, 1.2f + 0.3f * pulse, 0.9f);
                marks?.Now(GroundMarks.Kind.GuideRing, b, 1.2f + 0.3f * pulse, 0.9f);
            }
            if (cur.TutLookAt != 0 && buildings != null && buildings.Roof(cur.TutLookAt, out var mid, out float top, out _))
            {
                // The thing the step talks about: an arrow over its roof, a ring at its foot as wide as its footprint.
                marks?.Now(GroundMarks.Kind.GuideArrow, new Vector3(mid.x, top + 1.2f + 0.15f * Mathf.Sin(Time.time * 4f), mid.z), 0.7f, 1f);
                ArrowOn = cur.TutLookAt;
                float half = 1.5f;
                for (int i = 0; i < cur.BuildingCount; i++) if (cur.BuildingId[i] == cur.TutLookAt) { half = cur.BuildingHalf[i]; break; }
                marks?.Now(GroundMarks.Kind.GuideRing, new Vector3(mid.x, Ground.At(mid.x, mid.z) + Lift, mid.z), half * 2.4f + 0.3f * pulse, 0.9f);
            }
        }

        // One straight piece of the belt line, from a pool that grows as long lines need it.
        void Segment(int i, Vector3 a, Vector3 b, float pulse)
        {
            var d = b - a; d.y = 0f;
            if (d.sqrMagnitude < 0.0001f) return;
            while (strips.Count <= i) strips.Add(WorldKit.Box(root, Vector3.zero, Quaternion.identity, Vector3.one, mat).transform);
            var s = strips[i];
            s.gameObject.SetActive(true);
            s.SetPositionAndRotation((a + b) * 0.5f, Quaternion.LookRotation(d.normalized));
            s.localScale = new Vector3(0.25f + 0.1f * pulse, Line * 0.5f, d.magnitude + 0.25f);   // a little longer, so the corners close
        }

        static void Place(Transform t, Vector3 at, Vector3 size)
        {
            t.gameObject.SetActive(true);
            t.SetPositionAndRotation(at, Quaternion.identity);
            t.localScale = size;
        }
    }
}
