using System;
using System.Collections.Generic;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.Bridge
{
    // UiGameBridge, part: which game runs (a new run, a map, the guided games), the start menu, the save and Continue, replays and films, the settings.
    public sealed partial class UiGameBridge
    {
        // Play again: a fresh run on the same map with a new seed, then the UI clears itself.
        // Another world: "first" or "equilibrium" (content/maps/<id>.json). The map sets its own ring.
        public void RestartOnMap(string mapId, Action done)
        {
            runner.MapName = "maps/" + mapId;
            int ring = MapRing(runner.MapName, Catalog != null ? Catalog.maxRing : 0);
            if (Catalog != null) Catalog.maxRing = ring;
            runner.MaxRing = ring;
            Restart(done);
        }

        // The admin panel's ring buttons: a new run on that map with rings 0 up to this one open
        // (buildings, items and rifts of higher rings stay out), the bar rebuilt to match.
        public void RestartOnMapAtRing(string mapId, int ring, Action done)
        {
            runner.MapName = "maps/" + mapId;
            ring = Mathf.Clamp(ring, 0, 3);
            if (Catalog != null) Catalog.maxRing = ring;
            runner.MaxRing = ring;
            Restart(done);
        }

        // Which game runs: the menu's three choices. "play" the first map at level 1 with the ladder,
        // "tutorial" First Night, "sandbox" the equilibrium world. RealSim reads TutorialRun when it makes a sim.
        public static bool TutorialRun;
        // The guided game to play by its id (tutorial.json "games"), null for the file's start game. RealSim passes it as SimOptions.GuidedId.
        public static string GuidedRunId;
        bool startingGame;

        // A guided game's map from content (tutorial.json: each game names its map), the file's start game when id is null.
        string GuidedMap(string id)
        {
            if (runner.Sim is RealSim real)
            {
                var c = real.Sim.Content;
                if (id == null && c.GuidedStart >= 0 && c.GuidedStart < c.Guided.Count) return c.Guided[c.GuidedStart].Map;
                foreach (var plan in c.Guided) if (plan.Id == id && !string.IsNullOrEmpty(plan.Map)) return plan.Map;
            }
            Debug.LogWarning("guided game " + (id ?? "start") + ": no map in content, First Night's map instead");
            return GameMaps.Id(GameMaps.Tutorial);
        }

        // done always comes, even after a failure: the UI's menu closes on it. Modes (11 Nov start menu): "campaign"
        // the valley, "play" mountain hold (both a new game in the save slot), "endless" the endless world,
        // "tutorial" First Night, "sandbox" as endless, "map:<id>" a test map (never saved, so a test never
        // replaces the player's game).
        // ui's build bar (sim d264560, sim.Bill): what a kind costs now, whether the pile pays and what it lacks. False when the
        // game cannot say (no real sim, an unknown kind): the screen then keeps its own count.
        public bool TryBill(string kind, out string shortReason, Dictionary<string, int> pays, Dictionary<string, int> missing)
        {
            shortReason = null;
            var bill = runner.Sim is RealSim real ? real.Sim.Bill(kind) : null;
            if (bill == null) return false;
            shortReason = bill.Short;
            pays?.Clear(); missing?.Clear();
            if (bill.Pays != null && pays != null) foreach (var kv in bill.Pays) pays[kv.Key] = kv.Value;
            if (bill.Missing != null && missing != null) foreach (var kv in bill.Missing) missing[kv.Key] = kv.Value;
            return true;
        }

        // A tower kind's reach now with bought research (sim.GhostRange); -1 when the game cannot say.
        public float GhostRange(string kind) => runner.Sim is RealSim real ? real.Sim.GhostRange(kind) : -1f;

        // ui's placement tool, every frame a lumber camp or mine is held (12 Nov): the world makes the trees in its reach blink.
        public void HoldWorkReach(Vector2 ghostPos, float radius, bool trees) => WorkReach.Hold(ghostPos, radius, trees);

        public static float StartAskedAt = -1f; public static string StartAskedFor;
        // 19 Nov (his slow, frozen starts): the world builds in slices; while it does, ui keeps its loading picture up and shows the stage
        // and how far along (0 to 1). On from the first frame of a build until the built world has drawn once.
        public static bool WorldLoading; public static string WorldLoadingStage = ""; public static float WorldLoadingFraction;
        // ui 0645af4c reads them through IUiGame (it has no reference into Bridge). Also on while the sim starts (StartRun), before
        // the world's first slice.
        bool IUiGame.WorldLoading => WorldLoading || SimRunner.Starting;
        string IUiGame.WorldLoadingStage => SimRunner.Starting ? "Starting the game" : WorldLoadingStage;
        float IUiGame.WorldLoadingFraction => SimRunner.Starting ? 0f : WorldLoadingFraction;
        public void StartGame(string mode, Action done = null)
        {
            if (startingGame || SaveResume.Busy) { done?.Invoke(); return; }
            startingGame = true;
            StartAskedAt = UnityEngine.Time.realtimeSinceStartup; StartAskedFor = mode;   // the start's clock (19 Nov, his slow starts)
            // "guided:<id>" a guided game by its id (the finish card's Next), "guided:" the file's start game (sim 425fc3f).
            bool guided = mode != null && mode.StartsWith("guided:");
            GuidedRunId = guided && mode.Length > 7 ? mode.Substring(7) : null;
            TutorialRun = mode == "tutorial" || guided;
            bool test = mode != null && mode.StartsWith("map:");
            TestMapRun = test && !GameMaps.Playable(mode.Substring(4));   // the abbey from Play saves; Range and test-* do not
            SaveSlot.Held = false;
            bool fresh = mode == "play";
            OpeningPending = fresh;   // 26 Nov, FTT-270: only a new game opens with the camera glide, never a loaded save or a test map
            if (fresh) { SaveSlot.Clear(); SaveSlot.ResumeDiffers = false; SaveSlot.ResumedOther = false; Saved = null; }   // a new game takes the slot
            string map = test ? mode.Substring(4)
                : guided ? GuidedMap(GuidedRunId)
                : GameMaps.Id(mode == "tutorial" ? GameMaps.Tutorial : GameMaps.Play);
            mapFailedNow = false; MapCannotLoad = null;
            ContentSource.ForNewGame(saved: fresh);   // FTT-355: the live rows when they arrived and the rules take them, else built-in
            try { RestartOnMap(map, null); }
            catch (Exception e) { Debug.LogError("start game failed: " + e.Message); }
            startingGame = false;
            if (mapFailedNow) { MenuUp = true; SaveSlot.Held = true; runner.SetSpeed(0); done?.Invoke(); return; }   // stays on the menu, saying why
            MenuUp = false;
            runner.SetSpeed(1);
            done?.Invoke();
        }

        // The start menu (design and ui, 11 Nov). A plain launch opens on it with a paused stand-in run behind
        // (MainBoot sets MenuUp and SaveSlot.Held); nothing resumes by itself any more.
        public static bool MenuUp;
        /// <summary>A new game was just started: the world plays its opening camera glide once and clears this (WorldGame.Opening.cs).</summary>
        public static bool OpeningPending;
        // The one saved game, read at boot without replaying it; null when none.
        public static SaveSlot.Found Saved;
        // A test map from the menu's Tests row: its run never writes the save.
        public static bool TestMapRun;
        public bool MenuFirst => MenuUp;
        // The leaderboard's store (21 Nov, docs/why/RunBoard.md): the file on this device. A hosted store replaces it here only.
        // A muted check run (TestRun.Muted, the proof scenes and smokes) keeps its runs in a folder of its own, never on his board.
        static IRunBoard runBoard;
        public static string RunBoardFolder => TestRun.Muted ? System.IO.Path.Combine(DataDir.Data, "check-board") : DataDir.Data;
        public IRunBoard RunBoard => Board;
        static IRunBoard Board => runBoard ??= new HostedRunBoard(new LocalRunBoard(RunBoardFolder));
        // The hidden random id of this device, also what names the player's recorded games (GameUpload).
        public static string DeviceId => Board.Device;
        // Proof scenes: read the file again, as a closed and reopened game would.
        public static void ReopenRunBoard() => runBoard = null;
        // A test map from the Tests row (TestMapRun) never counts on the board.
        public bool RunCounts => !TestMapRun;

        public bool HasSave => Saved != null;
        public string SaveSummary
        {
            get
            {
                if (Saved == null) return null;
                string map = MapTitle(Saved.MapName) ?? GameMaps.Id(Saved.MapName);
                if (Saved.Night > 0) return $"Night {Saved.Night}, {map}";
                int minutes = Mathf.RoundToInt(Saved.EndTick * Hollowtide.Core.SimTime.Dt / 60f);
                return $"{map}, {minutes} min in";
            }
        }
        // The build, for the menu and the top strip (13 Nov night; ui's names): local build time in ISO ("2026-11-13T23:09", "editor"
        // in the editor), "quick" (Mono) or "full" (IL2CPP), the sim and content commits it was built on. BuildStamp.Text is one line.
        public string BuildTime => Hollowtide.Bridge.BuildStamp.BuiltAt;
        // 16 Nov: his Save was picked up; a file of his that did not parse is named, the built one was used.
        public string BuildKind => Hollowtide.Bridge.BuildStamp.Kind
            + (ContentSource.RepoMaps == null ? "" : ContentSource.RepoContent ? ", content from your folder" : ", maps from your folder")
            + (ContentSource.BadFiles.Count > 0 ? ", COULD NOT READ " + string.Join(", ", ContentSource.BadFiles) + " (built copy used)" : "");
        public string SimCommit => Hollowtide.Bridge.BuildStamp.Sim;
        public string ContentCommit => Hollowtide.Bridge.BuildStamp.Content;
        // FTT-355: the game in progress runs on live numbers (ContentCommit is then the live file's), for the screens' version line
        public bool LiveNumbers => ContentSource.LiveStamp != null;
        public float LoadProgress => SaveResume.Progress;
        // The Continue panel's numbers (13 Nov night): the tick reached and the tick to reach, "state" or "replay", and why a full
        // replay (the state's refusal in its words). Read any time; zeros when idle.
        public int LoadTickReached => SaveResume.TickReached;
        public int LoadTickTarget => SaveResume.TickTarget;
        public string LoadWay => SaveResume.Way;
        public string LoadWhyReplay => SaveResume.WhyReplay;
        // After Continue: why the game shown is not exactly his (the replay ended at another tick or state), null when it is.
        public string ResumeMismatch => resumeRefused ?? SaveResume.Mismatch;
        // 19 Nov (design: an old save must be refused with a clear message, never a silent new game): set when Continue could not
        // load the save, said by the menu once the new game stands (HollowtideUI says ResumeMismatch), then cleared on the next start.
        string resumeRefused;
        // Cancel or Escape on the panel: the replay stops, the menu stays, the save is kept as it was (never written, never dropped).
        public void CancelLoad() => SaveResume.Cancel();
        // True when the last Continue ended by CancelLoad (its done is then called with the menu still up).
        public bool LoadCancelled => SaveResume.Cancelled || continueRefusedNow;
        bool continueRefusedNow;

        // 19 Nov (design and ui's IUiGame.SaveCannotLoad): null when the saved game loads in this build, else one plain line for the
        // start menu, which greys Continue and offers New game. Probed once per save on a thread (about a second), null until known.
        public string SaveCannotLoad
        {
            get
            {
                var save = Saved;
                if (save == null) return null;
                if (!ReferenceEquals(probedSave, save))
                {
                    probedSave = save; probeAnswer = null; probeDone = false;
                    var content = MenuContent;
                    // 19 Nov (the 12:04 freeze: the probe built a whole second sim beside a shader compile): one answer per save and content,
                    // kept; a new probe on its own thread at the lowest priority, so it can never take the frame's time.
                    string key = ProbeKey(save, content);
                    if (probeCache.TryGetValue(key, out var known)) { probeAnswer = known; probeDone = true; }
                    else if (Application.platform == RuntimePlatform.WebGLPlayer)
                    {
                        // 21 Nov (web deploy): the web build has no threads (Thread.Start throws there); the probe runs here, once per save.
                        var why = SaveResume.ProbeWhyNot(save, content);
                        probeCache[key] = why; probeAnswer = why; probeDone = true;
                    }
                    else
                    {
                        var th = new System.Threading.Thread(() =>
                        {
                            var why = SaveResume.ProbeWhyNot(save, content);
                            lock (probeCache) probeCache[key] = why;
                            if (ReferenceEquals(probedSave, save)) { probeAnswer = why; probeDone = true; }
                        }) { IsBackground = true, Priority = System.Threading.ThreadPriority.Lowest, Name = "Hollowtide save probe" };
                        th.Start();
                    }
                }
                if (!probeDone || probeAnswer == null) return null;
                return $"Saved game{(save.Night > 0 ? ", night " + save.Night : "")}: {probeAnswer}, cannot be continued in this one";
            }
        }
        SaveSlot.Found probedSave; volatile string probeAnswer; volatile bool probeDone;
        static readonly Dictionary<string, string> probeCache = new Dictionary<string, string>();
        // A save and the content it is probed against, as one key: the save's text, its saved state's size and the content files' texts.
        static string ProbeKey(SaveSlot.Found save, IReadOnlyDictionary<string, string> content)
        {
            unchecked
            {
                int c = 17;
                foreach (var kv in content) c = c * 31 + (kv.Key.GetHashCode() ^ (kv.Value?.Length ?? 0) ^ (kv.Value?.GetHashCode() ?? 0));
                return $"{save.MapName}|{save.Text?.Length}|{save.Text?.GetHashCode()}|{content.Count}|{c}";
            }
        }
        // The content read once each time the menu comes up (it was read twice per Back to menu: 40 files from his folder each time).
        IReadOnlyDictionary<string, string> menuContent;
        IReadOnlyDictionary<string, string> MenuContent => menuContent ??= ContentSource.SaveContent();   // FTT-355: the save's own numbers
        Action continueDone;

        // Continue: the save replays off the main thread (SaveResume) while the menu shows LoadProgress; done comes
        // once the resumed run is up. A save that cannot be resumed is dropped and a new game on mountain hold starts.
        public void ContinueSave(Action done)
        {
            if (Saved == null || SaveResume.Busy || continueDone != null) { done?.Invoke(); return; }
            resumeRefused = null;
            continueDone = done ?? (() => { });
            ContentSource.ForContinue();   // FTT-355: the game goes on with the numbers it was saved with
            SaveResume.Begin(Saved, MenuContent, Application.platform == RuntimePlatform.WebGLPlayer);
        }

        void PollContinue()
        {
            if (continueDone == null) return;
            SaveResume.Slice();
            if (SaveResume.Busy) return;
            var done = continueDone;
            continueDone = null;
            if (SaveResume.Cancelled) { done(); return; }   // stopped by the player: done with LoadCancelled true, the menu stays, the save kept
            if (!SaveResume.Ready)
            {
                // 19 Nov (design: nothing is deleted by trying): the save is kept and the menu stays, saying why; the old slot is only
                // replaced when he starts and saves a new game.
                Debug.Log($"save: kept, it did not resume here: {SaveResume.Error ?? "no reason given"}");
                resumeRefused = $"Your saved game (night {Saved?.Night}) was made by an older version of the game and cannot be continued in this one. Start a new game.";
                continueRefusedNow = true;
                done();
                continueRefusedNow = false;
                return;
            }
            TutorialRun = false; TestMapRun = false;
            SaveSlot.Held = false;
            SaveSlot.ResumedOther = Saved.Other != null;
            runner.MapName = Saved.MapName;
            runner.MaxRing = Saved.Ring;
            if (Catalog != null) Catalog.maxRing = Saved.Ring;
            // 19 Nov (Yassine: "have a loading screen when resuming, until it catches up to the right state"): ui's loading screen
            // covers the game, held still and silent, from here until the world has drawn the restored state for a few frames
            // (every building, belt item, wall and enemy placed); then the game runs, the sound comes back and the screen fades.
            Loading(true, -1f);
            Restart(() => { MenuUp = false; runner.SetSpeed(0); resumeReveal = done; resumeFramesAt = WorldFrames; resumeAsked = UnityEngine.Time.realtimeSinceStartup; });
        }

        // Frames the world has drawn since the game started (WorldGame counts them after its last draw step).
        public static int WorldFrames;
        // True while the resume's loading screen covers the game (checks read it: no world frame shows before the state is caught up).
        public static bool ResumeCovered { get; private set; }
        public static int ResumeFramesHidden { get; private set; }
        Action resumeReveal; int resumeFramesAt; float resumeAsked, volumeBefore = 1f;
        const int ResumeFramesToSettle = 4;

        void Loading(bool on, float progress)
        {
            var hud = UnityEngine.Object.FindFirstObjectByType<HollowtideUI>();
            if (on)
            {
                if (!ResumeCovered) { volumeBefore = AudioListener.volume; AudioListener.volume = 0f; ResumeFramesHidden = 0; }
                ResumeCovered = true;
                hud?.SendMessage("ShowLoading", progress, SendMessageOptions.DontRequireReceiver);
            }
            else
            {
                ResumeCovered = false;
                AudioListener.volume = TestRun.Muted ? 0f : volumeBefore;   // a muted test run stays silent whatever came before
                hud?.SendMessage("HideLoading", SendMessageOptions.DontRequireReceiver);
            }
        }

        // Each frame while a resume is being revealed: wait for the restored run's snapshot to be drawn a few frames, then let it go.
        void PollReveal()
        {
            if (resumeReveal == null) return;
            if (ResumeCovered) ResumeFramesHidden = WorldFrames - resumeFramesAt;
            Loading(true, -1f);
            bool drawn = runner.Cur != null && WorldFrames - resumeFramesAt >= ResumeFramesToSettle;
            if (!drawn && UnityEngine.Time.realtimeSinceStartup - resumeAsked < 20f) return;   // never stuck behind the screen
            var done = resumeReveal; resumeReveal = null;
            Debug.Log($"save: resumed and drawn {WorldFrames - resumeFramesAt} frames under the loading screen in {UnityEngine.Time.realtimeSinceStartup - resumeAsked:F1} s, revealed");
            runner.SetSpeed(1);
            Loading(false, 0f);
            done();
        }

        // ---------- The replay viewer (13 Nov, Yassine through design; ui's contract a27218b) ----------
        // A bot game from replays/<id>/ played with no player input on the normal world view, at 1 to 10 times, paused, jumped
        // forward and back (the nearest keyframe loaded, then run forward), to a mark or a night. Exact: the same sim and options
        // as the batchmode run that made it (BotRecord). His own saved game is never read or written while one plays.
        static readonly int[] ReplaySpeeds = { 1, 2, 3, 5, 10 };
        string replayDir, replayWeb; ReplayStore.Meta replayMeta; List<int> replayKeys; List<ReplayStore.Mark> replayMarks;
        bool replayOn, replaySeeking, replayPlaying; int replaySpeed = 1;
        readonly UiReplay replayView = new UiReplay();
        readonly object killsLock = new object();
        readonly Dictionary<string, int> killsNow = new Dictionary<string, int>();
        // The world's camera (WorldGame sets these): whether it follows the hero, and turning that on or off.
        public static Func<bool> CameraFollows; public static Action<bool> SetCameraFollow;

        public List<UiReplayEntry> Replays
        {
            get
            {
                var list = new List<UiReplayEntry>();
                foreach (var (_, m) in ReplayStore.All())
                {
                    string why = ReplayStore.NotPlayable(m);
                    list.Add(new UiReplayEntry { id = m.id, personality = m.personality, map = System.IO.Path.GetFileName(m.map), reached = m.reached, why = m.why, playable = why == null, notPlayable = why });
                }
                // The tournament's records (13 Nov, event sourced): played from their commands, only on a build that computes as .NET.
                // On the web (24 Nov) the records come first: they are what he plays there.
                int recAt = UnityEngine.Application.platform == UnityEngine.RuntimePlatform.WebGLPlayer ? 0 : list.Count;
                foreach (var r in ReplayStore.Records())
                {
                    string why = ReplayStore.RecordNotPlayable(r);
                    list.Insert(recAt++, new UiReplayEntry { id = "rec:" + r.id, personality = r.personality, map = r.map, reached = $"{r.personality}, {r.map}, {r.result} night {r.lastNight}", why = r.why, playable = why == null, notPlayable = why });
                }
                // The tournament's films (13 Nov): its best and worst games per bot, played like a video.
                foreach (var f in ReplayStore.Films())
                {
                    string why = ReplayStore.FilmNotPlayable(f);
                    list.Add(new UiReplayEntry { id = "film:" + f.id, personality = f.personality, map = f.map, reached = $"{f.personality}, {f.map}, {f.result} night {f.lastNight}", why = f.why, playable = why == null, notPlayable = why });
                }
                return list;
            }
        }

        public bool ReplayOn => replayOn;

        public void StartReplay(string id, Action done)
        {
            ContentSource.ForReplay();   // FTT-355: a replay always runs on the built-in numbers
            if (id != null && id.StartsWith("film:")) { StartFilm(id.Substring(5), done); return; }
            filmOn = false;
            if (id != null && id.StartsWith("rec:"))
            {
                // A tournament record (event sourced, 13 Nov): its commands simulated from the nearest checkpoint, as the app's own recordings.
                var r = ReplayStore.Records().Find(x => x.id == id.Substring(4));
                if (r == null || ReplayStore.RecordNotPlayable(r) != null) { Debug.LogWarning("record: cannot play " + id + ": " + (r == null ? "not found" : ReplayStore.RecordNotPlayable(r))); done?.Invoke(); return; }
                var meta = new ReplayStore.Meta { id = id, personality = r.personality, map = "maps/" + r.map, seed = r.seed, ring = 3, ticks = r.endTick > 0 ? r.endTick : r.ticks, tournamentNights = true, hash = r.hash };
                // On the web its commands come down first (ReplayStore.RecordReady); on the Mac they are here and this goes on at once.
                ReplayStore.RecordReady(r, here =>
                {
                    if (!here) { Debug.LogWarning("record: cannot play " + id + ": its commands did not download"); done?.Invoke(); return; }
                    StartFromLog(r.dir, meta, r.marks.Count > 0 ? r.marks : ReplayStore.ReadMarks(r.dir), done, r.keys, "records/" + r.file);
                });
                return;
            }
            var found = ReplayStore.All().Find(e => e.meta.id == id);
            if (found.meta == null || ReplayStore.NotPlayable(found.meta) != null) { Debug.LogWarning("replay: cannot play " + id); done?.Invoke(); return; }
            StartFromLog(found.dir, found.meta, ReplayStore.ReadMarks(found.dir), done);
        }

        // A game played from its command log: the sim made as the log says, the commands applied at their ticks, the checkpoints for jumps.
        // keys: the key state ticks when known without the folder (a record on the web); webFolder: where a missing key state is
        // downloaded from beside the page (null: everything is on disk).
        void StartFromLog(string dir, ReplayStore.Meta meta, List<ReplayStore.Mark> marks, Action done, List<int> keys = null, string webFolder = null)
        {
            ReplayFile file;
            try { file = ReplayFile.Load(System.IO.Path.Combine(dir, "log.txt")); }
            catch (Exception e) { Debug.LogError("replay: log could not load: " + e.Message); done?.Invoke(); return; }
            if (file.EndTick <= 0) file.EndTick = meta.ticks;   // a record's log may end on its last command, with no end line
            replayDir = dir; replayMeta = meta;
            replayKeys = keys ?? ReplayStore.Keyframes(dir); replayMarks = marks; replayWeb = webFolder;
            if (file.Tutorial) { meta.ring = file.Ring; meta.tournamentNights = false; } RealSim.NextReplay = file; RealSim.NextTournamentNights = meta.tournamentNights;   // FTT-521: a tutorial game replays on its own ring and calendar (the bots' records keep 3 and the tournament's nights)
            RunLog.Enabled = false;
            TutorialRun = file.Tutorial; TestMapRun = false; GuidedRunId = file.Tutorial ? file.GuidedId : null;   // FTT-521: its header says whether it played a tutorial, and which guided game
            SaveSlot.Held = true;   // the save is off for a replay run anyway (RealSim: Replay set); held too, belt and braces
            runner.MapName = meta.map; runner.MaxRing = meta.ring;
            if (Catalog != null) Catalog.maxRing = meta.ring;
            runner.MaxSpeed = 10;
            runner.Restart(meta.seed, () =>
            {
                WatchKills(new Dictionary<string, int>());
                runner.SetSpeed(0); replayPlaying = false; replaySpeed = 1;
                replayOn = true; replaySeeking = false; MenuUp = false; runner.UncappedPace = true;
                SetCameraFollow?.Invoke(true);
                Debug.Log($"replay: {meta.id} on {meta.map}, seed {meta.seed}, {file.CommandCount} commands, {replayKeys.Count} keyframes");
                done?.Invoke();
            });
        }

        // A tournament film: FilmSource in place of the sim, the same transport (play, speeds, jumps, marks), no kill counts.
        bool filmOn;
        void StartFilm(string id, Action done)
        {
            var f = ReplayStore.Films().Find(x => x.id == id);
            if (f == null) { Debug.LogWarning("film: cannot play " + id); done?.Invoke(); return; }
            // On the web the film comes down first (ReplayStore.Ready); on the Mac it is already here and this goes on at once.
            ReplayStore.Ready(f, here =>
            {
                if (!here || ReplayStore.FilmNotPlayable(f) != null) { Debug.LogWarning("film: cannot play " + id + (here ? ": " + ReplayStore.FilmNotPlayable(f) : ": not downloaded")); done?.Invoke(); return; }
                PlayFilm(f, done);
            });
        }

        void PlayFilm(ReplayStore.Film f, Action done)
        {
            replayDir = null; replayKeys = new List<int>(); replayMarks = f.marks;
            replayMeta = new ReplayStore.Meta { id = "film:" + f.id, personality = f.personality, map = "maps/" + f.map, seed = f.seed, ring = 3, ticks = f.ticks };
            FilmSource.NextFilm = f.path;
            RunLog.Enabled = false;
            TutorialRun = false; TestMapRun = false; GuidedRunId = null;
            SaveSlot.Held = true;
            runner.MapName = "maps/" + f.map; runner.MaxRing = 3;
            if (Catalog != null) Catalog.maxRing = 3;
            runner.MaxSpeed = 10;
            runner.Restart(f.seed, () =>
            {
                if (runner.Sim is FilmSource film) replayMeta.ticks = film.LastTick;
                lock (killsLock) killsNow.Clear();
                runner.SetSpeed(0); replayPlaying = false; replaySpeed = 1;
                replayOn = true; filmOn = true; replaySeeking = false; MenuUp = false; runner.UncappedPace = true;
                SetCameraFollow?.Invoke(true);
                Debug.Log($"film: {f.id} on {f.map}, ticks {replayMeta.ticks}");
                done?.Invoke();
            });
        }

        // A film's jump: straight to the tick, then one step so the picture shows it (nothing is simulated).
        void SeekFilm(int target)
        {
            replaySeeking = true;
            runner.SetSpeed(0);
            runner.Ask(() => { if (runner.Sim is FilmSource film) film.SeekTo(target - 1); return null; }, _ =>
                runner.Advance(1, () => { replaySeeking = false; runner.SetSpeed(replayPlaying ? replaySpeed : 0); }));
        }

        // Kills by source from the replayed sim's own events (sim c317db1, SourceCounter), started from a keyframe's counts.
        void WatchKills(Dictionary<string, int> from)
        {
            lock (killsLock) { killsNow.Clear(); foreach (var kv in from) killsNow[kv.Key] = kv.Value; }
            runner.Ask(() =>
            {
                if (!(runner.Sim is RealSim real)) return null;
                var counter = new Hollowtide.Game.SourceCounter(real.Sim);
                foreach (var kv in from) counter.KillsBy[kv.Key] = kv.Value;
                real.Watch = events =>
                {
                    counter.Observe(events);
                    lock (killsLock) { foreach (var kv in counter.KillsBy) killsNow[kv.Key] = kv.Value; }
                };
                return null;
            }, _ => { });
        }

        public UiReplay Replay
        {
            get
            {
                if (!replayOn) return null;
                var s = runner.Cur; var v = replayView;
                v.tick = s != null ? s.Tick : 0; v.ticks = replayMeta.ticks; v.tps = Hollowtide.Core.SimTime.TicksPerSecond;
                v.playing = replayPlaying && runner.Speed > 0; v.speed = replaySpeed; v.seeking = replaySeeking;
                v.followHero = CameraFollows != null && CameraFollows();
                v.night = s != null ? s.Day : 0; v.hearthHp = s != null ? s.HearthHp : 0f; v.hearthMax = s != null ? s.HearthMaxHp : 1f;
                v.marks.Clear();
                foreach (var m in replayMarks) v.marks.Add(new UiReplayMark { tick = m.tick, kind = m.kind, label = m.label });
                lock (killsLock) { v.killsBy.Clear(); foreach (var kv in killsNow) v.killsBy[kv.Key] = kv.Value; }
                return v;
            }
        }

        public void ReplayControl(UiReplayCommand c)
        {
            if (!replayOn || c == null) return;
            if (c.speed.HasValue) replaySpeed = Array.IndexOf(ReplaySpeeds, c.speed.Value) >= 0 ? c.speed.Value : replaySpeed;
            if (c.play.HasValue) replayPlaying = c.play.Value;
            if (c.followHero.HasValue) SetCameraFollow?.Invoke(c.followHero.Value);
            if (!replaySeeking) runner.SetSpeed(replayPlaying ? replaySpeed : 0);
            int now = runner.Cur != null ? runner.Cur.Tick : 0;
            if (c.seekTick.HasValue) SeekReplay(c.seekTick.Value);
            else if (c.jumpSeconds.HasValue) SeekReplay(now + Mathf.RoundToInt(c.jumpSeconds.Value * Hollowtide.Core.SimTime.TicksPerSecond));
        }

        // To a tick: forward from here when that is shorter than from a keyframe, else the nearest keyframe at or before it,
        // loaded, then run forward. The clock holds still while it seeks; the picture shows the result.
        void SeekReplay(int target)
        {
            if (replaySeeking) return;
            target = Mathf.Clamp(target, 0, replayMeta.ticks);
            if (filmOn) { SeekFilm(target); return; }
            int now = runner.Cur != null ? runner.Cur.Tick : 0;
            int key = -1;
            // A checkpoint before the target, never on it: the picture is only filled by a tick, so a jump always runs at least one
            // (a record's last checkpoint sits on its last tick; a jump to the end loaded it, ran none and showed the old picture).
            foreach (int k in replayKeys) if (k < target || (target == 0 && k == 0)) key = k;
            bool load = target < now || (key >= 0 && target - key < target - now);
            replaySeeking = true;
            runner.SetSpeed(0);
            void Done() { replaySeeking = false; runner.SetSpeed(replayPlaying ? replaySpeed : 0); }
            if (!load) { runner.Advance(target - now, Done); return; }
            // On the web the key state comes down first, only the one this jump needs.
            ReplayStore.KeyReady(replayDir, replayWeb, key, here =>
            {
                byte[] state;
                try { state = System.IO.File.ReadAllBytes(System.IO.Path.Combine(replayDir, "keys", key + ".state")); }
                catch (Exception e) { Debug.LogError("replay: keyframe " + key + " could not load: " + e.Message); replaySeeking = false; return; }
                var kills = ReplayStore.KillsAt(replayDir, key);
                runner.Ask(() => runner.Sim is RealSim real ? real.LoadKeyframe(state) : "no sim", r =>
                {
                    if (!"ok".Equals(r)) { Debug.LogError("replay: keyframe load: " + r); replaySeeking = false; return; }
                    WatchKills(kills);
                    runner.Advance(target - key, Done);
                });
            });
        }

        // Back to the start menu's replay list: the replay run stays paused behind the menu as its stand-in, never saved.
        public void LeaveReplay(Action done)
        {
            replayOn = false; replaySeeking = false; replayPlaying = false; filmOn = false; runner.UncappedPace = false;
            runner.SetSpeed(0);
            runner.MaxSpeed = 3;
            RunLog.Enabled = true;
            SaveSlot.Held = true;
            MenuUp = true;
            menuContent = null;
            Saved = SaveSlot.Load(MenuContent);
            done?.Invoke();
        }

        // The pause menu's "Back to menu": the run is written now, then held paused behind the menu.
        // 17 Nov (Exit did nothing in his frozen game; Yassine: Exit must never depend on the sim): the save is asked of the sim, but
        // the leaving never waits on it. A stopped game leaves at once, and an answer not back in 2 s leaves without it. Leave runs once
        // and always calls done, whatever throws on the way.
        Action leaveDue; float leaveBy;
        public static int LeftWithoutSave { get; private set; }
        public void SaveAndLeave(Action done)
        {
            bool left = false;
            void Leave()
            {
                if (left) return;
                left = true; leaveDue = null;
                try { runner.SetSpeed(0); SaveSlot.Held = true; MenuUp = true; menuContent = null; Saved = SaveSlot.Load(MenuContent); }
                catch (Exception e) { Debug.LogWarning("exit: leaving anyway: " + e.Message); }
                done?.Invoke();
            }
            bool faulted = runner.Stopped || (SimRunner.Last != null && !SimRunner.Last.GoesOn);
            if (!(runner.Sim is RealSim) || faulted) { if (faulted) { LeftWithoutSave++; Debug.Log("exit: the game had stopped on a fault; leaving without a save"); } Leave(); return; }
            leaveDue = () => { LeftWithoutSave++; Debug.Log("exit: the save did not come back in 2 s; leaving without it"); Leave(); };
            leaveBy = Time.realtimeSinceStartup + 2f;
            runner.Ask(() => runner.Sim is RealSim real ? real.SaveNow() : "no sim", _ => Leave());
        }

        // 18 Nov (ui 75ae674b): the advice line. content/advice.json's rows by id (the sim's trigger); ShowAdvice puts the one the sim
        // fired last into UiState.advice, its line and icon from the row, {side} left for the UI to fill.
        Dictionary<string, (string line, string icon, bool warning)> adviceRows;
        public void ShowAdvice(string id, string side, int tick, Vector2? at)
        {
            if (adviceRows == null)
            {
                adviceRows = new Dictionary<string, (string, string, bool)>();
                try
                {
                    foreach (var r in ContentSource.Catalog.Advice.Values) adviceRows[r.Id] = (r.Line, r.Icon, r.Warning);
                }
                catch (Exception e) { Debug.LogWarning("advice: content/advice.json not read: " + e.Message); }
            }
            if (string.IsNullOrEmpty(id)) return;
            adviceRows.TryGetValue(id, out var row);
            State.advice = new UiAdvice { id = id, line = row.line ?? id, icon = row.icon, side = side, tick = tick, hasAt = at.HasValue, at = at ?? default, warning = row.warning };   // ui 3c899471: a red plate when content marks it
        }

        // 18 Nov (ui baca5d3e): play time, real seconds while the game runs (not paused, not in a menu, not the held stand-in), kept
        // in play-time.txt beside the save as "<run log name> <seconds>", so a loaded game carries on and a new game starts at 0.
        float playSeconds = -1f, playSavedAt; string playRun;
        void CountPlay()
        {
            string run = ErrorInbox.RunName;
            if (string.IsNullOrEmpty(run) || SaveSlot.Held) { State.playSeconds = playSeconds; return; }
            string file = System.IO.Path.Combine(DataDir.Data, "play-time.txt");
            if (run != playRun)
            {
                playRun = run; playSeconds = 0f;
                try { if (System.IO.File.Exists(file)) { var parts = System.IO.File.ReadAllText(file).Trim().Split(' '); if (parts.Length == 2 && parts[0] == run) float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out playSeconds); } }
                catch (Exception e) { Debug.LogWarning("play time: not read: " + e.Message); }
            }
            bool running = runner.Speed > 0 && runner.Cur != null && runner.Cur.Speed > 0 && !MenuUp;
            if (running) playSeconds += Time.unscaledDeltaTime;
            if (Time.unscaledTime - playSavedAt > 5f && !TestRun.Muted)
            {
                playSavedAt = Time.unscaledTime;
                try { System.IO.File.WriteAllText(file, run + " " + playSeconds.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)); }
                catch (Exception e) { Debug.LogWarning("play time: not written: " + e.Message); }
            }
            State.playSeconds = playSeconds;
        }

        static List<string> ReqList(string[] ids) { var l = new List<string>(); if (ids != null) foreach (var id in ids) if (!string.IsNullOrEmpty(id)) l.Add(id); return l; }

        // The menu's Tests row (26 Nov, FTT-266): every map file the rules accept, from the map's own words: its name, its one line
        // ("menuLine"), whether it shows ("menu": false hides it) and where ("menuOrder"). A new file in content/maps needs no code.
        List<UiMenuMap> testMaps;
        public List<UiMenuMap> TestMaps
        {
            get
            {
                if (testMaps != null) return testMaps;
                var rows = new List<Hollowtide.Game.MapRow>();
                foreach (var id in ContentSource.Catalog.MapIds)
                {
                    var row = ContentSource.Map(Hollowtide.Game.Catalog.MapPrefix + id);
                    if (Hollowtide.Game.Catalog.Offered(row)) { row.Id ??= id; rows.Add(row); }   // a file the rules refuse (the waves design) has no data and does not show
                }
                rows.Sort((x, y) => { int o = x.MenuOrder.CompareTo(y.MenuOrder); return o != 0 ? o : string.CompareOrdinal(x.Id, y.Id); });
                testMaps = new List<UiMenuMap>();
                foreach (var row in rows) testMaps.Add(new UiMenuMap { id = row.Id, name = row.Name ?? row.Id, line = row.MenuLine ?? "" });
                return testMaps;
            }
        }

        // A map's own "name" ("Mountain hold"), else its file name; null when the content has no such map. Read once.
        static readonly Dictionary<string, string> mapTitles = new Dictionary<string, string>();
        static string MapTitle(string map)
        {
            if (mapTitles.TryGetValue(map, out var known)) return known;
            var row = ContentSource.Map(map);
            string title = row == null ? null : row.Name ?? GameMaps.Id(map);
            mapTitles[map] = title;
            return title;
        }

        // The top strip's two toggles, kept across launches. The world's sound player reads them.
        public static bool MusicOn => PlayerPrefs.GetInt("musicOn", 1) == 1;
        public static bool SoundsOn => PlayerPrefs.GetInt("soundsOn", 1) == 1;
        public bool IsMusicOn => MusicOn;
        public bool IsSoundsOn => SoundsOn;
        public void SetMusicOn(bool on) { PlayerPrefs.SetInt("musicOn", on ? 1 : 0); PlayerPrefs.Save(); }
        public void SetSoundsOn(bool on) { PlayerPrefs.SetInt("soundsOn", on ? 1 : 0); PlayerPrefs.Save(); }
        // The pause menu's sliders, 0 to 1, on top of the switches: music for the music loops, effects for every
        // other sound. Kept in memory once read, since the sound player asks every frame.
        static float musicLevel = -1f, effectsLevel = -1f;
        public static float MusicLevel => musicLevel >= 0f ? musicLevel : musicLevel = PlayerPrefs.GetFloat("musicVolume", 1f);
        public static float EffectsLevel => effectsLevel >= 0f ? effectsLevel : effectsLevel = PlayerPrefs.GetFloat("effectsVolume", 1f);
        public float MusicVolume => MusicLevel;
        public float EffectsVolume => EffectsLevel;
        public void SetMusicVolume(float v) { musicLevel = Mathf.Clamp01(v); PlayerPrefs.SetFloat("musicVolume", musicLevel); PlayerPrefs.Save(); }
        public void SetEffectsVolume(float v) { effectsLevel = Mathf.Clamp01(v); PlayerPrefs.SetFloat("effectsVolume", effectsLevel); PlayerPrefs.Save(); }

        // Set when a map failed to load and the first map was started instead: one line for the UI.
        public static string LastMapError;
        // The menu's plain line when the map asked for could not be loaded (null when it loaded); ui shows it on the menu.
        public static string MapCannotLoad;
        public string MapLoadProblem => MapCannotLoad;
        bool mapFailedNow;
        // The test menu's "Test: his builds" (14 Nov): the world's watchbuilds scene, his examples built one by one with captions, in this
        // window, the app kept open at the end. Set by MainBoot; null when the world is not up.
        public static Action StartWatch;

        // A building kind's ammo line, by its role (AmmoRule): the snapshot's flag is true for every building. Kept per kind;
        // a stand-in sim with no tables keeps the snapshot's flag.
        readonly Dictionary<string, bool> ammoByKind = new Dictionary<string, bool>();
        bool ShowsAmmo(string kind, bool snapshotSays)
        {
            if (kind == null || !(runner.Sim is RealSim real)) return snapshotSays;
            if (!ammoByKind.TryGetValue(kind, out bool shows))
            {
                var tables = real.Sim.Content.Tables;
                int k = tables.FindBuilding(kind);
                ammoByKind[kind] = shows = k >= 0 && AmmoRule.ShowsAmmo(tables.Buildings[k]);
            }
            return shows;
        }

        // The catalog the UI was bound with; a map change sets its maxRing to the new map's own ring.
        public UiCatalog Catalog { get => catalog; set { catalog = value; if (value != null) RefusedLog.Words = value.Words.Refused; FillLoaded(); } }   // the refused side file holds the screen's own words

        // The admin panel's "Frame cap: 30 / 60" row (docs/PERFORMANCE.md): the frames a second while
        // playing. The world's FrameCap reads it.
        public void SetFrameCap(int fps) => SimRunner.FrameCapFps = fps <= 30 ? 30 : 60;
        public int FrameCap => SimRunner.FrameCapFps;
        UiCatalog catalog;

        // A map's own ring (its "maxRing"), or the fallback when the map does not set one.
        public static int MapRing(string mapName, int fallback)
        {
            var row = ContentSource.Map(mapName);
            return row != null && row.MaxRing >= 0 ? row.MaxRing : fallback;
        }

        public void Restart(Action done)
        {
            mapLabel = null;
            checks.Reset(); routes.Reset(); pointRoutes.Reset(); sideRoutes.Reset(); portRoutes.Reset(); ports.Reset(); sockets.Reset();
            Asked.Clear();
            try { runner.Restart(runner.Seed + 1, () => { FillStatic(); done?.Invoke(); }); }
            catch (Exception e)
            {
                // A map that fails to load must never stall the game, and never quietly become another map (19 Nov, design): back to the
                // menu over the empty stand-in, paused, never saved, with the reason for ui's menu (MapCannotLoad).
                string failed = runner.MapName;
                LastMapError = $"{failed.Replace("maps/", "")} could not load: {e.Message.Split('\n')[0]}";
                MapCannotLoad = "This map cannot be loaded: " + LastMapError;
                Debug.LogError("map load failed, back to the menu: " + LastMapError + "\n" + e);   // the whole exception with its stack (14 Nov: his valley resume said only "Object reference not set")
                mapFailedNow = true;
                runner.MapName = GameMaps.MenuStandIn;
                if (Catalog != null) Catalog.maxRing = MapRing(runner.MapName, 0);
                runner.MaxRing = MapRing(runner.MapName, 0);
                runner.Restart(runner.Seed + 1, () => { FillStatic(); done?.Invoke(); });
            }
        }
    }
}
