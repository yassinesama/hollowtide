// Film layout study (13 Nov, design and Yassine: a night 7 film is 75 MB and a better zipper on top gains nothing, so the gain
// must come from the layout). Reads one film through sim/View's own FilmReader, frame by frame, and re-encodes it several ways,
// chunk by chunk (one chunk = 600 ticks = 30 s of game), printing a table of sizes and the decode time of one chunk.
//   a) the film as it is;  b) the raw frame images, uncompressed;  c) the film's own delta (changed runs as XOR) with deflate,
//      brotli and zstd -19 (a frame's whole 3 MB XOR image through brotli 11 took 45 minutes a film);
//   d) columns: enemies, units, projectiles and belt items as their own columns (positions in centimetres as 16-bit numbers,
//      each the difference from the same entity in the frame before; states, hp and facing as bytes), everything else XOR-delta;
//   e) d without what the screen can work out (projectile start, target, direction and speed, item bridge flags);
//   f) e at half the frame rate (a frame every 8 ticks);  g) the share of bytes per group of fields, and the top fields.
// Streams: only the frame before is kept, every layout goes straight into its compressors, so a 75 MB film fits in memory.
// Usage: dotnet run --project unity/tools/filmstudy -c Release -- <film> [--tables <folder>]
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using Hollowtide.Bridge;
using Hollowtide.View;

static class FilmStudy
{
    const int FramesPerChunk = 150;   // 600 ticks at a frame every 4 ticks
    static readonly string Tmp = Path.Combine(Path.GetTempPath(), "filmstudy");

    // One layout's three compressed sizes: deflate and brotli in memory, zstd -19 through its command line at each chunk's end.
    sealed class Packer
    {
        public readonly string Name;
        public long Raw, Def, Bro, Zst;
        MemoryStream defOut, broOut; DeflateStream def; BrotliStream bro; FileStream zraw;
        public byte[] MidDef, MidBro, MidZst; bool mid;
        public Packer(string name) { Name = name; Directory.CreateDirectory(Tmp); }
        public void Begin(bool isMid)
        {
            mid = isMid;
            defOut = new MemoryStream(); broOut = new MemoryStream();
            def = new DeflateStream(defOut, CompressionLevel.SmallestSize, true);
            bro = new BrotliStream(broOut, CompressionLevel.SmallestSize, true);
            zraw = File.Create(Path.Combine(Tmp, Name + ".raw"));
        }
        public void Write(byte[] b) { Raw += b.Length; def.Write(b, 0, b.Length); bro.Write(b, 0, b.Length); zraw.Write(b, 0, b.Length); }
        public void End()
        {
            def.Dispose(); bro.Dispose(); zraw.Dispose();
            Def += defOut.Length; Bro += broOut.Length;
            string raw = Path.Combine(Tmp, Name + ".raw"), z = raw + ".zst";
            Run("zstd", $"-19 -q -f -o \"{z}\" \"{raw}\"");
            Zst += new FileInfo(z).Length;
            if (mid) { MidDef = defOut.ToArray(); MidBro = broOut.ToArray(); MidZst = File.ReadAllBytes(z); }
        }
    }

