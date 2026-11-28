using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "leaderboard" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_leaderboard = Scene("leaderboard", "maps/abbey", "proof", "-", "300", p => p.LeaderboardScene());  // 21 Nov (screens): only an abbey run counts on the board

        // leaderboard -map maps/abbey (21 Nov, card leaderboard): a board with a few runs already in it, then a real loss (bosses at
        // night until the fire goes out), the end of run screen, a name typed, Menu, the menu's board with the new run lit, then the
        // file read again as a reopened game would. A muted run keeps its board in check-board/, never on his. Four pictures.
        IEnumerator LeaderboardScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/leaderboard" : "../../../../Logs/leaderboard");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            IEnumerator Picture(string file) { Photo(System.IO.Path.Combine(dir, file)); yield return new WaitForEndOfFrame(); yield return null; }
            Check("the check board is not his board", TestRun.Muted && UiGameBridge.RunBoardFolder != DataDir.Data, "board folder " + UiGameBridge.RunBoardFolder);
            if (!TestRun.Muted) yield break;
            // A board with five runs from before: two of this device, three of other devices (as a hosted board would mix them).
            string folder = UiGameBridge.RunBoardFolder, file = System.IO.Path.Combine(folder, RunBoardPlan.FileName);
            System.IO.Directory.CreateDirectory(folder);
            RunLine Old(string id, string dev, string name, int n, float s, string date) => new RunLine { runId = id, device = dev, name = name, map = "abbey", nights = n, seconds = s, date = date, build = "proof", killed = n * 20, built = n * 3, minutes = n * 5 };
            var seed = new[] { Old("s1", "proof-device", "Yassine", 3, 95, "2026-11-19T20:00:00Z"), Old("s2", "other-1", "Ana", 9, 40, "2026-11-20T21:00:00Z"),
                               Old("s3", "other-2", "Bruno", 6, 210, "2026-11-20T22:00:00Z"), Old("s4", "proof-device", "Yassine", 1, 30, "2026-11-18T10:00:00Z"), Old("s5", "other-3", "Chloe", 4, 12, "2026-11-21T09:00:00Z") };
            System.IO.File.WriteAllText(file, RunBoardPlan.ToJson("proof-device", "Yassine", seed));
            UiGameBridge.ReopenRunBoard();
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            if (hud == null) { Check("the screen is up", false, "no HollowtideUI"); yield break; }
            // Lose for real: night, every boss kind at every rift, a fast clock, until the fire is out.
            Send(new DebugSetPhase { phase = "Night" }, "night");
            foreach (var k in ui.Catalog.enemyNames.Keys) if (ui.Catalog.IsBoss(k)) Send(new DebugSpawnEnemy { kind = k, count = 6 }, "boss " + k);
            runner.SetSpeed(3);
            // The score reaches the screens twice a second (NightTrialsView), a little after the loss itself: wait for both (21 Nov,
            // the first run checked at the loss's frame and read "score none").
            yield return WaitFor(() => ui.State.result == UiRunResult.Lost && ui.State.score != null, 240f);
            Check("the fire went out", ui.State.result == UiRunResult.Lost && ui.State.score != null, $"result {ui.State.result}, score {(ui.State.score != null ? ui.State.score.nightsSurvived + " nights" : "none")}");
            if (ui.State.result != UiRunResult.Lost) yield break;
            // The end of night panel comes first on a loss; its second button now leads to the score.
            for (int f = 0; f < 30; f++) yield return null;
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var np = typeof(HollowtideUI).GetField("nightPanel", flags)?.GetValue(hud) as NightPanel;
            if (np != null && np.CoversDefeat) typeof(NightPanel).GetMethod("Second", flags)?.Invoke(np, null);
            yield return WaitFor(() => hud.RunEndScreen.Showing, 10f);
            for (int f = 0; f < 20; f++) yield return null;
            Check("the end of run screen shows nights, time and rank", hud.RunEndScreen.Showing && hud.RunEndScreen.Words.Contains("Rank"), hud.RunEndScreen.Words);
            yield return Picture("1-end-of-run.png");
            hud.RunEndScreen.TypeName("Proof keeper");
            for (int f = 0; f < 10; f++) yield return null;
            yield return Picture("2-end-of-run-name-typed.png");
            string text = System.IO.File.ReadAllText(file);
            Check("the run is in the file under the typed name", text.Contains("\"Proof keeper\"") && RunBoardPlan.FromJson(text).runs.Count == seed.Length + 1, $"{RunBoardPlan.FromJson(text).runs.Count} runs in {file}");
            // Menu, then its Leaderboard.
            hud.RunEndScreen.PressMenu();
            yield return WaitFor(() => UiGameBridge.MenuUp, 10f);
            for (int f = 0; f < 20; f++) yield return null;
            hud.OpenBoard();
            for (int f = 0; f < 20; f++) yield return null;
            // Visible, not only open (21 Nov: the menu's HUD fade had the open board at alpha 0 and the rows still counted).
            Check("the menu's board lists every run, drawn", hud.BoardScreen.Visible && hud.BoardScreen.RowCount == seed.Length + 1, $"open {hud.BoardScreen.Open}, visible {hud.BoardScreen.Visible}, {hud.BoardScreen.RowCount} rows");
            yield return Picture("3-menu-leaderboard.png");
            // Closed and reopened: the file read again from nothing.
            hud.BoardScreen.Hide();
            UiGameBridge.ReopenRunBoard();
            hud.OpenBoard();
            for (int f = 0; f < 20; f++) yield return null;
            int found = -1;
            ui.RunBoard.Top(RunBoardPlan.BoardSize, top => found = top.FindIndex(r => r.name == "Proof keeper"));
            Check("after a reopen the run is still on the board", hud.BoardScreen.Visible && hud.BoardScreen.RowCount == seed.Length + 1 && found >= 0, $"visible {hud.BoardScreen.Visible}, {hud.BoardScreen.RowCount} rows, the new run at place {found + 1}");
            yield return Picture("4-menu-leaderboard-reopened.png");
            hud.BoardScreen.Hide();
        }
    }
}
