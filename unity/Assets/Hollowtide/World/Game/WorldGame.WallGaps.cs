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
            float beat = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f);
            for (int i = 0; i < cur.WallGapCount; i++)
            {
                float x = cur.WallGapX[i], y = cur.WallGapY[i];
                if (!FogRenderer.Revealed(cur, x, y)) continue;
                var at = WorldKit.ToWorld(x, y, 0.06f);
                marks.Now(GroundMarks.Kind.BloodGlow, at, 3.2f + 0.8f * beat, 0.7f + 0.3f * beat);
                marks.Now(GroundMarks.Kind.WarnRing, at, 1.8f + 0.6f * beat, 1f);
                marks.Now(GroundMarks.Kind.GapBeacon, at, 0.9f, 0.55f + 0.45f * beat);
                drawn++;
            }
            WallGapMarksDrawn = drawn;
        }
    }
}
