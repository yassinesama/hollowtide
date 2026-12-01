using System;

namespace Hollowtide.Bridge
{
    // The players' games, sent to our server so we can replay them (1 Dec, his ask: "capture their events ... to replay the games
    // they've been playing in that build ... see when it became frustrating or boring"; why note docs/why/GameUpload.md). Web only,
    // never a check run, a replay or a bot. Each game gets a random id; the player is the leaderboard's hidden device id, no name
    // unless they type one at the end. Every send is the WHOLE game so far (the save text: header with map, seed, rules, then every
    // command), so the server just keeps the longest copy: nothing is ever glued together. The browser side (GameUpload.jslib) also
    // sends every minute and when the tab is hidden or closed. Server: game/server/worker.js.
    public static class GameUpload
    {
        public const string Server = "https://feed-the-towers.marmita.workers.dev";
        const double KeepEvery = 5.0;   // seconds between copies handed to the browser

        static string game, device, name = "";
        static int lastPhase = -1;
        static bool ended;
        static readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();
        static Hollowtide.Game.Sim last;

        static bool Web => UnityEngine.Application.platform == UnityEngine.RuntimePlatform.WebGLPlayer;

        // A new game starts (also a restart or a resumed save): the game before it is sent once more as left for the menu.
        public static void Start(Hollowtide.Game.Sim sim, string deviceId)
        {
            if (!Web || TestRun.Muted) return;
            if (game != null && !ended) Send("menu");
            game = Guid.NewGuid().ToString("N");
            device = deviceId;
            name = "";
            lastPhase = -1;
            ended = false;
            last = sim;
            clock.Restart();
            Keep(sim);
        }

        // After each tick: a copy every few seconds, a send at each change of day part (the end of a wave is one) and at the end.
        public static void Tick(Hollowtide.Game.Sim sim)
        {
            if (game == null || ended || sim != last) return;
            int phase = (int)sim.State.Clock.Phase;
            bool turn = lastPhase >= 0 && phase != lastPhase;
            lastPhase = phase;
            bool over = sim.Outcome != Hollowtide.Game.Outcome.Running;
            if (!turn && !over && clock.Elapsed.TotalSeconds < KeepEvery) return;
            clock.Restart();
            Keep(sim);
            if (over) { ended = true; Send("end"); }
            else if (turn) Send(phase == 0 ? "dawn" : "dusk");
        }

        // The nickname typed for the leaderboard goes on the game just played.
        public static void Name(string nick)
        {
            if (game == null || string.IsNullOrEmpty(nick)) return;
            name = nick;
            if (last != null) Keep(last);
            Send("name");
        }

        static void Keep(Hollowtide.Game.Sim sim)
        {
            string url = $"{Server}/replay?device={Uri.EscapeDataString(device ?? "none")}&game={game}&build={Uri.EscapeDataString(BuildStamp.BuiltAt + "-" + BuildStamp.Sim)}" + (name.Length > 0 ? "&name=" + Uri.EscapeDataString(name) : "");
            try { Hand(url, sim.SaveText()); }
            catch (Exception e) { UnityEngine.Debug.LogWarning("game upload: no copy: " + e.Message); }
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        static void Hand(string url, string text) => HollowtideGameKeep(url, text);
        static void Send(string why) => HollowtideGameSend(why);
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void HollowtideGameKeep(string url, string text);
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void HollowtideGameSend(string why);
#else
        static void Hand(string url, string text) { }
        static void Send(string why) { }
#endif
    }
}
