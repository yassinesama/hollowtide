using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "filmvideo" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_filmvideo = Scene("filmvideo", "maps/test-flat-arena", "video", "-", "-", p => p.FilmVideoScene());

        // ---------- a whole film made into a video for his phone (24 Nov, design) ----------
        // He wants to watch a film on his iPhone away from this Mac. -filmvideo "<film id>:<out.mp4>" (parade.sh passes PARADE_FILMVIDEO;
        // the default film is the brain that passed night 8, the default file Logs/filmvideo/<film id>.mp4): the whole film from its
        // first tick to its last, the camera over the fire, the top strip on screen and the film bar hidden, days at 12 times speed and
        // nights at 4, a line at the bottom saying which night and which speed. 30 pictures a second, each read off the screen and
        // handed straight to ffmpeg (H.264 for an iPhone, about 1.5 Mbit/s): no picture files on disk. The film runs on a clock this
        // scene moves a 30th of a second per picture (SimRunner.BeginPacedClock), so the video's pace is even however slow a picture is.
        IEnumerator FilmVideoScene()
        {
            // parade limit: 2400
            var args = TestRun.Args;
            int ai = System.Array.IndexOf(args, "-filmvideo");
            string spec = ai >= 0 && ai + 1 < args.Length ? args[ai + 1] : "";
            int colon = spec.IndexOf(':');
            string id = colon >= 0 ? spec.Substring(0, colon) : spec, outFile = colon >= 0 ? spec.Substring(colon + 1) : "";
            if (string.IsNullOrEmpty(id)) id = "brain-that-passed-night-8-full-game-all-nights-normal-waves-abbey-1";
            if (string.IsNullOrEmpty(outFile)) outFile = System.IO.Path.Combine(ShotDir("filmvideo"), id + ".mp4");
            const string Ffmpeg = "/opt/homebrew/bin/ffmpeg", Ffprobe = "/opt/homebrew/bin/ffprobe";
            const int Fps = 30, DaySpeed = 12, NightSpeed = 4;
            var films = ReplayStore.Films();
            var pick = films.Find(f => (f.id == id || System.IO.Path.GetFileNameWithoutExtension(f.path) == id) && ReplayStore.FilmNotPlayable(f) == null);
            Check("film found", pick != null, $"{films.Count} films, {(pick != null ? "playing " + pick.id + ", " + pick.ticks + " ticks" : "no playable " + id)}");
            Check("ffmpeg there", System.IO.File.Exists(Ffmpeg), Ffmpeg);
            if (pick == null || !System.IO.File.Exists(Ffmpeg)) yield break;
            bool started = false;
            ui.StartReplay("film:" + pick.id, () => started = true);
            yield return WaitFor(() => started && ui.ReplayOn && Cur != null, 30f);
            var rp = ui.Replay;
            Check("film opens", ui.ReplayOn && runner.Sim is FilmSource && rp != null && rp.ticks > 0, $"{rp?.ticks} ticks, source {runner.Sim?.GetType().Name}");
            if (!(runner.Sim is FilmSource) || rp == null) yield break;
            int lastTick = rp.ticks;
            ui.ReplayControl(new UiReplayCommand { play = false, followHero = false, seekTick = 0 });
            yield return null;
            yield return WaitFor(() => !ui.Replay.seeking, 10f);
            yield return WaitFor(() => !UiGameBridge.WorldLoading, 30f);
            yield return new WaitForSecondsRealtime(1f);
            // The film bar hidden (a see through group over it: the screens show it again every frame).
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            var barField = typeof(HollowtideUI).GetField("replayView", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var barView = hud != null && barField != null ? barField.GetValue(hud) : null;
            var barRoot = barView?.GetType().GetProperty("Root")?.GetValue(barView) as RectTransform;
            CanvasGroup barGroup = null;
            if (barRoot != null) { barGroup = barRoot.GetComponent<CanvasGroup>(); if (barGroup == null) barGroup = barRoot.gameObject.AddComponent<CanvasGroup>(); barGroup.alpha = 0f; }
            // The line at the bottom: our own small canvas.
            var lineGo = new GameObject("filmvideo line");
            var lineCanvas = lineGo.AddComponent<Canvas>(); lineCanvas.renderMode = RenderMode.ScreenSpaceOverlay; lineCanvas.sortingOrder = 999;
            var plate = new GameObject("plate").AddComponent<UnityEngine.UI.Image>(); plate.transform.SetParent(lineGo.transform, false); plate.color = new Color(0f, 0f, 0f, 0.6f);
            var prt = plate.rectTransform; prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0.5f, 0f); prt.anchoredPosition = new Vector2(0f, 18f); prt.sizeDelta = new Vector2(300f, 34f);
            var line = new GameObject("text").AddComponent<UnityEngine.UI.Text>(); line.transform.SetParent(plate.transform, false);
            line.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); line.fontSize = 20; line.color = Color.white; line.alignment = TextAnchor.MiddleCenter;
            var lrt = line.rectTransform; lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one; lrt.offsetMin = lrt.offsetMax = Vector2.zero;
            // The camera frames the defence from the game's own state (24 Nov, design: "the camera over the fire cuts the wall and the
            // fight at the bottom edge"): the fire, every tower standing, both ends of every wall piece, and the road just outside each
            // wall (6 m on from the wall, away from the fire). Their box is taken again every second of video; the camera's middle eases
            // to its middle and its distance only grows, slowly, until the box's corners sit inside the picture: steady, no jumps.
            var rig = WorldGame.Current.Rig;
            var cam = Camera.main;
            var buildingNames = runner.Sim.BuildingNames;
            Rect Defence()
            {
                var c = Cur;
                float x0 = c.HearthX - 6f, x1 = c.HearthX + 6f, y0 = c.HearthY - 6f, y1 = c.HearthY + 6f;
                void Take(float x, float y) { x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y); }
                for (int i = 0; i < c.BuildingCount; i++)
                {
                    int k = c.BuildingKind[i];
                    if (k >= 0 && k < buildingNames.Count && LookTable.BuildingWord(buildingNames[k], "tower") != null) Take(c.BuildingX[i], c.BuildingY[i]);
                }
                for (int i = 0; i < c.WallCount; i++)
                {
                    Take(c.WallFromX[i], c.WallFromY[i]); Take(c.WallToX[i], c.WallToY[i]);
                    var mid = new Vector2((c.WallFromX[i] + c.WallToX[i]) / 2f, (c.WallFromY[i] + c.WallToY[i]) / 2f);
                    var outward = mid - new Vector2(c.HearthX, c.HearthY);
                    if (outward.sqrMagnitude > 0.01f) { var road = mid + outward.normalized * 6f; Take(road.x, road.y); }
                }
                return Rect.MinMaxRect(x0, y0, x1, y1);
            }
            var box = Defence();
            var focus = WorldKit.ToWorld(box.center.x, box.center.y);
            float distance = 35f;
            rig.Locked = false; rig.Jump(focus, distance);
            // How far the box's corners stand outside the picture (0 when all are in, with a small margin).
            float Outside()
            {
                if (cam == null) return 0f;
                float worst = 0f;
                foreach (var (x, y) in new[] { (box.xMin, box.yMin), (box.xMin, box.yMax), (box.xMax, box.yMin), (box.xMax, box.yMax) })
                {
                    var v = cam.WorldToViewportPoint(WorldKit.ToWorld(x, y));
                    if (v.z <= 0f) return 1f;
                    worst = Mathf.Max(worst, 0.04f - v.x, v.x - 0.96f, 0.1f - v.y, v.y - 0.9f);   // the top strip and the bottom line keep their bands
                }
                return worst;
            }
            // Before the first picture: widened at once to the box of tick 0 (the camera settles a few frames).
            for (int k = 0; k < 40 && Outside() > 0f && distance < rig.MaxDistance; k++) { distance *= 1.05f; rig.Jump(focus, distance); yield return null; }
            // ffmpeg reads raw pictures on its input (rows bottom up, hence vflip) and writes the phone's video.
            int w = Screen.width, h = Screen.height;
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(outFile)));
            if (System.IO.File.Exists(outFile)) System.IO.File.Delete(outFile);
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var psi = new System.Diagnostics.ProcessStartInfo(Ffmpeg,
                $"-y -loglevel error -f rawvideo -pix_fmt rgb24 -s {w}x{h} -r {Fps} -i - -vf vflip,scale=1280:720 -c:v libx264 -preset veryfast -b:v 1500k -maxrate 2000k -bufsize 3000k -pix_fmt yuv420p -movflags +faststart -an \"{outFile}\"")
            { UseShellExecute = false, RedirectStandardInput = true, CreateNoWindow = true };
            System.Diagnostics.Process ff = null;
            try { ff = System.Diagnostics.Process.Start(psi); } catch (System.Exception e) { Debug.Log("parade filmvideo: ffmpeg did not start: " + e.Message); }
            Check("ffmpeg started", ff != null, $"{w} x {h} screen to 1280 x 720 at {Fps} a second, into {outFile}");
            if (ff == null) { Object.Destroy(lineGo); yield break; }
            var pipe = ff.StandardInput.BaseStream;
            var grab = new Texture2D(w, h, TextureFormat.RGB24, false);
            var buf = new byte[w * h * 3];
            // The film on the scene's clock: each picture moves it a 30th of a second at the day's or the night's speed, and the
            // picture is taken once the film has stepped that far.
            ui.ReplayControl(new UiReplayCommand { play = false });
            runner.MaxSpeed = DaySpeed;
            double clockAt = runner.BeginPacedClock();
            Time.captureFramerate = Fps;
            int frames = 0, dayTicks = 0, nightTicks = 0, waits = 0, from = Cur.Tick, seen = Cur.Tick, stuck = 0, nightFrom = -1, nightShots = 0;
            double owed = 0; int baseDone = runner.TicksDone;
            float began = Time.realtimeSinceStartup;
            bool broken = false;
            while (Cur.Tick < lastTick - 1 && stuck < Fps * 5)
            {
                bool night = Cur.Phase != 0;
                int speed = night ? NightSpeed : DaySpeed;
                runner.SetSpeed(speed);
                line.text = (Cur.Phase == 2 ? "Night " : Cur.Phase == 1 ? "Dusk, night " : "Day ") + Cur.Day + ", " + speed + "x speed";
                // The framing: the box again every second of video, the middle eased toward it, the distance grown while a corner is out.
                if (frames % Fps == 0) box = Defence();
                var want = WorldKit.ToWorld(box.center.x, box.center.y);
                focus = Vector3.Lerp(focus, want, 0.03f);
                if (Outside() > 0f && distance < rig.MaxDistance) distance = Mathf.Min(rig.MaxDistance, distance * 1.003f);
                rig.Jump(focus, distance);
                // Nights 1, 5 and 8: the video's own picture 15 s into the night, for a look before he gets the video.
                if (Cur.Phase == 2) { if (nightFrom < 0) nightFrom = frames; } else nightFrom = -1;
                bool photoNow = nightFrom >= 0 && frames - nightFrom == Fps * 15 && (Cur.Day == 1 || Cur.Day == 5 || Cur.Day == 8);
                FrameCap.Stir();
                clockAt += 1.0 / Fps;
                owed += speed * 20.0 / Fps;
                runner.PacedClockTo(clockAt);
                // The film catches up before the picture (a short wait on the film's own thread, never the wall clock's pace).
                int due = baseDone + (int)owed - 1;
                float t0 = Time.realtimeSinceStartup;
                while (runner.TicksDone < due && Time.realtimeSinceStartup - t0 < (stuck > 0 ? 0.05f : 2f)) System.Threading.Thread.Sleep(1);
                if (runner.TicksDone < due && stuck == 0) waits++;
                yield return new WaitForEndOfFrame();
                if (Screen.width != w || Screen.height != h) { Debug.Log($"parade filmvideo: the window changed to {Screen.width} x {Screen.height}"); broken = true; break; }
                grab.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                grab.GetRawTextureData<byte>().CopyTo(buf);
                if (photoNow) { System.IO.File.WriteAllBytes(System.IO.Path.Combine(ShotDir("filmvideo"), $"night-{Cur.Day}.png"), grab.EncodeToPNG()); nightShots++; Debug.Log($"parade filmvideo: night {Cur.Day} pictured, tick {Cur.Tick}, camera {distance:0} m from ({box.center.x:0}, {box.center.y:0}), box {box.width:0} x {box.height:0}"); }
                try { pipe.Write(buf, 0, buf.Length); } catch (System.Exception e) { Debug.Log("parade filmvideo: ffmpeg stopped taking pictures: " + e.Message); broken = true; break; }
                frames++;
                int now = Cur.Tick, gained = Mathf.Max(0, now - seen);
                if (night) nightTicks += gained; else dayTicks += gained;
                stuck = gained > 0 ? 0 : stuck + 1;
                seen = now;
                if (frames % (Fps * 60) == 0) Debug.Log($"parade filmvideo: {frames / Fps / 60} min of video, tick {now} of {lastTick}, {line.text}, {Time.realtimeSinceStartup - began:0} s so far");
            }
            Time.captureFramerate = 0;
            runner.EndPacedClock();
            ui.ReplayControl(new UiReplayCommand { play = false });
            try { pipe.Close(); } catch (System.Exception) { }
            float closeAt = Time.realtimeSinceStartup;
            yield return WaitFor(() => ff.HasExited, 120f);
            Object.Destroy(grab); Object.Destroy(lineGo);
            if (barGroup != null) barGroup.alpha = 1f;
            Check("film played to its end", !broken && Cur.Tick >= lastTick - 8, $"ticks {from} to {Cur.Tick} of {lastTick}, {frames} pictures, {waits} waited over 2 s for the film, {Time.realtimeSinceStartup - began:0} s to make");
            // The file's length against the film's: its day ticks at 12 times and its night ticks at 4.
            double expected = dayTicks / (DaySpeed * 20.0) + nightTicks / (NightSpeed * 20.0);
            double length = -1;
            if (ff.HasExited && System.IO.File.Exists(outFile) && System.IO.File.Exists(Ffprobe))
            {
                var probe = new System.Diagnostics.ProcessStartInfo(Ffprobe, $"-v error -show_entries format=duration -of default=nw=1:nk=1 \"{outFile}\"") { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
                try { using (var p = System.Diagnostics.Process.Start(probe)) { string said = p.StandardOutput.ReadToEnd(); p.WaitForExit(10000); double.TryParse(said.Trim(), System.Globalization.NumberStyles.Float, inv, out length); } }
                catch (System.Exception e) { Debug.Log("parade filmvideo: ffprobe: " + e.Message); }
            }
            long bytes = System.IO.File.Exists(outFile) ? new System.IO.FileInfo(outFile).Length : 0;
            Check("video made, as long as the film at its speeds", ff.HasExited && ff.ExitCode == 0 && bytes > 0 && length >= expected * 0.9,
                $"{outFile}: {bytes / 1048576f:0.0} MB, {length:0} s long, the film's {dayTicks} day ticks at {DaySpeed}x and {nightTicks} night ticks at {NightSpeed}x make {expected:0} s, ffmpeg {(ff.HasExited ? "ended " + ff.ExitCode : "still running")} {Time.realtimeSinceStartup - closeAt:0} s after the last picture");
            Check("nights 1, 5 and 8 pictured", nightShots >= 3, $"{nightShots} pictures in {ShotDir("filmvideo")} (night-1.png, night-5.png, night-8.png), camera at last {distance:0} m");
            Debug.Log("parade filmvideo file: " + System.IO.Path.GetFullPath(outFile));
            bool left = false; ui.LeaveReplay(() => left = true); yield return WaitFor(() => left, 5f);
        }
    }
}