    static void Main(string[] args)
    {
        string path = args[0];
        var clock = Stopwatch.StartNew();
        var reader = new FilmReader(path);
        var s = new RenderSnapshot(CapsOf(reader));
        int first = reader.FirstTick, last = reader.LastTick;
        int frameCount = (last - first) / 4 + 1, chunkCount = (frameCount + FramesPerChunk - 1) / FramesPerChunk, midChunk = chunkCount / 2;

        var xor = new Packer("xor"); var events = new Packer("events");
        var cols = new Packer("cols"); var rest = new Packer("rest");
        var leanRest = new Packer("leanrest");
        var halfCols = new Packer("halfcols"); var halfRest = new Packer("halfrest");
        // The bodies alone, two orders (design 13 Nov: column stores gain a lot from entity then frame): frame by frame as in d,
        // and entity by entity (each body's whole life in the chunk together).
        var bodiesByFrame = new Packer("bodiesframe"); var bodiesByEntity = new Packer("bodiesentity");
        var chunkBodies = new List<(Frame.Body[] enemies, Frame.Body[] units)>();
        // --tables <dir>: the film as plain CSV tables for Parquet (design 13 Nov).
        int ti = Array.IndexOf(args, "--tables");
        var tables = ti >= 0 && ti + 1 < args.Length ? new Tables(args[ti + 1]) : null;
        var groups = Frame.GroupNames.ToDictionary(g => g, g => 0L);
        var fields = Frame.FieldNames.ToDictionary(n => n, n => 0L);
        var groupOut = new Dictionary<string, (MemoryStream, DeflateStream)>();
        var fieldOut = new Dictionary<string, (MemoryStream, DeflateStream)>();
        long raw = 0; int frames = 0, chunk = -1, inChunk = 0, midTick = 0;
        Frame prev = null, prevHalf = null;
        var colWriters = new Dictionary<string, MemoryStream>(); var halfWriters = new Dictionary<string, MemoryStream>();

        void BeginChunk()
        {
            chunk++; inChunk = 0; prev = null; prevHalf = null;
            bool m = chunk == midChunk;
            foreach (var p in new[] { xor, events, rest, leanRest, halfRest }) p.Begin(m);
            colWriters.Clear(); halfWriters.Clear(); chunkBodies.Clear();
            groupOut.Clear(); fieldOut.Clear();
            foreach (var g in Frame.GroupNames) { var ms = new MemoryStream(); groupOut[g] = (ms, new DeflateStream(ms, CompressionLevel.Optimal, true)); }
            foreach (var n in Frame.FieldNames) { var ms = new MemoryStream(); fieldOut[n] = (ms, new DeflateStream(ms, CompressionLevel.Optimal, true)); }
        }
        void EndChunk()
        {
            foreach (var p in new[] { xor, events, rest, leanRest, halfRest }) p.End();
            bool m = chunk == midChunk;
            cols.Begin(m); foreach (var kv in colWriters.OrderBy(k => k.Key)) cols.Write(kv.Value.ToArray()); cols.End();
            halfCols.Begin(m); foreach (var kv in halfWriters.OrderBy(k => k.Key)) halfCols.Write(kv.Value.ToArray()); halfCols.End();
            bodiesByFrame.Begin(m); foreach (var kv in colWriters.Where(k => k.Key.StartsWith("enemy") || k.Key.StartsWith("unit")).OrderBy(k => k.Key)) bodiesByFrame.Write(kv.Value.ToArray()); bodiesByFrame.End();
            bodiesByEntity.Begin(m); bodiesByEntity.Write(EntityMajor(chunkBodies)); bodiesByEntity.End();
            foreach (var kv in groupOut) { kv.Value.Item2.Dispose(); groups[kv.Key] += kv.Value.Item1.Length; }
            foreach (var kv in fieldOut) { kv.Value.Item2.Dispose(); fields[kv.Key] += kv.Value.Item1.Length; }
        }

        int got = -1;
        for (int t = first; t <= last; t++)
        {
            int at = reader.Frame(t, s, out var ev);
            if (at == got) continue;
            got = at;
            if (prev == null && inChunk == 0 || inChunk == FramesPerChunk) { if (chunk >= 0) EndChunk(); BeginChunk(); }
            if (chunk == midChunk && inChunk == 8) midTick = at;
            var f = Frame.Of(s, ev);
            raw += f.Image.Length;
            xor.Write(prev == null ? f.Image : Runs(f.Image, prev.Image));
            events.Write(f.Events);
            rest.Write(prev == null ? f.Rest : Runs(f.Rest, prev.Rest));
            leanRest.Write(prev == null ? f.LeanRest : Runs(f.LeanRest, prev.LeanRest));
            Columns(colWriters, f, prev);
            chunkBodies.Add((f.Enemies, f.Units));
            tables?.Write(at, s, f, ev);
            foreach (var g in Frame.GroupNames) { var b = f.Group(g); var o = prev == null ? b : Runs(b, prev.Group(g)); groupOut[g].Item2.Write(o, 0, o.Length); }
            foreach (var n in Frame.FieldNames) { var b = f.Fields[n]; var o = prev == null ? b : Runs(b, prev.Fields[n]); fieldOut[n].Item2.Write(o, 0, o.Length); }
            if (inChunk % 2 == 0)
            {
                halfRest.Write(prevHalf == null ? f.LeanRest : Runs(f.LeanRest, prevHalf.LeanRest));
                Columns(halfWriters, f, prevHalf);
                prevHalf = f;
            }
            prev = f; inChunk++; frames++;
            if (frames % 1000 == 0) Console.Error.WriteLine($"  {frames} of about {frameCount} frames, {clock.Elapsed.TotalSeconds:F0} s");
        }
        if (chunk >= 0) EndChunk();

        long fileBytes = new FileInfo(path).Length;
        Console.WriteLine($"film {Path.GetFileName(path)}: {frames} frames, ticks {first} to {last}, {chunk + 1} chunks of 30 s, studied in {clock.Elapsed.TotalSeconds:F0} s");
        Console.WriteLine();
        Row("a) the film as it is (format 2: XOR runs, deflate)", fileBytes, TimeFilmJump(path, midTick));
        Row("b) the raw frame images, uncompressed", raw, 0);
        Row("c) XOR deltas, deflate", xor.Def + events.Def, Time(xor.MidDef, Inflate) + Time(events.MidDef, Inflate));
        Row("c) XOR deltas, brotli 11", xor.Bro + events.Bro, Time(xor.MidBro, Unbrotli) + Time(events.MidBro, Unbrotli));
        Row("c) XOR deltas, zstd -19", xor.Zst + events.Zst, TimeZstd(xor.MidZst) + TimeZstd(events.MidZst));
        Row("d) columns, deflate", cols.Def + rest.Def + events.Def, Time(cols.MidDef, Inflate) + Time(rest.MidDef, Inflate) + Time(events.MidDef, Inflate));
        Row("d) columns, brotli 11", cols.Bro + rest.Bro + events.Bro, Time(cols.MidBro, Unbrotli) + Time(rest.MidBro, Unbrotli) + Time(events.MidBro, Unbrotli));
        Row("d) columns, zstd -19", cols.Zst + rest.Zst + events.Zst, TimeZstd(cols.MidZst) + TimeZstd(rest.MidZst) + TimeZstd(events.MidZst));
        Row("e) d without what the screen can work out, deflate", cols.Def + leanRest.Def + events.Def, 0);
        Row("e) d without what the screen can work out, zstd -19", cols.Zst + leanRest.Zst + events.Zst, 0);
        Row("f) e at half the frames (every 8 ticks), zstd -19", halfCols.Zst + halfRest.Zst + events.Zst, 0);
        Row("d) the bodies alone, frame then entity, zstd -19", bodiesByFrame.Zst, 0);
        Row("d) the bodies alone, entity then frame, zstd -19", bodiesByEntity.Zst, 0);
        Row("d) the bodies alone, frame then entity, deflate", bodiesByFrame.Def, 0);
        Row("d) the bodies alone, entity then frame, deflate", bodiesByEntity.Def, 0);
        tables?.Dispose();
        if (tables != null) Console.WriteLine($"tables written to {tables.Dir}");
        Console.WriteLine($"   (raw before compression: columns {cols.Raw / 1048576.0:F0} MB, rest {rest.Raw / 1048576.0:F0} MB, lean rest {leanRest.Raw / 1048576.0:F0} MB, events {events.Raw / 1048576.0:F1} MB)");
        Console.WriteLine();
        Console.WriteLine("g) share of the XOR-delta bytes by group (each group deflated on its own):");
        groups["events"] = events.Def;
        long all = groups.Values.Sum();
        foreach (var kv in groups.OrderByDescending(kv => kv.Value)) Console.WriteLine($"   {kv.Key,-12} {kv.Value / 1048576.0,7:F2} MB  {100.0 * kv.Value / all,5:F1}%");
        Console.WriteLine();
        Console.WriteLine("top fields (each field's XOR deltas deflated on its own):");
        foreach (var kv in fields.OrderByDescending(kv => kv.Value).Take(12)) Console.WriteLine($"   {kv.Key,-24} {kv.Value / 1048576.0,7:F2} MB");
        Console.WriteLine($"done in {clock.Elapsed.TotalSeconds:F0} s");
    }

