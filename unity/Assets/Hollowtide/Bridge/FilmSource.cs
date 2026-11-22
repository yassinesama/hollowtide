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
        // Each tick reads the newer frame (one image, as before) and moves what moves back towards the older one; the older is
        // the newer before it, kept, so the film is read forward once.
        RenderSnapshot older, newer;
        FilmEvent[] newerEvents = new FilmEvent[0];
        int olderTick = int.MinValue, newerTick = int.MinValue, gap = 1;
        float beltStep;   // the furthest a belt item goes in one tick (the fastest belt of the film's content)
        int[] pairedFrom = new int[0], byX = new int[0]; float[] xs = new float[0]; bool[] taken = new bool[0];
        readonly List<(float d, int n, int o)> candidates = new List<(float, int, int)>();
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

        // The tick's picture into the snapshot: the newer saved frame, with what moves (belt items, walkers, the hero, shots) put
        // where it stood this tick on its way from the older frame. The events of a saved frame go out with the next Tick.
        public void Fill(RenderSnapshot s)
        {
            Pair(tick);
            if (newerTick == int.MinValue) { int at = reader.Frame(tick, s, out var ev); if (at == tick && ev != null) pending = ev; return; }
            reader.Frame(newerTick, s, out _);   // the reader stands there already: one image, no deltas
            if (tick == newerTick) pending = newerEvents;
            float u = (float)(tick - olderTick) / (newerTick - olderTick), uBefore = Math.Max(0f, (float)(tick - 1 - olderTick) / (newerTick - olderTick));
            Items(s, u, uBefore);
            if (tick == newerTick) return;
            Walkers(s.Enemies, older.Enemies, u); Walkers(s.Units, older.Units, u);
            s.HeroX = Lerp(older.HeroX, s.HeroX, u); s.HeroY = Lerp(older.HeroY, s.HeroY, u); s.HeroFacing = LerpAngle(older.HeroFacing, s.HeroFacing, u);
            // Shots back along their flight from the newer frame (one shot in between starts a little inside what shot it).
            float back = (newerTick - tick) * RenderSnapshot.TickSeconds;
            for (int i = 0; i < s.ProjectileCount; i++) { s.ProjX[i] -= s.ProjDirX[i] * s.ProjSpeed[i] * back; s.ProjY[i] -= s.ProjDirY[i] * s.ProjSpeed[i] * back; }
        }

        // Makes (older, newer) the two saved frames with older < t <= newer. Playing on, the newer becomes the older and only the
        // next frame is read; after a seek both are read again. Reads go forward only, so the reader never replays a chunk.
        void Pair(int t)
        {
            if (t > olderTick && t <= newerTick) return;
            if (t <= reader.FirstTick) { olderTick = newerTick = int.MinValue; return; }
            int o;
            if (newerTick != int.MinValue && t == newerTick + 1) { (older, newer) = (newer, older); o = olderTick = newerTick; }
            else { o = reader.Frame(t - 1, older, out _); olderTick = o; gap = 1; }
            // The next saved frame: the film's own step first, one tick further each try when it is not there.
            int n = o;
            for (int k = 0; n <= o && o + gap + k <= last; k++) n = reader.Frame(o + gap + k, newer, out newerEvents);
            if (n <= o) { olderTick = newerTick = int.MinValue; return; }
            gap = n - o; newerTick = n;
            newerEvents ??= Array.Empty<FilmEvent>();
            PairItems();
        }

        // Each belt item of the newer frame and where it stood in the older one: of the older items of its kind within what a belt
        // carries in that time and not ahead of it (a belt never takes an item back), the nearest pairs first, each older item once.
        // -1: it came onto the belt in between. Older items are looked up by their x, so a full base stays quick.
        void PairItems()
        {
            int nc = newer.BeltItemCount, oc = older.BeltItemCount;
            if (pairedFrom.Length < nc) pairedFrom = new int[Math.Max(nc, pairedFrom.Length * 2)];
            if (taken.Length < oc) { int size = Math.Max(oc, taken.Length * 2); taken = new bool[size]; byX = new int[size]; xs = new float[size]; }
            for (int j = 0; j < oc; j++) { taken[j] = false; byX[j] = j; xs[j] = older.ItemX[j]; }
            Array.Sort(xs, byX, 0, oc);
            float reach = beltStep * (newerTick - olderTick) * 1.25f + 0.01f, reach2 = reach * reach;
            candidates.Clear();
            for (int i = 0; i < nc; i++)
            {
                pairedFrom[i] = -1;
                float x = newer.ItemX[i], y = newer.ItemY[i];
                int lo = 0, hi = oc;
                while (lo < hi) { int mid = (lo + hi) >> 1; if (xs[mid] < x - reach) lo = mid + 1; else hi = mid; }
                for (int k = lo; k < oc && xs[k] <= x + reach; k++)
                {
                    int j = byX[k];
                    if (older.ItemKind[j] != newer.ItemKind[i]) continue;
                    float dx = x - older.ItemX[j], dy = y - older.ItemY[j], d = dx * dx + dy * dy;
                    if (d > reach2 || dx * newer.ItemDirX[i] + dy * newer.ItemDirY[i] < -0.02f) continue;
                    candidates.Add((d, i, j));
                }
            }
            candidates.Sort((a, b) => a.d.CompareTo(b.d));
            foreach (var (_, i, j) in candidates)
                if (pairedFrom[i] < 0 && !taken[j]) { pairedFrom[i] = j; taken[j] = true; }
        }

        // The newer frame's belt items (already in the snapshot), each at its place this tick and the tick before, on the line
        // from its older place.
        void Items(RenderSnapshot s, float u, float uBefore)
        {
            int n = Math.Min(s.BeltItemCount, newer.BeltItemCount);
            for (int i = 0; i < n; i++)
            {
                int j = pairedFrom[i];
                float tx = newer.ItemX[i], ty = newer.ItemY[i], fx = j >= 0 ? older.ItemX[j] : tx, fy = j >= 0 ? older.ItemY[j] : ty;
                s.ItemX[i] = Lerp(fx, tx, u); s.ItemY[i] = Lerp(fy, ty, u);
                s.ItemPrevX[i] = Lerp(fx, tx, uBefore); s.ItemPrevY[i] = Lerp(fy, ty, uBefore);
            }
        }

        // Walkers that hold the same body in both frames, moved back from their newer place on the line to their older one.
        static void Walkers(Movers at, Movers from, float u)
        {
            int high = Math.Min(at.High, from.High);
            for (int i = 0; i < high; i++)
            {
                if (!at.Alive[i] || !from.Alive[i] || at.Generation[i] != from.Generation[i]) continue;
                at.X[i] = Lerp(from.X[i], at.X[i], u); at.Y[i] = Lerp(from.Y[i], at.Y[i], u);
                at.Facing[i] = LerpAngle(from.Facing[i], at.Facing[i], u);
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
