using System.Collections;
using System.IO;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // -swarmshots <folder> [tick] with -switch space=1.25: one picture of the same swarm, to compare
    // enemy spacings side by side, one launch per spacing. The clock stays stopped from the start, so
    // every launch applies the same commands on the same tick and stops on the same tick: Mountain
    // hold, a wooden wall across the neck, night 1, its first ten runners at the wall. The default tick
    // comes from a run of the sim: all ten reach the wall by tick 260 and the wall breaks near tick 290.
    // Writes <folder>/space-<value>.png and logs the numbers, then quits.
    public sealed class SwarmShot : MonoBehaviour
    {
        const float WallY = -12f, WallHalf = 24f, CameraDistance = 18f;   // about 60 pixels a runner on the 900 lines of feel_run.sh
        static readonly Vector2 Spot = new Vector2(-1f, -10f);

        public SimRunner Runner;
        public UiGameBridge Ui;
        public string Folder, Space = "1.0";
        public int Tick = 270;

        void Send(string name, UiCommand command) => Ui.Send(command, r => Debug.Log($"swarm: {name} {(r.ok ? "ok" : r.reason)}"));

        IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(3f);   // the world's models are built
            Send("wood", new DebugGive { item = "wood", count = 2000 });
            Send("reveal", new DebugRevealAll { on = true });
            Send("fire", new DebugFireImmortal { on = true });
            Send("wall", new PlaceWall { kind = "palisade", from = new Vector2(-WallHalf, WallY), to = new Vector2(WallHalf, WallY) });
            Send("night", new DebugSetPhase { phase = "Night" });
            bool done = false;
            Runner.Advance(Tick, () => done = true);
            while (!done) yield return null;
            WorldGame.LookYaw = 0f;
            WorldGame.LookAt = Spot;
            WorldGame.LookDistance = CameraDistance;
            yield return new WaitForSecondsRealtime(1.5f);   // the camera is there and the last tick is on screen
            Report();
            Directory.CreateDirectory(Folder);
            string file = Path.Combine(Folder, $"space-{Space}.png");
            ScreenCapture.CaptureScreenshot(file);
            Debug.Log("swarm: saved " + file);
            yield return new WaitForSecondsRealtime(1.5f);
            Application.Quit();
        }

        // How close the runners really stand, and how big one is drawn, in metres.
        void Report()
        {
            var s = Runner.Cur;
            var en = s.Enemies;
            int count = 0;
            float closest = float.MaxValue, nearSum = 0f;
            for (int a = 0; a < en.High; a++)
            {
                if (!en.Alive[a]) continue;
                count++;
                float near = float.MaxValue;
                for (int b = 0; b < en.High; b++)
                    if (b != a && en.Alive[b]) near = Mathf.Min(near, new Vector2(en.X[a] - en.X[b], en.Y[a] - en.Y[b]).magnitude);
                if (near == float.MaxValue) continue;
                nearSum += near;
                closest = Mathf.Min(closest, near);
            }
            Debug.Log($"swarm: space {Space}, tick {s.Tick}, {count} enemies, closest pair {closest:F2}, average gap to the nearest {(count > 0 ? nearSum / count : 0f):F2}");
            int runner = -1;
            var names = Runner.Sim.EnemyNames;
            string first = LookTable.Kinds("crowd").Length > 0 ? LookTable.Kinds("crowd")[0] : null;   // the first crowd kind of the look table: the runner
            for (int k = 0; k < names.Count; k++) if (names[k] == first) runner = k;
            var world = FindAnyObjectByType<WorldGame>();
            if (runner >= 0 && world != null)
            {
                var size = world.DrawnSize(runner);
                Debug.Log($"swarm: runner drawn {size.x:F2} wide, {size.z:F2} long, {size.y:F2} tall");
            }
        }
    }
}
