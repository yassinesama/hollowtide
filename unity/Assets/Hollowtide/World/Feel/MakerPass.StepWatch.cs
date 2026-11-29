using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // The step check the proof scenes turn on round a machine: no drawn piece may jump between two frames.
    // Split out of MakerPass.cs (FTT-413, docs/design/file-split-scheme.md): no behaviour change.
    public sealed partial class MakerPass
    {
        // FTT-321 (his "one move per piece, no piece ever jumps"): the step check. While it is on (a scene turns it on round a machine), every drawn
        // piece's place is noted each frame, the belt items and the pieces riding the machine alike (BeltRenderer and MakerPass.Set call
        // StepNote). A piece inside the region whose place has no piece within a quarter tile of it in the frame before is a jump: counted,
        // the largest step kept, and said where. PlantJump moves one noted piece a half metre once, to prove the check goes red.
        public const float StepLimit = 0.25f;
        public static int StepJumps; public static float StepMax; public static string StepWhere = ""; public static Vector3 StepAt;   // StepAt: where the last jump landed
        public static float PlantJump;
        public static float RouterRate;   // FTT-499 (rules 158): a router (junction, overflow) moves a thing up to 0.6 m a tick, 4.8 times a belt; a piece near one may move this many metres a second (a scene sets it with OnRouter, 0 for none)
        public static System.Func<Vector3, bool> OnRouter;
        public static float StepRate;   // metres a second a piece may move on its way (belt speed times game speed); the limit of a frame is StepLimit plus this times the frame's seconds, so a fast game never raises false alarms
        public static int StepSeen;   // pieces noted inside the region since StepWatch: proof the watch watches something
        static bool stepOn; static Vector2 stepCentre; static float stepRadius;
        static int stepFrame = -1;
        static readonly List<Vector3> stepNow = new List<Vector3>(), stepPrev = new List<Vector3>();
        static readonly List<string> stepNowTag = new List<string>(), stepPrevTag = new List<string>();
        static int stepLogged;   // one log line per jump, the first 30 of a watch

        public static void StepWatch(Vector2 centre, float radius)
        {
            stepOn = true; stepCentre = centre; stepRadius = radius; StepJumps = 0; StepSeen = 0; StepMax = 0f; StepWhere = ""; stepNow.Clear(); stepPrev.Clear(); stepNowTag.Clear(); stepPrevTag.Clear(); stepLogged = 0; JerkJumps = 0; JerkSeen = 0; JerkWhere = ""; tracks.Clear(); stepFrame = -1;
        }
        public static void StepStop() { stepOn = false; }
        public static bool StepIsOn => stepOn;

        // FTT-405 (his order: measure the error, not the step): a machine piece is the same object frame to frame, so its place is predicted from its own last move (where it was plus how far it went the frame before)
        // and a pop is the distance from that place, 0.25 m at any speed (a ride at game speed x3 moves 0.4 m a frame and is no error). PlantMachine moves one machine piece by that many metres once, to prove the check.
        public const float JerkLimit = 0.28f;   // a piece set going or slowed at game speed x3 changes its step by up to 0.25 m a frame (build 4ea9e966: ten of 794 at exactly 0.25); a planted 0.3 m is still over it
        public static float PlantMachine; public static int JerkJumps, JerkSeen; public static string JerkWhere = "";
        struct Track { public Vector3 Pos, Vel; public int Frame; }
        static readonly Dictionary<object, Track> tracks = new Dictionary<object, Track>();
        static void Jerk(Vector3 p, string tag, object id)
        {
            bool had = tracks.TryGetValue(id, out var t) && t.Frame == Time.frameCount - 1;
            bool riding = had && t.Vel.sqrMagnitude > 4e-4f;   // a piece that was moving: one that starts from rest or stops moves a whole frame's step in one go, which is no pop
            if (PlantMachine > 0f && riding && InStepRegion(p)) { p += new Vector3(PlantMachine, 0f, 0f); PlantMachine = 0f; }
            if (had && InStepRegion(p))
            {
                bool still = (p - t.Pos).sqrMagnitude < 4e-4f;
                if (riding && !still) JerkSeen++;
                float err = (p - (t.Pos + t.Vel)).magnitude;
                if (riding && !still && err >= JerkLimit) { JerkJumps++; JerkWhere = $"{tag} at ({p.x:0.00}, {p.y:0.00}, {p.z:0.00}) is {err:0.00} m from where its own last move put it"; if (stepLogged++ < 30) Debug.Log("jerk: " + JerkWhere + $", frame {Time.frameCount}"); }
                tracks[id] = new Track { Pos = p, Vel = p - t.Pos, Frame = Time.frameCount };
            }
            else tracks[id] = new Track { Pos = p, Vel = Vector3.zero, Frame = Time.frameCount };
        }

        public static void StepNote(Vector3 p, string tag = "piece", object id = null)
        {
            if (!stepOn) return;
            if (id != null) Jerk(p, tag, id);
            if (Time.frameCount != stepFrame) StepRoll();
            if (PlantJump > 0f && InStepRegion(p) && !tag.StartsWith("choreo") && !tag.StartsWith("belt unseen")) { p += new Vector3(PlantJump, 0f, PlantJump); PlantJump = 0f; }   // along both ground axes: whichever way the belt runs, the piece lands off its line, clear of the next piece 0.75 m on (build 5: a half metre along it landed 0.09 m from a neighbour) }
            if (InStepRegion(p) && !tag.StartsWith("choreo")) StepSeen++;
            stepNow.Add(p); stepNowTag.Add(tag);
        }

        static bool InStepRegion(Vector3 p) => (new Vector2(p.x, p.z) - stepCentre).sqrMagnitude <= stepRadius * stepRadius;

        // FTT-405: a piece riding up a steep ramp rises with the ground, that is no step. The distance counts the way along the ground and the change of its height above the ground.
        static float StepDistance(Vector3 a, Vector3 b)
        {
            float flat = new Vector2(a.x - b.x, a.z - b.z).magnitude;
            float above = (a.y - Ground.At(a.x, a.z)) - (b.y - Ground.At(b.x, b.z));
            return Mathf.Sqrt(flat * flat + above * above);
        }

        static void StepRoll()
        {
            float limitBase = StepLimit + StepRate * Time.unscaledDeltaTime;
            if (stepPrev.Count > 0)
                for (int n = 0; n < stepNow.Count; n++)
                {
                    var p = stepNow[n];
                    if (!InStepRegion(p) || stepNowTag[n].StartsWith("choreo") || stepNowTag[n].StartsWith("belt unseen")) continue;   // an item off the camera view is a neighbour for the ones in view but is not checked itself: nobody sees it appear   // the choreographed pieces are neighbours for the others; they come from nothing by design
                    float best = float.MaxValue; int near = -1;
                    for (int j = 0; j < stepPrev.Count; j++) { float d = StepDistance(p, stepPrev[j]); if (d < best) { best = d; near = j; } }
                    if (best < float.MaxValue) StepMax = Mathf.Max(StepMax, Mathf.Min(best, 5f));
                    float limit = limitBase + (RouterRate > 0f && OnRouter != null && OnRouter(p) ? RouterRate * Time.unscaledDeltaTime : 0f);
                    if (best >= limit && stepLogged++ < 30)
                        Debug.Log($"step jump: {stepNowTag[n]} at ({p.x:0.00}, {p.y:0.00}, {p.z:0.00}), {best:0.00} m from the nearest piece a frame before ({(near >= 0 ? stepPrevTag[near] : "none")}), frame {Time.frameCount}, {Time.unscaledDeltaTime * 1000f:0} ms");
                    if (best >= limit) { StepJumps++; StepAt = p; StepWhere = $"a piece at ({p.x:0.00}, {p.y:0.00}, {p.z:0.00}) has nothing within {limit:0.00} m of it one frame before (nearest {best:0.00} m{(near >= 0 ? $", from ({stepPrev[near].x:0.00}, {stepPrev[near].y:0.00}, {stepPrev[near].z:0.00}) {stepPrevTag[near]}, this one {stepNowTag[n]}, ground {Ground.At(stepPrev[near].x, stepPrev[near].z):0.00} before and {Ground.At(p.x, p.z):0.00} now" : "")})"; }
                }
            stepPrev.Clear(); stepPrev.AddRange(stepNow); stepNow.Clear();
            stepPrevTag.Clear(); stepPrevTag.AddRange(stepNowTag); stepNowTag.Clear();
            stepFrame = Time.frameCount;
        }
    }
}