    static void Row(string what, long bytes, double ms) =>
        Console.WriteLine($"{what,-56} {bytes / 1048576.0,8:F1} MB  {(ms > 0 ? $"{ms,7:F1} ms to decode one 30 s chunk" : "")}");

    // The snapshot sized as the recorder's: from the film's own limits file.
    static Caps CapsOf(FilmReader r)
    {
        var files = new Dictionary<string, string>();
        foreach (var (name, text) in r.Files) files[name.EndsWith(".json") ? name.Substring(0, name.Length - 5) : name] = text;
        return Caps.FromLimits(files, false);
    }

    // ---------- one frame ----------
    sealed class Frame
    {
        public byte[] Image, Events, Rest, LeanRest;
        public readonly Dictionary<string, byte[]> Fields = new Dictionary<string, byte[]>();
        public Body[] Enemies, Units;
        public int ProjCount, ItemCount;
        public float[] ProjX, ProjY, ItemX, ItemY; public int[] ProjKind, ItemKind;

        public static readonly List<string> FieldNames = new List<string>();
        public static readonly string[] GroupNames = { "enemies", "units", "projectiles", "belt items", "buildings", "belts", "fog", "nodes", "other" };
        static readonly List<(string name, FieldInfo f, FieldInfo inner)> arrays = Arrays();

