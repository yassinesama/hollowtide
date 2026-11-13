using System;
using System.Collections.Generic;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.View;
using G = Hollowtide.Game;

namespace Hollowtide.Bridge
{
    // A recorded film played like a video (13 Nov, Yassine through design: watch the tournament's own best and worst games): the
    // runner's source when a film plays, in place of RealSim. No simulation: each Fill reads the frame at the current tick
    // from the film (sim/View/Film.cs, shift-sim's reader; the snapshot the tournament's filler wrote, field for field), each Tick
    // hands on that frame's events and moves the tick on. A jump is SeekTo: the reader inflates one chunk and is there at once.
    // Commands are refused: nobody plays a film. The names and the map come from the film's own content and map files, so a
    // film made on other content still draws right.
    public sealed class FilmSource : ISimSource
    {
        // The next run plays this film (set by the bridge before a restart; taken by Create).
        public static string NextFilm;

        FilmReader reader;
        int tick, last;
        FilmEvent[] pending = new FilmEvent[0];
        readonly List<string> items = new List<string>(), buildings = new List<string>(), enemies = new List<string>(), units = new List<string>(), projectiles = new List<string>(), walls = new List<string>();
        readonly List<bool> flying = new List<bool>();
        public MapView Map { get; } = new MapView();
        public string Path { get; private set; }
        public string MetaJson => reader?.MetaJson;
        public int CurrentTick => tick;
        public int FirstTick => reader != null ? reader.FirstTick : 0;
        public int LastTick => last;
        public bool Over => tick >= last;

        public void Create(IReadOnlyDictionary<string, string> content, string map, ulong seed, Caps caps)
        {
            Path = NextFilm; NextFilm = null;
            if (Path == null) throw new Exception("film: no film to play");
            reader = new FilmReader(Path);
            reader.Map(Map);
            tick = reader.FirstTick; last = reader.LastTick;
            // The names, read the way RealSim reads them, from a sim made on the film's own content and map (never ticked).
            var files = new Dictionary<string, string>();
            // Named as in content/ ("buildings.json", "maps/valley.json"); the content loader keys them without the extension.
            foreach (var (name, text) in reader.Files) files[name.EndsWith(".json") ? name.Substring(0, name.Length - 5) : name] = text;
            var set = new Dictionary<string, string>();
            foreach (var name in ContentSet.FileNames) if (files.TryGetValue(name, out var t)) set[name] = t;
            string mapKey = null;
            foreach (var k in files.Keys) if (k.StartsWith("maps/")) mapKey = k;
            if (mapKey == null) throw new Exception("film: no map file in the film");
            var sim = G.Sim.Create(MapData.FromJson(files[mapKey], mapKey), ContentSet.FromJson(set), seed, new SimOptions());
            var st = sim.State;
            for (int i = 0; i < st.ItemCount; i++) items.Add(st.ItemName(i));
            for (int i = 0; i < 256; i++) { var n = st.BuildingKindName(i); if (n == null) break; buildings.Add(n); }
            for (int i = 0; i < 256; i++) { var n = st.EnemyKindName(i); if (n == null) break; enemies.Add(n); }
            for (int i = 0; i < enemies.Count; i++) flying.Add(sim.Content.Tables.Enemies[i].Flies);
            for (int i = 0; i < 256; i++) { var n = st.UnitKindName(i); if (n == null) break; units.Add(n); }
            for (int i = 0; i < 64; i++) { var n = st.WallKindName(i); if (n == null) break; walls.Add(n); }
            for (int i = 0; i < 256; i++) { string n; try { n = st.ProjectileName(i); } catch { n = null; } if (n == null) break; projectiles.Add(n); }
        }

        public bool Apply(object command, out string reason) { reason = "film"; return false; }
        public bool Check(object command, out string reason) { reason = "film"; return false; }

        // The events of the frame last read, then one tick on (stops at the film's last tick).
        public void Tick(List<WorldEvent> events)
        {
            foreach (var e in pending) events.Add(new WorldEvent { Type = e.Type, Id = e.Id, Kind = e.Kind, Other = e.Other, Amount = e.Amount, X = e.X, Y = e.Y });
            pending = Array.Empty<FilmEvent>();
            if (tick < last) tick++;
        }

        // The frame at this tick (or the one before) into the snapshot; its events go out with the next Tick.
        public void Fill(RenderSnapshot s)
        {
            int at = reader.Frame(tick, s, out var events);
            if (at == tick && events != null) pending = events;
        }

        // A jump: the next Fill reads the frame there; no events from the skipped part.
        public void SeekTo(int target)
        {
            tick = Math.Max(reader.FirstTick, Math.Min(last, target));
            pending = Array.Empty<FilmEvent>();
        }

        public IReadOnlyList<string> ItemNames => items;
        public IReadOnlyList<string> BuildingNames => buildings;
        public IReadOnlyList<string> EnemyNames => enemies;
        public IReadOnlyList<bool> EnemyFlying => flying;
        public IReadOnlyList<string> UnitNames => units;
        public IReadOnlyList<string> ProjectileNames => projectiles;
        public IReadOnlyList<string> WallNames => walls;
        public string EventName(int type) => ((G.EventType)type).ToString();
    }
}
