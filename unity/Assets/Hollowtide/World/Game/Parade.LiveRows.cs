using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Bridge;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Hollowtide.World
{
    // FTT-355 (his yes on FTT-344: new numbers with no new build): the proof of the live numbers in the game. Started with -liverows <file a>;
    // beside file a lie liverows-b.json (another good file) and liverows-bad.json (a file made for other rules), all made by content/live_rows.py
    // with the runner's life changed in a and b. In one launch: (a) a new game takes file a; (c) saved, another good file arrives, Continue keeps
    // file a's numbers; (b) a new game on the bad file keeps the built-in numbers. The save goes to a file of the scene's own, never his.
    public sealed partial class Parade
    {
        internal static readonly bool Scene_liverows = Scene("liverows", "maps/abbey", "proof", "-", "300", p => p.LiveRowsScene());  // 27 Nov (FTT-355): a new game takes a live numbers file, a save keeps its own, a file for other rules is refused

        const string LiveKind = "runner";

        IEnumerator LiveRowsScene()
        {
            string dir = ShotDir("liverows");
            var args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "-liverows");
            string fileA = at >= 0 && at + 1 < args.Length ? Path.GetFullPath(args[at + 1]) : null;
            if (fileA == null || !File.Exists(fileA)) { Check("started with -liverows <file a>", false, "no file a"); yield break; }
            string folder = Path.GetDirectoryName(fileA), fileB = Path.Combine(folder, "liverows-b.json"), fileBad = Path.Combine(folder, "liverows-bad.json");
            float LifeIn(string text) => (float)JObject.Parse((string)JObject.Parse(text)["files"]["enemies"])[LiveKind]["hp"];
            float builtIn = (float)JObject.Parse(Resources.Load<TextAsset>("Content/enemies").text)[LiveKind]["hp"];
            float lifeA = LifeIn(File.ReadAllText(fileA)), lifeB = File.Exists(fileB) ? LifeIn(File.ReadAllText(fileB)) : -1f;
            float Running()
            {
                if (!(runner.Sim is RealSim real)) return -1f;
                var t = real.Sim.Content.Tables; int k = t.FindEnemy(LiveKind);
                return k < 0 ? -1f : t.Enemies[k].Hp;
            }
            var said = new List<string>();
            Application.logMessageReceived += (text, stack, type) => { if (text.StartsWith("content: live rows")) said.Add(text); };
            SaveSlot.InitForCheck(Path.Combine(dir, "save-check.txt"));
            Debug.Log($"parade {scene}: runner life built-in {builtIn}, file a {lifeA}, file b {lifeB}");
            yield return WaitFor(() => ContentSource.LiveArrived, 10f);
            Check("the live file arrived", ContentSource.LiveArrived, fileA);

            IEnumerator NewGame()
            {
                bool started = false; int run = runner.RunNumber;
                ui.StartGame("play", () => started = true);
                yield return WaitFor(() => started && runner.RunNumber > run && runner.Cur != null && runner.Cur.Tick > 5 && WorldGame.Current != null, 60f);
                yield return new WaitForSeconds(1f);
            }

            // (a) a good file: the new game runs on it
            said.Clear();
            yield return NewGame();
            Check("(a) the runner has file a's life", Running() == lifeA && lifeA != builtIn, $"running {Running()}, file a {lifeA}, built-in {builtIn}");
            Check("(a) the log says live rows in use", said.Any(l => l.StartsWith("content: live rows in use")), string.Join(" | ", said));
            Check("(a) the stamp says live numbers", BuildStamp.Text.Contains("live numbers"), BuildStamp.Text);

            // (c) saved on file a; another good file arrives; Continue keeps file a's numbers
            bool left = false;
            ui.SaveAndLeave(() => left = true);
            yield return WaitFor(() => left, 10f);
            yield return StampShot(Path.Combine(dir, "a-live-numbers.png"));   // the menu's version line, on file a's game
            Check("(c) the save keeps its live rows", File.Exists(SaveSlot.LivePath), SaveSlot.LivePath);
            if (File.Exists(fileB)) ContentSource.GiveLiveText(File.ReadAllText(fileB));
            UiGameBridge.Saved = SaveSlot.Load(ContentSource.SaveContent());
            Check("(c) the save is offered", UiGameBridge.Saved != null, UiGameBridge.Saved != null ? $"the save of {UiGameBridge.Saved.MapName}, night {UiGameBridge.Saved.Night}, tick {UiGameBridge.Saved.EndTick}" : "no save found");
            if (UiGameBridge.Saved != null)
            {
                bool resumed = false;
                ui.ContinueSave(() => resumed = true);
                yield return WaitFor(() => resumed && runner.Cur != null && WorldGame.Current != null, 90f);
                yield return new WaitForSeconds(1f);
                Check("(c) Continue keeps file a's life while file b has arrived", Running() == lifeA && lifeB != lifeA, $"running {Running()}, file a {lifeA}, file b {lifeB}");
                Check("(c) the stamp still says live numbers", BuildStamp.Text.Contains("live numbers"), BuildStamp.Text);
            }

            // (b) a file for other rules: the new game keeps the built-in numbers and says why
            left = false; ui.SaveAndLeave(() => left = true);
            yield return WaitFor(() => left, 10f);
            if (File.Exists(fileBad)) ContentSource.GiveLiveText(File.ReadAllText(fileBad));
            said.Clear();
            yield return NewGame();
            Check("(b) the runner has the built-in life", Running() == builtIn, $"running {Running()}, built-in {builtIn}");
            Check("(b) the log says why the file was refused", said.Any(l => l.StartsWith("content: live rows refused")), string.Join(" | ", said));
            Check("(b) the stamp says content", !BuildStamp.Text.Contains("live numbers") && BuildStamp.Text.Contains("content "), BuildStamp.Text);
            left = false; ui.SaveAndLeave(() => left = true);
            yield return WaitFor(() => left, 10f);
            yield return StampShot(Path.Combine(dir, "b-content.png"));   // the menu's version line, on the built-in game
        }

        // The stamp up close (the lead's ask on build 26: the picture was taken under the "Building the world" cover): once no cover is up, the
        // bottom left corner of the screen, where the menu writes its version line (sim and content), cut from a full size picture.
        IEnumerator StampShot(string path)
        {
            yield return WaitFor(() => !UiGameBridge.WorldLoading && !SimRunner.Starting, 30f);
            FrameCap.Stir(); yield return null; yield return null;
            yield return new WaitForEndOfFrame();
            var full = ScreenCapture.CaptureScreenshotAsTexture();
            int w = Mathf.Max(1, Mathf.RoundToInt(full.width * 0.45f)), h = Mathf.Max(1, Mathf.RoundToInt(full.height * 0.10f));
            var corner = new Texture2D(w, h, TextureFormat.RGB24, false);
            corner.SetPixels(full.GetPixels(0, 0, w, h)); corner.Apply();
            File.WriteAllBytes(path, corner.EncodeToPNG());
            Object.Destroy(full); Object.Destroy(corner);
            Debug.Log($"parade {scene}: stamp picture {path} ({w} x {h}), the stamp reads: {BuildStamp.Text}");
        }
    }
}