        static List<(string, FieldInfo, FieldInfo)> Arrays()
        {
            var list = new List<(string, FieldInfo, FieldInfo)>();
            foreach (var f in typeof(RenderSnapshot).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (f.FieldType.IsArray && f.FieldType.GetElementType().IsPrimitive) list.Add((f.Name, f, null));
                if (f.FieldType == typeof(Movers))
                    foreach (var g in typeof(Movers).GetFields(BindingFlags.Public | BindingFlags.Instance))
                        if (g.FieldType.IsArray && g.FieldType.GetElementType().IsPrimitive) list.Add((f.Name + "." + g.Name, f, g));
            }
            foreach (var a in list) FieldNames.Add(a.Item1);
            return list;
        }

        static string GroupOf(string name) =>
            name.StartsWith("Enemies.") ? "enemies" : name.StartsWith("Units.") ? "units" : name.StartsWith("Proj") ? "projectiles"
            : name.StartsWith("Item") ? "belt items" : name.StartsWith("Building") || name.StartsWith("Hopper") ? "buildings"
            : name.StartsWith("Belt") || name.StartsWith("Gap") || name.StartsWith("Burn") || name.StartsWith("Splitter") ? "belts"
            : name == "Fog" ? "fog" : name.StartsWith("Node") ? "nodes" : "other";

        readonly Dictionary<string, byte[]> groupCache = new Dictionary<string, byte[]>();
        public byte[] Group(string g) => groupCache.TryGetValue(g, out var b) ? b : groupCache[g] = Join(FieldNames.Where(n => GroupOf(n) == g).Select(n => Fields[n]));

        public static Frame Of(RenderSnapshot s, FilmEvent[] events)
        {
            var f = new Frame { Image = FilmImage.Bytes(s) };
            var ev = new MemoryStream(); var w = new BinaryWriter(ev);
            foreach (var e in events ?? new FilmEvent[0]) { w.Write(e.Type); w.Write(e.Id); w.Write(e.Kind); w.Write(e.Other); w.Write(e.Amount); w.Write(e.X); w.Write(e.Y); }
            f.Events = ev.ToArray();
            foreach (var (name, fi, inner) in arrays)
            {
                var a = (Array)(inner == null ? fi.GetValue(s) : inner.GetValue(fi.GetValue(s)));
                var b = new byte[Buffer.ByteLength(a)]; Buffer.BlockCopy(a, 0, b, 0, b.Length);
                f.Fields[name] = b;
            }
            f.Enemies = Bodies(s.Enemies); f.Units = Bodies(s.Units);
            f.ProjCount = s.ProjectileCount; f.ProjX = s.ProjX[..f.ProjCount]; f.ProjY = s.ProjY[..f.ProjCount]; f.ProjKind = s.ProjKind[..f.ProjCount];
            f.ItemCount = s.BeltItemCount; f.ItemX = s.ItemX[..f.ItemCount]; f.ItemY = s.ItemY[..f.ItemCount]; f.ItemKind = s.ItemKind[..f.ItemCount];
            f.Rest = Join(FieldNames.Where(n => !InColumns(n, false)).Select(n => f.Fields[n]));
            f.LeanRest = Join(FieldNames.Where(n => !InColumns(n, true)).Select(n => f.Fields[n]));
            return f;
        }

