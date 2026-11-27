using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Hollowtide.Bridge
{
    // The replay viewer's games (13 Nov, Yassine through design: about 20 bot games worth watching). Each is a folder under the
    // app's data folder, replays/<id>/:
    // - log.txt: the run's command log (the save's own text, Sim.SaveText);
    // - meta.json: who played it (the bot's personality and seed), the map, its ring, the sim and content commits it was made
    //   on, how far it got, why it is worth watching, how long it is;
    // - marks.json: the moments to jump to (each night and dusk, the lowest Hearthfire, the first building lost, the end);
    // - keys/<tick>.state and keys/<tick>.json: the whole game state at each dawn and dusk (Sim.SaveState), and the kill
    //   counts by source at that tick, so a jump loads the nearest one and runs forward.
    // replays/index.json lists them all. A game is made by the Mac app itself in batchmode (BotRecord), on the same sim and the
    // same options as the viewer, so it replays exactly. His own saved game is never read or written here.
    public static class ReplayStore
    {
        public static string Root => Path.Combine(DataDir.Data, "replays");
        // The tournament's films (sim/View/Film.cs, shift-sim's round runs): films/<id>.film plus sim's films/index.json,
        // copied in by unity/tools/install_films.sh. Played by FilmSource, no simulation.
        // The tournament's event-sourced records (13 Nov, Yassine's direction): records/<id>/ with log.txt (the commands), keys/<tick>.state
        // (portable checkpoints, save format 4: start, each dusk and dawn), marks.json, nights.jsonl, and sim's records/index.json; copied in
        // by unity/tools/install_records.sh. Played by simulating the commands from the nearest checkpoint, so only on a build that
        // computes exactly as headless .NET (IL2CPP); Mono rounds floats differently and would drift.
        // On the web (24 Nov, his order: a record played from its commands on his phone's browser, the camera free) the records are
        // files beside the page like the films: records/index.json at launch, a record's log.txt when it is played, a key state
        // (keys/<tick>.state) only when a jump needs it. Held in the page's memory folder; the record played before is dropped.
        public static string RecordsRoot => Path.Combine(Web ? Application.temporaryCachePath : DataDir.Data, "records");
        // file: the record's folder name; keys: its key state ticks (from the index row on the web, from keys/ on the Mac).
        public sealed class Record { public string id, file, dir, personality, map, result, why, sim, content, hash, rulesTree, contentTree; public int lastNight, ticks, endTick; public ulong seed; public List<Mark> marks = new List<Mark>(); public List<int> keys = new List<int>(); }

        public static bool ExactBuild =>
#if ENABLE_IL2CPP
            true;
#else
            false;
#endif

        public static List<Record> Records()
        {
            var list = new List<Record>();
            string index = Path.Combine(RecordsRoot, "index.json");
            if (!File.Exists(index)) return list;
            try
            {
                foreach (var f in JArray.Parse(File.ReadAllText(index)))
                {
                    string file = (string)f["file"] ?? (string)f["id"];
                    var r = new Record
                    {
                        id = (string)f["id"], file = file, dir = Path.Combine(RecordsRoot, file), personality = (string)f["personality"], map = (string)f["map"],
                        result = (string)f["result"], why = (string)f["why"], lastNight = (int?)f["last_night"] ?? 0, ticks = (int?)f["ticks"] ?? 0, seed = (ulong?)f["seed"] ?? 0,
                        hash = (string)f["hash"], endTick = (int?)f["end_tick"] ?? 0, sim = (string)f["sim"], content = (string)f["content"],
                        rulesTree = (string)f["rules_tree"], contentTree = (string)f["content_tree"],
                    };
                    if (f["marks"] is JArray marks) r.marks = ParseMarks(marks);
                    if (f["keys"] is JArray keys) foreach (var k in keys) r.keys.Add((int)k);
                    else r.keys = Keyframes(r.dir);
                    r.keys.Sort();
                    string log = Path.Combine(r.dir, "log.txt");
                    if (!File.Exists(log)) { if (Web) list.Add(r); continue; }   // the web downloads the log when it is played
                    // The header names the sim and content it was made on ("dev" when the tournament did not stamp them).
                    try { var head = JObject.Parse(File.ReadLines(log).First()); r.sim = (string)head["sim"] ?? r.sim; r.content = (string)head["content"] ?? r.content; } catch { }
                    list.Add(r);
                }
            }
            catch (Exception e) { Debug.LogWarning("records: index could not be read: " + e.Message); }
            return list;
        }

        // Marks as sim writes them in its indexes: "tick:kind:label".
        public static List<Mark> ParseMarks(JArray marks)
        {
            var list = new List<Mark>();
            foreach (var m in marks)
            {
                if (m.Type == JTokenType.Object) { list.Add(new Mark { tick = (int)m["tick"], kind = (string)m["kind"], label = (string)m["label"] }); continue; }
                var parts = ((string)m).Split(new[] { ':' }, 3);
                if (parts.Length == 3 && int.TryParse(parts[0], out int t)) list.Add(new Mark { tick = t, kind = parts[1], label = parts[2] });
            }
            return list;
        }

        // Null when this build plays the record exactly, else why not. 24 Nov (design): a row with the rules' fingerprint (rules_tree,
        // content_tree: the exact bytes of the rules and the content) is matched on those, so a commit that changed nothing in the rules
        // does not refuse it; an older row without them keeps the commit names.
        public static string RecordNotPlayable(Record r) =>
            !ExactBuild ? QuickBuildWhy
            : r.rulesTree != null ? (r.rulesTree == SimBuild.RulesTree && r.contentTree == SimBuild.ContentTree ? null
                : $"Made on other rules than this version (record {r.rulesTree}/{r.contentTree ?? "?"}, this game {SimBuild.RulesTree}/{SimBuild.ContentTree})")
            : r.sim != null && r.sim != "dev" && r.sim != SimBuild.Commit ? $"Recorded with other game rules than this version (record {r.sim}, this game {SimBuild.Commit})"
            : r.content != null && r.content != "dev" && r.content != SimBuild.ContentCommit ? $"Recorded with other buildings and monsters than this version (record {r.content}, this game {SimBuild.ContentCommit})"
            : null;

        // The record's commands on disk: downloaded first on the web (only log.txt; its marks and keys come from the index row),
        // the record played before dropped. done(true) once log.txt is here.
        public static void RecordReady(Record r, Action<bool> done)
        {
            string log = Path.Combine(r.dir, "log.txt");
            if (!Web || File.Exists(log)) { done(File.Exists(log)); return; }
            if (Directory.Exists(RecordsRoot)) foreach (var old in Directory.GetDirectories(RecordsRoot)) Directory.Delete(old, true);
            Debug.Log($"record: downloading {r.file}/log.txt");
            Fetch(new[] { "records/" + r.file + "/log.txt" }, log, done);
        }

        // A key state for a jump, downloaded first on the web when it is not here yet. webFolder: the record's folder beside the page
        // ("records/<file>"), null for a game that only lives on disk.
        public static void KeyReady(string dir, string webFolder, int tick, Action<bool> done)
        {
            string state = Path.Combine(dir, "keys", tick + ".state");
            if (!Web || webFolder == null || File.Exists(state)) { done(File.Exists(state)); return; }
            Debug.Log($"record: downloading {webFolder}/keys/{tick}.state");
            Fetch(new[] { webFolder + "/keys/" + tick + ".state" }, state, done);
        }

        // On the web (21 Nov) the films are files beside the page (web_deploy.py copies the Mac's installed set to films/, a big one
        // cut in parts under Cloudflare's 25 MB a file). The index comes down at launch; a film comes down only when it is played,
        // into the page's memory (temporaryCachePath, not the browser's database, which Unity loads whole at every launch), and
        // the one played before it is dropped, so at most one film is held.
        public static string FilmsRoot => Path.Combine(Web ? Application.temporaryCachePath : DataDir.Data, "films");
        public sealed class Film { public string id, path, personality, map, result, why; public int lastNight, ticks, parts; public ulong seed; public List<Mark> marks = new List<Mark>(); }
        static bool Web => Application.platform == RuntimePlatform.WebGLPlayer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void FetchFilmIndex()
        {
            if (!Web) return;
            Fetch(new[] { "films/index.json" }, Path.Combine(FilmsRoot, "index.json"), ok => Debug.Log("films: index " + (ok ? "fetched, " + Films().Count + " films" : "not on this site")));
            Fetch(new[] { "records/index.json" }, Path.Combine(RecordsRoot, "index.json"), ok => Debug.Log("records: index " + (ok ? "fetched, " + Records().Count + " records" : "not on this site")));
        }

        // The film's file, downloaded first on the web when it is not here yet. done(true) once it is on disk.
        public static void Ready(Film f, Action<bool> done)
        {
            if (!Web || File.Exists(f.path)) { done(File.Exists(f.path)); return; }
            if (Directory.Exists(FilmsRoot)) foreach (var old in Directory.GetFiles(FilmsRoot, "*.film")) File.Delete(old);
            var urls = new List<string>();
            string name = Path.GetFileName(f.path);
            if (f.parts > 1) for (int i = 0; i < f.parts; i++) urls.Add("films/" + name + "." + i);
            else urls.Add("films/" + name);
            Debug.Log($"film: downloading {name} in {urls.Count} part(s)");
            Fetch(urls.ToArray(), f.path, done);
        }

        // The URLs one after the other, relative to the page, joined into one file. done(false) on any failure, and no file left.
        static void Fetch(string[] urls, string file, Action<bool> done)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string page = Application.absoluteURL ?? "";
            int q = page.IndexOfAny(new[] { '?', '#' });
            if (q >= 0) page = page.Substring(0, q);
            string baseUrl = page.Substring(0, page.LastIndexOf('/') + 1);
            var parts = new List<byte[]>();
            void Next(int i)
            {
                if (i == urls.Length)
                {
                    try { using (var s = File.Create(file)) foreach (var p in parts) s.Write(p, 0, p.Length); done(true); }
                    catch (Exception e) { Debug.LogWarning("fetch: " + file + " not written: " + e.Message); done(false); }
                    return;
                }
                var req = UnityEngine.Networking.UnityWebRequest.Get(baseUrl + urls[i]);
                req.SendWebRequest().completed += _ =>
                {
                    bool ok = req.result == UnityEngine.Networking.UnityWebRequest.Result.Success;
                    if (ok) parts.Add(req.downloadHandler.data);
                    else Debug.LogWarning("fetch: " + urls[i] + ": " + req.error);
                    req.Dispose();
                    if (ok) Next(i + 1); else done(false);
                };
            }
            Next(0);
        }

        public static List<Film> Films()
        {
            var list = new List<Film>();
            string index = Path.Combine(FilmsRoot, "index.json");
            if (!File.Exists(index)) return list;
            try
            {
                foreach (var f in JArray.Parse(File.ReadAllText(index)))
                {
                    var film = new Film
                    {
                        id = (string)f["id"], path = Path.Combine(FilmsRoot, (string)f["file"]), personality = (string)f["personality"], map = (string)f["map"],
                        result = (string)f["result"], why = (string)f["why"], lastNight = (int?)f["last_night"] ?? 0, ticks = (int?)f["ticks"] ?? 0, seed = (ulong?)f["seed"] ?? 0,
                        parts = (int?)f["parts"] ?? 1,
                    };
                    // Marks as sim writes them: "tick:kind:label".
                    if (f["marks"] is JArray marks)
                        foreach (var m in marks)
                        {
                            var parts = ((string)m).Split(new[] { ':' }, 3);
                            if (parts.Length == 3 && int.TryParse(parts[0], out int t)) film.marks.Add(new Mark { tick = t, kind = parts[1], label = parts[2] });
                        }
                    if (Web || File.Exists(film.path)) list.Add(film);   // the web downloads it when played (Ready)
                }
            }
            catch (Exception e) { Debug.LogWarning("films: index could not be read: " + e.Message); }
            return list;
        }

        // Whether this app can play a film (its RenderSnapshot shape and format version): null when it can, else why not.
        public static string FilmNotPlayable(Film f)
        {
            if (Web && !File.Exists(f.path)) return null;   // not downloaded yet: checked when played
            // The reader refuses another format or snapshot shape with InvalidDataException: an older film, greyed with a plain line.
            try { using (new Hollowtide.View.FilmReader(f.path)) return null; }
            catch (InvalidDataException) { return Hollowtide.UI.ReplayPlan.OlderFilm; }
            catch (Exception) { return Hollowtide.UI.ReplayPlan.UnreadableFilm; }
        }
        // The sim this app carries, for the World (which does not see the sim's assembly).
        public static string SimCommit => SimBuild.Commit;

        public sealed class Meta
        {
            public string id, personality, dials, map, simCommit, contentCommit, reached, why, outcome, hash;   // hash: the sim's state hash at the last tick
            public ulong seed; public int ring, ticks; public bool tournamentNights;
        }

        public struct Mark { public int tick; public string kind, label; }

        public static Meta ReadMeta(string dir)
        {
            try
            {
                var j = JObject.Parse(File.ReadAllText(Path.Combine(dir, "meta.json")));
                return j.ToObject<Meta>();
            }
            catch (Exception e) { Debug.LogWarning($"replay: no meta in {dir}: {e.Message}"); return null; }
        }

        public static List<Mark> ReadMarks(string dir)
        {
            var list = new List<Mark>();
            try { list.AddRange(ParseMarks(JArray.Parse(File.ReadAllText(Path.Combine(dir, "marks.json"))))); }
            catch (Exception e) { Debug.LogWarning($"replay: no marks in {dir}: {e.Message}"); }
            return list;
        }

        // The keyframe ticks, sorted.
        public static List<int> Keyframes(string dir)
        {
            var ticks = new List<int>();
            var keys = Path.Combine(dir, "keys");
            if (!Directory.Exists(keys)) return ticks;
            foreach (var f in Directory.GetFiles(keys, "*.state")) if (int.TryParse(Path.GetFileNameWithoutExtension(f), out int t)) ticks.Add(t);
            ticks.Sort();
            return ticks;
        }

        public static Dictionary<string, int> KillsAt(string dir, int tick)
        {
            var d = new Dictionary<string, int>();
            try { foreach (var p in JObject.Parse(File.ReadAllText(Path.Combine(dir, "keys", tick + ".json"))).Properties()) d[p.Name] = (int)p.Value; }
            catch { }
            return d;
        }

        // Every game in the folder, its meta read; the index file is written from these.
        public static List<(string dir, Meta meta)> All()
        {
            var list = new List<(string, Meta)>();
            if (!Directory.Exists(Root)) return list;
            foreach (var dir in Directory.GetDirectories(Root))
            {
                var m = ReadMeta(dir);
                if (m != null) list.Add((dir, m));
            }
            list.Sort((a, b) => string.CompareOrdinal(a.Item2.id, b.Item2.id));
            return list;
        }

        public static void WriteIndex()
        {
            var arr = new JArray();
            foreach (var (_, m) in All()) arr.Add(JObject.FromObject(new { m.id, m.personality, m.map, m.reached, m.why, m.ticks, simHash = m.simCommit, m.contentCommit }));
            File.WriteAllText(Path.Combine(Root, "index.json"), arr.ToString());
        }

        // The quick build's line on every greyed record and replay (13 Nov evening, Yassine: iteration builds are Mono, make quick;
        // Mono rounds decimals its own way, so a replay would drift from the game it records).
        public const string QuickBuildWhy = "Replays need the exact build: this is the quick build, open the full one to watch";

        // Exact only on the exact build (IL2CPP), and on the sim and content it was made on.
        public static string NotPlayable(Meta m) =>
            !ExactBuild ? QuickBuildWhy
            : m.simCommit != SimBuild.Commit ? $"made on sim {m.simCommit}, this app is sim {SimBuild.Commit}"
            : m.contentCommit != SimBuild.ContentCommit ? $"made on content {m.contentCommit}, this app is content {SimBuild.ContentCommit}"
            : null;
    }

    // -statecheck <state file> -map <map> (13 Nov, sim's cross-runtime proof): load a saved game state written by another runtime
    // (headless .NET), print its hash, run 600 ticks with no bot and no commands, print the hash again, and quit. Options as the
    // tournament's: MaxRing 3, crowd spacing 1, the tournament's nights.
    public static class StateCheck
    {
        public static void Run(string statePath, string map)
        {
            var content = ContentSource.LoadAll();
            var files = new Dictionary<string, string>();
            foreach (var name in ContentSet.FileNames) if (content.TryGetValue(name, out var t)) files[name] = t;
            var mapData = MapData.FromJson(content[map], map);
            var set = ContentSet.FromJson(files);
            var options = new SimOptions { MaxRing = 3, Profile = "desktop", CrowdSpacingScale = 1f, ExtraNights = Math.Max(0, 12 - GameContent.Build(ContentSet.FromJson(files), 3, "desktop").Calendar.TotalNights) };
            var sim = Hollowtide.Game.Sim.ResumeState(mapData, set, File.ReadAllBytes(statePath), options);
            Debug.Log($"statecheck: loaded {Path.GetFileName(statePath)} at tick {sim.TickCount}, hash {sim.Hash():x16}");
            for (int i = 0; i < 600; i++) sim.Tick();
            Debug.Log($"statecheck: after 600 ticks at tick {sim.TickCount}, hash {sim.Hash():x16}");
        }
    }

    // -savecheck (13 Nov, after the first release build: the quit save threw in every IL2CPP build and nothing caught it): the app
    // makes the run the start menu makes (RealSim.Create, mountain-hold, seed 1), and at tick 0, 300 and 1200 writes its game state
    // to a file, reads the file back with ResumeState and compares tick and hash. One line per case, "savecheck: ok" or
    // "savecheck: FAIL" with the exception and its stack, then "savecheck: done, N failed". mac_smoke runs it on every build.
    public static class SaveCheck
    {
        public static int Run()
        {
            var content = ContentSource.LoadAll();
            var real = new RealSim();
            real.Create(content, "maps/mountain-hold", 1, Caps.FromLimits(content, false));
            var sim = real.Sim;
            var files = new Dictionary<string, string>();
            foreach (var name in ContentSet.FileNames) if (content.TryGetValue(name, out var t)) files[name] = t;
            string path = Path.Combine(DataDir.Arg ?? Application.temporaryCachePath, "savecheck.state");
            int bad = 0;
            foreach (int at in new[] { 0, 300, 1200 })
            {
                while (sim.TickCount < at) sim.Tick();
                try
                {
                    File.WriteAllBytes(path, sim.SaveState());
                    var back = Hollowtide.Game.Sim.ResumeState(MapData.FromJson(content["maps/mountain-hold"], "maps/mountain-hold"), ContentSet.FromJson(files), File.ReadAllBytes(path), new SimOptions { MaxRing = 0, Profile = "desktop", CrowdSpacingScale = 1f });
                    bool same = back.TickCount == sim.TickCount && back.Hash() == sim.Hash();
                    if (!same) bad++;
                    Debug.Log($"savecheck: {(same ? "ok" : "FAIL")} tick {sim.TickCount}, {new FileInfo(path).Length / 1024} KB, reload {(same ? "same" : $"differs: tick {back.TickCount} hash {back.Hash():x16} against {sim.Hash():x16}")}");
                }
                catch (Exception e) { bad++; Debug.Log($"savecheck: FAIL tick {sim.TickCount}: {e}"); }
            }
            try { File.Delete(path); } catch (Exception) { }
            Debug.Log($"savecheck: done, {bad} failed");
            return bad;
        }
    }

    // -resumecheck (14 Nov: his valley Continue threw "Object reference not set" after the state loaded, and no check ever resumed
    // a save in the app): on a save file of its own (SaveSlot.InitForCheck, never the player's), a bot plays the valley for 2400
    // ticks and the game is saved as Back to menu saves it; the save is read as the menu reads it, Continue loads it (SaveResume,
    // the state way) and the run is made from it exactly as the game makes it (RealSim.Create, two snapshot fills, 200 ticks
    // played and drawn). Then the same save stamped with another sim: the launch must delete it and offer no Continue. One line
    // per check, "resumecheck: ok" or "resumecheck: FAIL" with the exception and its stack, then "resumecheck: done, N failed".
    public static class ResumeCheck
    {
        static int bad;
        static void Check(bool ok, string what) { if (!ok) bad++; Debug.Log($"resumecheck: {(ok ? "ok" : "FAIL")} {what}"); }

        public static int Run(string map = "maps/valley")
        {
            bad = 0;
            string file = Path.Combine(DataDir.Arg ?? Application.temporaryCachePath, "resumecheck-save.txt");
            SaveSlot.InitForCheck(file);
            SaveSlot.Clear();
            var content = ContentSource.LoadAll();
            var caps = Caps.FromLimits(content, false);
            int ring = UiGameBridge.MapRing(map, 0);
            int savedTick = -1;
            try
            {
                var played = new RealSim { MaxRing = ring, UseBot = true };
                played.Create(content, map, 2, caps);
                var events = new List<WorldEvent>();
                while (played.Sim.TickCount < 2400 && played.Sim.Outcome == Outcome.Running) { events.Clear(); played.Tick(events); }
                Check(played.SaveNow() == "saved", $"a bot game on {map} saved at tick {played.Sim.TickCount}");
                savedTick = played.Sim.TickCount;
            }
            catch (Exception e) { Check(false, "the game to save: " + e); }

            // Same version: Continue as the menu does it.
            var found = SaveSlot.Load(content);
            Check(found != null && found.MapName == map && found.EndTick == savedTick, $"the save is offered: {(found == null ? "none" : $"{found.MapName} at tick {found.EndTick}")}");
            if (found != null)
            {
                try
                {
                    long tookMs = SaveResume.BeginAndWait(found, content);
                    Check(SaveResume.Ready && SaveResume.Error == null, $"Continue loaded it by {SaveResume.Way ?? "nothing"} in {tookMs} ms{(SaveResume.Error != null ? ": " + SaveResume.Error : "")}{(SaveResume.WhyReplay != null ? ", replay because " + SaveResume.WhyReplay : "")}");
                    Check(SaveResume.Way == "state", "the state was taken, not a replay");
                    var resumed = new RealSim { MaxRing = found.Ring };
                    resumed.Create(content, found.MapName, found.Seed, caps);
                    Check(resumed.Sim.TickCount == savedTick, $"the run starts at tick {resumed.Sim.TickCount}, the save's {savedTick}");
                    var snap = new RenderSnapshot(caps);
                    resumed.Fill(snap); resumed.Fill(new RenderSnapshot(caps));
                    var events = new List<WorldEvent>();
                    for (int i = 0; i < 200; i++) { events.Clear(); resumed.Tick(events); resumed.Fill(snap); }
                    Check(resumed.Sim.Outcome == Outcome.Running, $"played and drawn 200 ticks after it, at tick {resumed.Sim.TickCount}");
                }
                catch (Exception e) { Check(false, "the resumed run: " + e); }
            }

            // Another version: the launch deletes the save and offers no Continue.
            try
            {
                SaveSlot.Clear();
                var played = new RealSim { MaxRing = ring, UseBot = true };
                played.Create(content, map, 3, caps);
                var events = new List<WorldEvent>();
                while (played.Sim.TickCount < 600) { events.Clear(); played.Tick(events); }
                played.SaveNow();
                string text = File.ReadAllText(file);
                string stamp = $"\"sim\":\"{SimBuild.Commit}\"";
                Check(text.Contains(stamp), "the save carries this app's sim stamp");
                File.WriteAllText(file, text.Replace(stamp, "\"sim\":\"0000000\""));
                // 15 Nov (design): a save of another version with its saved state is kept and offered, and Continue loads the state.
                var old = SaveSlot.Load(content);
                bool editor = SimBuild.Commit == "dev";
                Check(editor || (old != null && old.Other != null), $"a save of another sim with its state is offered{(editor ? " (editor: kept)" : old != null ? ": " + old.Other : "")}");
                if (old != null)
                {
                    SaveResume.BeginAndWait(old, content);
                    Check(SaveResume.Ready && SaveResume.Way == "state", $"and Continue loads it by its state ({SaveResume.Way ?? "nothing"}{(SaveResume.Error != null ? ": " + SaveResume.Error : "")})");
                    SaveResume.Take(old.MapName);
                }
                Check(File.Exists(file) && File.Exists(file + ".state"), "and it is still on disk");
                // Without a state it cannot resume on another sim: deleted at once, no Continue (14 Nov rule).
                File.Delete(file + ".state");
                var bare = SaveSlot.Load(content);
                Check(editor || bare == null, $"a save of another sim without its state is not offered{(editor ? " (editor: kept)" : "")}");
                Check(editor || !File.Exists(file), "and it is deleted");
            }
            catch (Exception e) { Check(false, "the mismatched save: " + e); }
            SaveSlot.Clear();
            Debug.Log($"resumecheck: done, {bad} failed");
            return bad;
        }

        // -slotcheck <copy of his save-2.txt, its .state beside it> (15 Nov, design: the proof before a build that changes the sim and
        // content stamps): the copy read as the launch reads his slot (SaveSlot.Load), Continue as the menu runs it (SaveResume, then
        // the run made by RealSim.Create), its day, tick and rules said, a few hundred ticks played and drawn, and the copy still on
        // disk at the end. Only the copy is ever opened; nothing is written to it (the slot is held).
        public static int RunSlotCopy(string file)
        {
            bad = 0;
            Check(File.Exists(file) && File.Exists(file + ".state"), $"the copy and its state are there: {file}");
            SaveSlot.InitForCheck(file);
            SaveSlot.Held = true;
            var content = ContentSource.LoadAll();
            var caps = Caps.FromLimits(content, false);
            var found = SaveSlot.Load(content);
            Check(found != null, found == null ? "Continue offered: NO (see the save: lines)" : $"Continue offered: {found.MapName}, night {found.Night}, tick {found.EndTick}{(found.Other != null ? ", another version: " + found.Other : "")}");
            if (found != null)
            {
                try
                {
                    long tookMs = SaveResume.BeginAndWait(found, content);
                    Check(SaveResume.Ready && SaveResume.Way == "state", $"Continue loaded it by {SaveResume.Way ?? "nothing"} in {tookMs} ms{(SaveResume.Error != null ? ": " + SaveResume.Error : "")}");
                    if (SaveResume.Ready)
                    {
                        SaveSlot.ResumedOther = found.Other != null;
                        var resumed = new RealSim { MaxRing = found.Ring };
                        resumed.Create(content, found.MapName, found.Seed, caps);
                        var st = resumed.Sim.State;
                        Check(resumed.Sim.TickCount >= found.EndTick - 1, $"resumed at tick {resumed.Sim.TickCount} (save {found.EndTick}), day {st.Clock.Day}, rules {resumed.Sim.World.Rules} (today {Hollowtide.Core.World.RulesNow})");
                        var snap = new RenderSnapshot(caps);
                        var events = new List<WorldEvent>();
                        for (int i = 0; i < 600; i++) { events.Clear(); resumed.Tick(events); resumed.Fill(snap); }
                        Check(resumed.Sim.Outcome == Outcome.Running, $"played and drawn 600 ticks after it, at tick {resumed.Sim.TickCount}, day {resumed.Sim.State.Clock.Day}");
                    }
                }
                catch (Exception e) { Check(false, "the resumed run: " + e); }
            }
            Check(File.Exists(file) && File.Exists(file + ".state"), "the copy is still on disk after");
            Debug.Log($"slotcheck: done, {bad} failed");
            return bad;
        }
    }

    // -botrun <personality> -seed <n> -map <maps/id> [-out <id>] [-why "<line>"] (13 Nov): the app plays one bot game with no
    // window and writes it to replays/<id>/, then quits. The sim is made by RealSim.Create exactly as the viewer makes it.
    public static class BotRecord
    {
        public static void Run(string personality, ulong seed, string map, string id, string why, int ring, int stopAt = 0)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            id ??= $"{personality}-{Path.GetFileName(map)}-{seed}";
            string dir = Path.Combine(ReplayStore.Root, id);
            if (Directory.Exists(dir)) foreach (var f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories)) File.Delete(f);
            Directory.CreateDirectory(Path.Combine(dir, "keys"));
            var content = ContentSource.LoadAll();
            var caps = Caps.FromLimits(content, false);
            var real = new RealSim { MaxRing = ring, BotName = personality, BotSeed = seed, TournamentNights = true, Timing = true };
            real.Create(content, map, seed, caps);
            var sim = real.Sim;
            var counter = new SourceCounter(sim);
            var marks = new List<ReplayStore.Mark>();
            int lastPhase = (int)sim.State.Clock.Phase, lowestTick = 0, firstLoss = -1;
            float lowest = float.MaxValue;
            string lossLabel = null;
            void Keyframe()
            {
                int t = sim.TickCount;
                File.WriteAllBytes(Path.Combine(dir, "keys", t + ".state"), sim.SaveState());
                File.WriteAllText(Path.Combine(dir, "keys", t + ".json"), JObject.FromObject(counter.KillsBy).ToString());
            }
            Keyframe();   // tick 0, so a jump back to the start is a load too
            // The first breach (a wall or a building destroyed) and by what: the enemy kind that last hit it (Hit names the attacker).
            var lastHitBy = new Dictionary<int, string>();
            real.Watch = events =>
            {
                counter.Observe(events);
                if (firstLoss >= 0) return;
                for (int i = 0; i < events.Length; i++)
                {
                    var e = events[i];
                    if (e.Type == CoreEvents.Hit && (Ids.Kind(e.Id) == Ids.KindWall || Ids.Kind(e.Id) == Ids.KindBuilding) && Ids.Kind(e.Other) == Ids.KindEnemy
                        && sim.World.Enemies.TryResolve(e.Other, out int es))
                        lastHitBy[e.Id] = sim.State.EnemyKindName(sim.World.Enemies.Kind[es]);
                    bool wall = e.Type == CoreEvents.WallDestroyed, building = e.Type == CoreEvents.BuildingDestroyed;
                    if (!wall && !building) continue;
                    firstLoss = sim.TickCount;
                    string what = (wall ? sim.State.WallKindName(e.Kind) : sim.State.BuildingKindName(e.Kind)) ?? (wall ? "wall" : "building");
                    string by = e.Other == 1 ? "fire" : lastHitBy.TryGetValue(e.Id, out var k) && k != null ? k.Replace('_', ' ') : null;
                    lossLabel = "First breach: " + what.Replace('_', ' ') + (by != null ? " by " + by : "");
                    break;
                }
            };
            StreamWriter movers = null;
            static string Bits(float f) => BitConverter.SingleToInt32Bits(f).ToString("x8");
            var events = new List<WorldEvent>();
            int cap = SimTime.TicksPerSecond * 60 * 60 * 3;
            double loopStart = clock.Elapsed.TotalMilliseconds;   // three hours of game: a bot that never ends is stopped
            if (stopAt > 0) cap = stopAt;   // -stopat N: only the first N ticks (the rounding loop needs the mover dump, not the game)
            while (sim.Outcome == Outcome.Running && sim.TickCount < cap)
            {
                events.Clear();
                real.Tick(events);
                // The state hash every 600 ticks, to find the first tick an app game and a headless game part (13 Nov).
                if (sim.TickCount % 600 == 0) Debug.Log($"botrun hash: tick {sim.TickCount} {sim.Hash():x16}");
                // Where the time goes, every 2400 ticks (2 minutes of game): ms per tick for the bot, the sim, the watcher, and the rest of
                // this loop (the hearth and clock reads, marks, keyframes), and how many garbage collections ran.
                if (sim.TickCount % 2400 == 0 && real.TimedTicks > 0)
                {
                    double all = clock.Elapsed.TotalMilliseconds - loopStart, n = real.TimedTicks;
                    double bot = RealSim.Ms(real.BotTicks) / n, simMs = RealSim.Ms(real.SimTicks) / n, watch = RealSim.Ms(real.WatchTicks) / n;
                    Debug.Log($"botrun pace: tick {sim.TickCount}, {all / n:F2} ms a tick: bot {bot:F2}, sim {simMs:F2}, watch {watch:F2}, rest {all / n - bot - simMs - watch:F2}; enemies {sim.World.Enemies.Count}, gc {System.GC.CollectionCount(0)}");
                    real.BotTicks = real.SimTicks = real.WatchTicks = 0; real.TimedTicks = 0; loopStart = clock.Elapsed.TotalMilliseconds;
                }
                // The hash part by part at tick 600, to name the part where the app and headless .NET part (sim 13 Nov).
                if (sim.TickCount == 600) File.WriteAllText(Path.Combine(dir, "report-600.txt"), sim.HashReport());
                // Every live unit, then enemy, for ticks 1 to 600: id and the exact bits of x, y and hp, so sim can find the first tick and the
                // first body where the app and headless .NET part (sim's ask, 13 Nov; it writes the same lines headless and diffs).
                if (sim.TickCount <= 600)
                {
                    movers ??= new StreamWriter(Path.Combine(dir, "movers-600.txt"));
                    var us = sim.World.Units; var ux = us.X; var uy = us.Y; var uh = us.Hp;
                    for (int i = 0; i < us.High; i++) if (us.IsAlive(i)) movers.WriteLine($"{sim.TickCount} u {us.IdOf(i)} {Bits(ux[i])} {Bits(uy[i])} {Bits(uh[i])}");
                    var es = sim.World.Enemies; var ex = es.X; var ey = es.Y; var eh = es.Hp;
                    for (int i = 0; i < es.High; i++) if (es.IsAlive(i)) movers.WriteLine($"{sim.TickCount} e {es.IdOf(i)} {Bits(ex[i])} {Bits(ey[i])} {Bits(eh[i])}");
                    if (sim.TickCount == 600) { movers.Dispose(); movers = null; }
                }
                var h = sim.State.Hearthfire;
                if (h.MaxHp > 0 && h.Hp / h.MaxHp < lowest) { lowest = h.Hp / h.MaxHp; lowestTick = sim.TickCount; }
                int phase = (int)sim.State.Clock.Phase;
                if (phase != lastPhase)
                {
                    int day = sim.State.Clock.Day;
                    if (phase == (int)Phase.Night) marks.Add(new ReplayStore.Mark { tick = sim.TickCount, kind = Hollowtide.UI.ReplayPlan.Night, label = "Night " + day });
                    if (phase == (int)Phase.Dusk) { marks.Add(new ReplayStore.Mark { tick = sim.TickCount, kind = "dusk", label = "Dusk " + day }); Keyframe(); }
                    if (phase == (int)Phase.Day) Keyframe();
                    lastPhase = phase;
                }
            }
            if (lowest < float.MaxValue) marks.Add(new ReplayStore.Mark { tick = lowestTick, kind = "lowest_hearthfire", label = $"Lowest Hearthfire: {Mathf.RoundToInt(lowest * 100)}%" });
            if (firstLoss >= 0) marks.Add(new ReplayStore.Mark { tick = firstLoss, kind = "first_big_loss", label = lossLabel });
            string outcome = sim.Outcome == Outcome.Won ? "won" : sim.Outcome == Outcome.Lost ? "lost" : "stopped";
            int nightsDone = sim.State.Clock.Day;
            string reached = sim.Outcome == Outcome.Won ? $"won, night {nightsDone}" : sim.Outcome == Outcome.Lost ? $"night {nightsDone}, Hearthfire lost" : $"stopped at night {nightsDone}";
            marks.Add(new ReplayStore.Mark { tick = sim.TickCount, kind = "end", label = "End: " + reached });
            marks.Sort((a, b) => a.tick.CompareTo(b.tick));
            File.WriteAllText(Path.Combine(dir, "log.txt"), sim.SaveText());
            var arr = new JArray();
            foreach (var m in marks) arr.Add(JObject.FromObject(new { m.tick, m.kind, m.label }));
            File.WriteAllText(Path.Combine(dir, "marks.json"), arr.ToString());
            var meta = new ReplayStore.Meta
            {
                id = id, personality = personality, dials = Personality.Named(personality)?.Scaled().Dials(), map = map, seed = seed, ring = ring,
                tournamentNights = true, simCommit = SimBuild.Commit, contentCommit = ContentSource.InUseCommit,
                reached = reached, why = why ?? "", outcome = outcome, ticks = sim.TickCount, hash = sim.Hash().ToString("x16"),
            };
            File.WriteAllText(Path.Combine(dir, "meta.json"), JObject.FromObject(meta).ToString());
            ReplayStore.WriteIndex();
            Debug.Log($"botrun: {id} {outcome} at tick {sim.TickCount} ({reached}), {marks.Count} marks, {ReplayStore.Keyframes(dir).Count} keyframes, hash {sim.Hash():x16}, {clock.Elapsed.TotalSeconds:F0} s, in {dir}");
        }
    }
}
