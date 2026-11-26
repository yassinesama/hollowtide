using UnityEngine;
using Hollowtide.Bridge;

namespace Hollowtide.World
{
    // 26 Nov (FTT-292, his "there was a hole in my wall I could not see with my eyes"): every hole in a wall line that walking monsters pass
    // through, as the rules list them (snapshot WallGapCount, X, Y: World.WallGaps, no second guess here), is marked in bright red from the
    // normal camera height: a pulsing red glow and ring on the ground and a red column standing in it. Only where the fog is lifted. The
    // marks are drawn each frame, so a hole built over loses its mark the frame the rules stop listing it.
    public sealed partial class WorldGame
    {
        public int WallGapMarksDrawn { get; private set; }   // checks: holes marked this frame

        void ShowWallGaps(RenderSnapshot cur)
        {
            int drawn = 0;
            float beat = 0.5f + 0.5f * Mathf.Sin(Time.time * 7f);
            for (int i = 0; i < cur.WallGapCount; i++)
            {
                float x = cur.WallGapX[i], y = cur.WallGapY[i];
                if (!FogRenderer.Revealed(cur, x, y)) continue;
                var at = WorldKit.ToWorld(x, y, 0.06f);
                // A red patch filling the gap and the ground round it (two layers, so it is solid), two rings, and a pillar standing above the
                // wall top (a wall is about 2 m: the pillar is 1.6 m wide and 6.4 m tall, pulsing in strength).
                marks.Now(GroundMarks.Kind.BloodGlow, at, 4.2f + 1.2f * beat, 1f);
                marks.Now(GroundMarks.Kind.BloodGlow, at, 3f + 0.8f * beat, 1f);
                marks.Now(GroundMarks.Kind.WarnRing, at, 2.6f + 1.0f * beat, 1f);
                marks.Now(GroundMarks.Kind.WarnRing, at, 3.4f + 1.4f * beat, 0.8f);
                marks.Now(GroundMarks.Kind.GapBeacon, at, 1.6f, 0.45f + 0.55f * beat);
                drawn++;
            }
            WallGapMarksDrawn = drawn;
        }
    }
}
