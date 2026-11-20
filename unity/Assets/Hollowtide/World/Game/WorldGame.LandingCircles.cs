using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    public sealed partial class WorldGame
    {
        // A new run starts this part again (WorldGame.PerRun: each part declares its own reset, beside its state).
        static readonly bool newRunLandingCircles = PerRun(w => { w.landingCircles.Clear(); });

        // 17 Nov, Yassine: "When a zone tower shoots, I wanna see the zone where it will land so the player understands ...
        // have it light." From the throw (sim ShotLanding 57: the real landing spot after the lead, the blast radius, the
        // flight in ms) until the shot comes down (ProjectileLanded from the same shooter at that spot), a pale ring of the
        // blast's size lies on the ground there. It fades in and out, never flashes. One per rock: a catapult that throws
        // three rocks shows three. Only our towers' shots; an enemy's thrown pot shows none.
        struct LandingCircle { public int Shooter; public Vector2 At; public float Radius, Flight, Age, Out; }
        readonly List<LandingCircle> landingCircles = new List<LandingCircle>();
        const float CircleIn = 0.15f, CircleOut = 0.25f;
        public int LandingCirclesShown => landingCircles.Count;   // for the parade's check
        public int LandingCirclesEnded { get; private set; }   // faded out after their landing
        public static System.Action<Vector2, float, float> LandingCircleThrown;   // spot, radius, flight seconds: the parade's picture timing

        void LandingCircles(RenderSnapshot cur)
        {
            foreach (var e in runner.Events)
            {
                if (e.Type == Hollowtide.Core.CoreEvents.ShotLanding && SimIds.IsBuilding(e.Id) && e.Amount > 0f)
                {
                    var c = new LandingCircle { Shooter = e.Id, At = new Vector2(e.X, e.Y), Radius = e.Amount, Flight = e.Other / 1000f, Out = -1f };
                    landingCircles.Add(c);
                    LandingCircleThrown?.Invoke(c.At, c.Radius, c.Flight);
                }
                else if (e.Type == EventTypes.ProjectileLanded && SimIds.IsBuilding(e.Id))
                {
                    // The nearest open circle of that shooter within half a metre comes down.
                    int best = -1; float bd = 0.25f;
                    for (int i = 0; i < landingCircles.Count; i++)
                    {
                        var c = landingCircles[i];
                        if (c.Shooter != e.Id || c.Out >= 0f) continue;
                        float d = (c.At - new Vector2(e.X, e.Y)).sqrMagnitude;
                        if (d <= bd) { bd = d; best = i; }
                    }
                    if (best >= 0) { var c = landingCircles[best]; c.Out = 0f; landingCircles[best] = c; }
                }
            }
            // Ages run in game time (a paused game holds them, x3 runs them faster), the fade out in real time.
            float dt = Time.deltaTime, simDt = dt * Mathf.Max(0, runner.Speed);
            for (int i = landingCircles.Count - 1; i >= 0; i--)
            {
                var c = landingCircles[i];
                c.Age += simDt;
                if (c.Out < 0f && c.Age > c.Flight + 1f) c.Out = 0f;   // its landing was missed (a sim with no free slot): it goes anyway
                if (c.Out >= 0f) c.Out += dt;
                if (c.Out >= CircleOut) { landingCircles.RemoveAt(i); LandingCirclesEnded++; continue; }
                landingCircles[i] = c;
                if (!FogRenderer.Revealed(cur, c.At.x, c.At.y)) continue;
                float alpha = Mathf.Clamp01(c.Age / CircleIn);
                if (c.Out >= 0f) alpha *= 1f - c.Out / CircleOut;
                if (alpha <= 0.01f) continue;
                marks.Now(GroundMarks.Kind.LandingRing, WorldKit.ToWorld(c.At.x, c.At.y), 2f * c.Radius / GroundMarks.LandingEdge, alpha);
            }
        }
    }
}