        // In the columns (d): bodies, projectile and item positions and kinds; item directions and previous positions are worked out
        // from the frame before and the belt. e also leaves out a projectile's start, target, direction and speed (known from its
        // first frame) and items' bridge flags (from the belt tile).
        static bool InColumns(string n, bool lean) =>
            n.StartsWith("Enemies.") || n.StartsWith("Units.") || n == "ProjX" || n == "ProjY" || n == "ProjKind" || n == "ItemX" || n == "ItemY" || n == "ItemKind"
            || n == "ItemPrevX" || n == "ItemPrevY" || n == "ItemDirX" || n == "ItemDirY"
            || (lean && (n.StartsWith("Proj") || n == "ItemBridge"));

        public struct Body { public int Slot, Gen, Kind; public float X, Y, Hp01, Facing; public byte State, Effects; }
        static Body[] Bodies(Movers m)
        {
            var list = new List<Body>();
            for (int i = 0; i < m.High; i++)
                if (m.Alive[i]) list.Add(new Body { Slot = i, Gen = m.Generation[i], Kind = m.Kind[i], X = m.X[i], Y = m.Y[i], Hp01 = m.Hp01[i], Facing = m.Facing[i], State = m.State[i], Effects = m.Effects[i] });
            return list.ToArray();
        }
    }

    // ---------- d: the columns of one frame, appended to the chunk's column streams ----------
    static void Columns(Dictionary<string, MemoryStream> cols, Frame f, Frame before)
    {
        BinaryWriter C(string name) { if (!cols.TryGetValue(name, out var ms)) cols[name] = ms = new MemoryStream(); return new BinaryWriter(ms, System.Text.Encoding.UTF8, true); }
        Bodies(C, "enemy", f.Enemies, before?.Enemies);
        Bodies(C, "unit", f.Units, before?.Units);
        Points(C, "proj", f.ProjX, f.ProjY, f.ProjKind, before?.ProjX, before?.ProjY);
        Points(C, "item", f.ItemX, f.ItemY, f.ItemKind, before?.ItemX, before?.ItemY);
    }

    // Entity then frame: each body (slot and generation) once, then its whole life in the chunk: the frame it first shows, how many
    // frames, x and y in centimetres as the difference from its own frame before, then its states, hp and facing, each a run.
    static byte[] EntityMajor(List<(Frame.Body[] enemies, Frame.Body[] units)> chunk)
    {
        var ms = new MemoryStream(); var w = new BinaryWriter(ms);
        foreach (var which in new[] { 0, 1 })
        {
            var lives = new SortedDictionary<long, List<(int frame, Frame.Body b)>>();
            for (int i = 0; i < chunk.Count; i++)
                foreach (var b in which == 0 ? chunk[i].enemies : chunk[i].units)
                {
                    long key = ((long)b.Slot << 32) | (uint)b.Gen;
                    if (!lives.TryGetValue(key, out var l)) lives[key] = l = new List<(int, Frame.Body)>();
                    l.Add((i, b));
                }
            w.Write(lives.Count);
            foreach (var l in lives.Values)
            {
                var first = l[0];
                w.Write((short)first.b.Slot); w.Write(first.b.Gen); w.Write((short)first.b.Kind); w.Write((short)first.frame); w.Write((short)l.Count);
                short px = 0, py = 0;
                foreach (var (_, b) in l) { short x = Cm(b.X), y = Cm(b.Y); w.Write((short)(x - px)); px = x; }
                foreach (var (_, b) in l) { short y = Cm(b.Y); w.Write((short)(y - py)); py = y; }
                foreach (var (_, b) in l) w.Write(b.State);
                foreach (var (_, b) in l) w.Write((byte)Math.Round(b.Hp01 * 255f));
                foreach (var (_, b) in l) w.Write((byte)((int)Math.Round(b.Facing / 360f * 256f) & 255));
                foreach (var (_, b) in l) w.Write(b.Effects);
            }
        }
        w.Flush();
        return ms.ToArray();
    }

