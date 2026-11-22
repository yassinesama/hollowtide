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
        // The two saved frames round the tick shown (22 Nov, replay-belts: a film keeps one frame in four ticks; shown as it was,
        // each frame stood for four ticks, belt items slid one tick, snapped back and slid again, shots the same, walkers stood
        // and jumped). Every tick between two saved frames is worked out from both, as the live game would have drawn it.
        RenderSnapshot older, newer;
        byte[] olderImage, newerImage;
        FilmEvent[] newerEvents = new FilmEvent[0];
        int olderTick = int.MinValue, newerTick = int.MinValue;
        float beltStep;   // the furthest a belt item goes in one tick (the fastest belt of the film's content)
        int[] pairedFrom = new int[0]; bool[] taken = new bool[0];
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
            older = new RenderSnapshot(caps); newer = new RenderSnapshot(caps);
            olderTick = newerTick = int.MinValue;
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
            beltStep = sim.Content.Tables.Belt.Speed * Math.Max(1f, MaxBeltScale(files)) * RenderSnapshot.TickSeconds;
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

        // The tick's picture into the snapshot: a saved frame as it is, a tick between two saved frames worked out from both.
        // The events of a saved frame go out with the next Tick.
        public void Fill(RenderSnapshot s)
        {
            Pair(tick);
            if (newerTick == int.MinValue || olderTick == int.MinValue) { int at = reader.Frame(tick, s, out var ev); if (at == tick && ev != null) pending = ev; return; }
            if (tick == newerTick) { FilmImage.Into(newerImage, s); pending = newerEvents; }
            else FilmImage.Into(olderImage, s);
            float u = (float)(tick - olderTick) / (newerTick - olderTick), uBefore = (float)(tick - 1 - olderTick) / (newerTick - olderTick);
            Items(s, u, uBefore);
            if (tick == newerTick) return;
            Walkers(s.Enemies, newer.Enemies, u); Walkers(s.Units, newer.Units, u);
            s.HeroX = Lerp(older.HeroX, newer.HeroX, u); s.HeroY = Lerp(older.HeroY, newer.HeroY, u); s.HeroFacing = LerpAngle(older.HeroFacing, newer.HeroFacing, u);
            // Shots fly straight on from the older frame (one that lands in between is gone at the newer one).
            float ahead = (tick - olderTick) * RenderSnapshot.TickSeconds;
            for (int i = 0; i < s.ProjectileCount; i++) { s.ProjX[i] += s.ProjDirX[i] * s.ProjSpeed[i] * ahead; s.ProjY[i] += s.ProjDirY[i] * s.ProjSpeed[i] * ahead; }
        }

        // Makes (older, newer) the two saved frames with older < t <= newer. Reads go forward only, so the reader never
        // replays a chunk from its keyframe; a seek back starts the pair again.
        void Pair(int t)
        {
            if (t > olderTick && t <= newerTick) return;
            if (t <= reader.FirstTick) { olderTick = newerTick = int.MinValue; return; }
            int o = reader.Frame(t - 1, older, out _);
            int n = o;
            for (int k = 0; k < 4096 && n < t && t - 1 + k <= last; k++) n = reader.Frame(t + k, newer, out newerEvents);
            if (n < t) { olderTick = newerTick = int.MinValue; return; }
            olderTick = o; newerTick = n;
            newerEvents ??= Array.Empty<FilmEvent>();
            olderImage = FilmImage.Bytes(older); newerImage = FilmImage.Bytes(newer);
            PairItems();
        }

        // Each belt item of the newer frame and where it stood in the older one: the nearest item of its kind within what a
        // belt carries it in that time, each older item taken once (items on a belt stand at least a spacing apart, further
        // than the step between two saved frames). -1: it came onto the belt in between.
        void PairItems()
        {
            int nc = newer.BeltItemCount, oc = older.BeltItemCount;
            if (pairedFrom.Length < nc) pairedFrom = new int[Math.Max(nc, pairedFrom.Length * 2)];
            if (taken.Length < oc) taken = new bool[Math.Max(oc, taken.Length * 2)];
            Array.Clear(taken, 0, oc);
            float reach = beltStep * (newerTick - olderTick) * 1.25f + 0.01f, reach2 = reach * reach;
            for (int i = 0; i < nc; i++)
            {
                int best = -1; float bestD = reach2;
                for (int j = 0; j < oc; j++)
                {
                    if (taken[j] || older.ItemKind[j] != newer.ItemKind[i]) continue;
                    float dx = newer.ItemX[i] - older.ItemX[j], dy = newer.ItemY[i] - older.ItemY[j], d = dx * dx + dy * dy;
                    if (d <= bestD) { bestD = d; best = j; }
                }
                pairedFrom[i] = best;
                if (best >= 0) taken[best] = true;
            }
        }

        // The newer frame's belt items, each at its place this tick and the tick before, on the line from its older place.
        void Items(RenderSnapshot s, float u, float uBefore)
        {
            int n = Math.Min(newer.BeltItemCount, s.ItemX.Length);
            s.BeltItemCount = n;
            for (int i = 0; i < n; i++)
            {
                s.ItemKind[i] = newer.ItemKind[i]; s.ItemDirX[i] = newer.ItemDirX[i]; s.ItemDirY[i] = newer.ItemDirY[i]; s.ItemBridge[i] = newer.ItemBridge[i];
                int j = pairedFrom[i];
                float fx = j >= 0 ? older.ItemX[j] : newer.ItemX[i], fy = j >= 0 ? older.ItemY[j] : newer.ItemY[i];
                float b = Math.Max(0f, uBefore);
                s.ItemX[i] = Lerp(fx, newer.ItemX[i], u); s.ItemY[i] = Lerp(fy, newer.ItemY[i], u);
                s.ItemPrevX[i] = Lerp(fx, newer.ItemX[i], b); s.ItemPrevY[i] = Lerp(fy, newer.ItemY[i], b);
            }
        }

        // Walkers that hold the same body in both frames, on the line between their two places.
        static void Walkers(Movers at, Movers next, float u)
        {
            int high = Math.Min(at.High, next.High);
            for (int i = 0; i < high; i++)
            {
                if (!at.Alive[i] || !next.Alive[i] || at.Generation[i] != next.Generation[i]) continue;
                at.X[i] = Lerp(at.X[i], next.X[i], u); at.Y[i] = Lerp(at.Y[i], next.Y[i], u);
                at.Facing[i] = LerpAngle(at.Facing[i], next.Facing[i], u);
            }
        }

        static float Lerp(float a, float b, float u) => a + (b - a) * u;
        static float LerpAngle(float a, float b, float u) { float d = ((b - a) % 360f + 540f) % 360f - 180f; return a + d * u; }

        // The highest belt speed scale any season of the film's content sets (winter is slower, none is faster today).
        static float MaxBeltScale(Dictionary<string, string> files)
        {
            float most = 1f;
            foreach (var kv in files)
            {
                int at = 0;
                while ((at = kv.Value.IndexOf("\"beltSpeedScale\"", at, StringComparison.Ordinal)) >= 0)
                {
                    at += 16;
                    int colon = kv.Value.IndexOf(':', at); if (colon < 0) break;
                    int end = colon + 1; while (end < kv.Value.Length && " \t-.0123456789".IndexOf(kv.Value[end]) >= 0) end++;
                    if (float.TryParse(kv.Value.Substring(colon + 1, end - colon - 1).Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) && v > most) most = v;
                }
            }
            return most;
        }

        // A jump: the next Fill reads the frame there; no events from the skipped part.
        public void SeekTo(int target)
        {
            tick = Math.Max(reader.FirstTick, Math.Min(last, target));
            pending = Array.Empty<FilmEvent>();
            olderTick = newerTick = int.MinValue;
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
