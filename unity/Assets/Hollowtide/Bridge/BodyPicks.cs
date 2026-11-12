using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.Bridge
{
    // Where the World draws each body, so a click picks what the player sees (Yassine, 11 Nov: "I can't select an
    // enemy to attack with the hero"; a flyer drawn high or a big one clicked on its chest missed, the old pick only
    // looked 1.1 m around the ground spot). Each enemy drawer adds one answer: an enemy's box by its snapshot slot,
    // null when it does not draw that slot. Hero answers the hero's box. The bridge's picks fall back to a body a
    // metre up on the ground spot when nobody answers.
    public static class BodyPicks
    {
        public static readonly List<Func<int, Bounds?>> Enemy = new List<Func<int, Bounds?>>();
        public static readonly List<Func<int, Bounds?>> Unit = new List<Func<int, Bounds?>>();   // our units, by snapshot slot
        public static Func<Bounds?> Hero;

        public static Bounds? UnitBox(int slot)
        {
            for (int i = 0; i < Unit.Count; i++)
            {
                var b = Unit[i](slot);
                if (b.HasValue) return b;
            }
            return null;
        }

        public static Bounds? EnemyBox(int slot)
        {
            for (int i = 0; i < Enemy.Count; i++)
            {
                var b = Enemy[i](slot);
                if (b.HasValue) return b;
            }
            return null;
        }

        // The box of every renderer under a model, null when it has none switched on.
        public static Bounds? Of(Transform model)
        {
            if (model == null) return null;
            Bounds? all = null;
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;   // bodies only: no trails, lines or effects (the particle module is not in this project)
                if (all.HasValue) { var b = all.Value; b.Encapsulate(r.bounds); all = b; }
                else all = r.bounds;
            }
            return all;
        }

        // How far the screen point is from the box drawn on screen, as a share of the box's size there: below 1 is on
        // or near the body (slackPx pixels around it count, so a small body far away is still easy to hit).
        public static float ScreenScore(Camera cam, Bounds box, Vector2 screen, float slackPx)
        {
            var c = box.center; var e = box.extents;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                var corner = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
                var p = cam.WorldToScreenPoint(corner);
                if (p.z <= 0f) return float.MaxValue;
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
            }
            float hx = (maxX - minX) * 0.5f + slackPx, hy = (maxY - minY) * 0.5f + slackPx;
            float dx = (screen.x - (minX + maxX) * 0.5f) / hx, dy = (screen.y - (minY + maxY) * 0.5f) / hy;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }
    }
}