    // The film as plain CSV tables: a row per body per frame (enemies, units), per frame for the hero, per projectile and belt item
    // per frame, per event, and the whole list of buildings and walls each time it changes.
    sealed class Tables : IDisposable
    {
        public readonly string Dir;
        readonly StreamWriter enemies, units, hero, projectiles, items, events, structures;
        int buildingVersion = int.MinValue, wallVersion = int.MinValue;
        static string F(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        public Tables(string dir)
        {
            Dir = dir; Directory.CreateDirectory(dir);
            StreamWriter W(string name, string head) { var w = new StreamWriter(Path.Combine(dir, name + ".csv")); w.WriteLine(head); return w; }
            enemies = W("enemies", "tick,kind,id,x,y,hp,state,facing,effects");
            units = W("units", "tick,kind,id,x,y,hp,state,facing,effects");
            hero = W("hero", "tick,x,y,hp,state,facing,weapon");
            projectiles = W("projectiles", "tick,kind,index,x,y");
            items = W("belt_items", "tick,kind,index,x,y");
            events = W("events", "tick,type,id,kind,other,amount,x,y");
            structures = W("structures", "tick,thing,id,kind,x,y,hp");
        }
        public void Write(int tick, RenderSnapshot s, Frame f, FilmEvent[] ev)
        {
            foreach (var b in f.Enemies) enemies.WriteLine($"{tick},{b.Kind},{((long)b.Slot << 16) | (uint)b.Gen},{F(b.X)},{F(b.Y)},{F(b.Hp01)},{b.State},{F(b.Facing)},{b.Effects}");
            foreach (var b in f.Units) units.WriteLine($"{tick},{b.Kind},{((long)b.Slot << 16) | (uint)b.Gen},{F(b.X)},{F(b.Y)},{F(b.Hp01)},{b.State},{F(b.Facing)},{b.Effects}");
            hero.WriteLine($"{tick},{F(s.HeroX)},{F(s.HeroY)},{F(s.HeroHp01)},{s.HeroState},{F(s.HeroFacing)},{s.HeroWeapon}");
            for (int i = 0; i < f.ProjCount; i++) projectiles.WriteLine($"{tick},{f.ProjKind[i]},{i},{F(f.ProjX[i])},{F(f.ProjY[i])}");
            for (int i = 0; i < f.ItemCount; i++) items.WriteLine($"{tick},{f.ItemKind[i]},{i},{F(f.ItemX[i])},{F(f.ItemY[i])}");
            foreach (var e in ev ?? new FilmEvent[0]) events.WriteLine($"{tick},{e.Type},{e.Id},{e.Kind},{e.Other},{F(e.Amount)},{F(e.X)},{F(e.Y)}");
            if (s.BuildingVersion != buildingVersion)
            {
                buildingVersion = s.BuildingVersion;
                for (int i = 0; i < s.BuildingCount; i++) structures.WriteLine($"{tick},building,{s.BuildingId[i]},{s.BuildingKind[i]},{F(s.BuildingX[i])},{F(s.BuildingY[i])},{F(s.BuildingHp01[i])}");
            }
            if (s.WallVersion != wallVersion)
            {
                wallVersion = s.WallVersion;
                for (int i = 0; i < s.WallCount; i++) structures.WriteLine($"{tick},wall,{s.WallId[i]},{s.WallKind[i]},{F((s.WallFromX[i] + s.WallToX[i]) / 2)},{F((s.WallFromY[i] + s.WallToY[i]) / 2)},{F(s.WallHp01[i])}");
            }
        }
        public void Dispose() { foreach (var w in new[] { enemies, units, hero, projectiles, items, events, structures }) w.Dispose(); }
    }

    static short Cm(float v) => (short)Math.Clamp(Math.Round(v * 100f), short.MinValue, short.MaxValue);

    // Live bodies in slot order: the slot gaps, then x and y in centimetres as the difference from the same body (slot and
    // generation) in the frame before, then state, hp, facing and effects, each its own column; generation and kind on a new body.
    static void Bodies(Func<string, BinaryWriter> C, string p, Frame.Body[] now, Frame.Body[] before)
    {
        var old = new Dictionary<int, Frame.Body>();
        if (before != null) foreach (var b in before) old[b.Slot] = b;
        int lastSlot = -1;
        C(p + ".count").Write((short)now.Length);
        foreach (var b in now)
        {
            C(p + ".slot").Write((short)(b.Slot - lastSlot)); lastSlot = b.Slot;
            bool same = old.TryGetValue(b.Slot, out var o) && o.Gen == b.Gen;
            C(p + ".x").Write((short)(Cm(b.X) - (same ? Cm(o.X) : 0)));
            C(p + ".y").Write((short)(Cm(b.Y) - (same ? Cm(o.Y) : 0)));
            C(p + ".state").Write(b.State);
            C(p + ".hp").Write((byte)Math.Round(b.Hp01 * 255f));
            C(p + ".facing").Write((byte)((int)Math.Round(b.Facing / 360f * 256f) & 255));
            C(p + ".effects").Write(b.Effects);
            if (!same) { C(p + ".gen").Write(b.Gen); C(p + ".kind").Write((short)b.Kind); }
        }
    }

    static void Points(Func<string, BinaryWriter> C, string p, float[] x, float[] y, int[] kind, float[] bx, float[] by)
    {
        C(p + ".count").Write((short)x.Length);
        for (int i = 0; i < x.Length; i++)
        {
            bool same = bx != null && i < bx.Length;
            C(p + ".x").Write((short)(Cm(x[i]) - (same ? Cm(bx[i]) : 0)));
            C(p + ".y").Write((short)(Cm(y[i]) - (same ? Cm(by[i]) : 0)));
            C(p + ".kind").Write((byte)kind[i]);
        }
    }

    // ---------- bytes ----------
    static byte[] Xor(byte[] now, byte[] before)
    {
        var o = new byte[now.Length];
        int n = Math.Min(now.Length, before.Length);
        for (int i = 0; i < n; i++) o[i] = (byte)(now[i] ^ before[i]);
        for (int i = n; i < now.Length; i++) o[i] = now[i];
        return o;
    }

    // The film's own delta: the runs of bytes that changed, as their XOR with the frame before (FilmImage.WriteDelta), so only
    // what changed goes through the compressors. A frame of another length is written whole.
    static byte[] Runs(byte[] now, byte[] before)
    {
        if (now.Length != before.Length) return now;
        var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, true)) FilmImage.WriteDelta(w, before, now);
        return ms.ToArray();
    }

    static byte[] Join(IEnumerable<byte[]> parts) { var ms = new MemoryStream(); foreach (var p in parts) ms.Write(p, 0, p.Length); return ms.ToArray(); }
    static byte[] Inflate(byte[] b) { var o = new MemoryStream(); using (var z = new DeflateStream(new MemoryStream(b), CompressionMode.Decompress)) z.CopyTo(o); return o.ToArray(); }
    static byte[] Unbrotli(byte[] b) { var o = new MemoryStream(); using (var z = new BrotliStream(new MemoryStream(b), CompressionMode.Decompress)) z.CopyTo(o); return o.ToArray(); }

    static double Time(byte[] packed, Func<byte[], byte[]> unpack)
    {
        if (packed == null) return 0;
        unpack(packed);
        var c = Stopwatch.StartNew(); for (int i = 0; i < 5; i++) unpack(packed); return c.Elapsed.TotalMilliseconds / 5;
    }

    // zstd through its command line (no zstd library offline): the time includes starting the program, about a few ms.
    static double TimeZstd(byte[] packed)
    {
        if (packed == null) return 0;
        string z = Path.Combine(Tmp, "t.zst"); File.WriteAllBytes(z, packed);
        var c = Stopwatch.StartNew(); Run("zstd", $"-d -q -f -o \"{z}.out\" \"{z}\""); return c.Elapsed.TotalMilliseconds;
    }

    static void Run(string exe, string args)
    {
        var p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, RedirectStandardError = true });
        p.WaitForExit();
        if (p.ExitCode != 0) throw new Exception(exe + " failed: " + p.StandardError.ReadToEnd());
    }

    // Today's film: a jump into a chunk not yet loaded, on a fresh reader (inflate the chunk, roll its frames forward to the tick).
    static double TimeFilmJump(string path, int tick)
    {
        using var r = new FilmReader(path);
        var s = new RenderSnapshot(CapsOf(r));
        var c = Stopwatch.StartNew(); r.Frame(tick, s, out _); return c.Elapsed.TotalMilliseconds;
    }
}
