using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;

namespace Hollowtide.View
{
    // 13 Nov, the film (Yassine: "record the best and worst games and let me replay them"): a game as what the screen read, frame by frame, so the
    // app plays it like a film, at any speed, jumping anywhere, with no simulation and no drift between runtimes.
    //
    // A frame is the whole RenderSnapshot written field by field by one reflection walk (FilmImage), the same walk reading it back, so nothing is
    // left out by hand. Every 600 ticks a full image (a keyframe); between them, only the byte runs that changed since the frame before. Each
    // 600-tick chunk is deflated on its own, and an index at the end of the file points at every chunk, so a jump reads one chunk.
    //
    // File: "HTFILM" magic, format version, shape hash (RenderSnapshot's and MapView's field lists: an app with another snapshot says so), the
    // meta JSON (personality, map, seed, result, why, marks...), the content files and the map file as text, the MapView image; then the chunks;
    // then the index and its offset. A chunk: [frame count] then per frame [tick][event count][events][0: full image | 1: delta][bytes].
    //
    // Thread safety: a writer, a reader and an image builder belong to one game; the type caches are shared and locked.

    /// <summary>The byte image of an object graph (RenderSnapshot, MapView), written and read back by one reflection walk.</summary>
    public static class FilmImage
    {
        static readonly Dictionary<Type, FieldInfo[]> fieldCache = new Dictionary<Type, FieldInfo[]>();

        /// <summary>The instance fields of a type in declaration order (metadata token order), base classes first. Static and delegate fields are left out.</summary>
        static FieldInfo[] Fields(Type t)
        {
            lock (fieldCache)
            {
                if (fieldCache.TryGetValue(t, out var f)) return f;
                var list = new List<FieldInfo>();
                for (var b = t; b != null && b != typeof(object) && b != typeof(ValueType); b = b.BaseType)
                {
                    var own = b.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                    Array.Sort(own, (x, y) => x.MetadataToken.CompareTo(y.MetadataToken));
                    var keep = new List<FieldInfo>();
                    foreach (var fi in own) if (!typeof(Delegate).IsAssignableFrom(fi.FieldType)) keep.Add(fi);
                    list.InsertRange(0, keep);
                }
                f = list.ToArray();
                fieldCache[t] = f;
                return f;
            }
        }

        static bool IsList(Type t) => t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>);
        static bool IsDictionary(Type t) => t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Dictionary<,>);

        /// <summary>A hash of a type's shape: its fields' names and types, all the way down. Two builds with the same snapshot get the same hash.</summary>
        public static ulong ShapeHash(Type root)
        {
            ulong h = 14695981039346656037UL;
            var seen = new HashSet<Type>();
            void Mix(string s) { foreach (char c in s) { h ^= c; h *= 1099511628211UL; } h ^= 0xff; h *= 1099511628211UL; }
            void Walk(Type t)
            {
                Mix(t.Name);
                if (t.IsPrimitive || t.IsEnum || t == typeof(string) || !seen.Add(t)) return;
                if (t.IsArray) { Walk(t.GetElementType()); return; }
                if (IsList(t)) { Walk(t.GetGenericArguments()[0]); return; }
                if (IsDictionary(t)) { Walk(t.GetGenericArguments()[0]); Walk(t.GetGenericArguments()[1]); return; }
                if (t.IsInterface || t.IsAbstract) throw new InvalidOperationException("a film cannot walk an interface or abstract field type: " + t.FullName + " (give the field its concrete type)");
                foreach (var f in Fields(t)) { Mix(f.Name); Walk(f.FieldType); }
            }
            Walk(root);
            return h;
        }

        // ----- writing -----

        public static void Write(BinaryWriter w, object o, Type t)
        {
            if (t.IsPrimitive) { WritePrimitive(w, o, t); return; }
            if (t.IsEnum) { WritePrimitive(w, Convert.ChangeType(o, Enum.GetUnderlyingType(t)), Enum.GetUnderlyingType(t)); return; }
            if (t == typeof(string)) { var s = (string)o; if (s == null) w.Write(-1); else { var b = Encoding.UTF8.GetBytes(s); w.Write(b.Length); w.Write(b); } return; }
            if (!t.IsValueType)
            {
                if (o == null) { w.Write((byte)0); return; }
                w.Write((byte)1);
            }
            if (t.IsArray)
            {
                var a = (Array)o;
                var et = t.GetElementType();
                w.Write(a.Length);
                if (et.IsPrimitive)
                {
                    int bytes = Buffer.ByteLength(a);                                              // primitive element types only: Unity refuses the rest
                    var buf = new byte[bytes];
                    Buffer.BlockCopy(a, 0, buf, 0, bytes);
                    w.Write(buf);
                }
                else for (int i = 0; i < a.Length; i++) Write(w, a.GetValue(i), et);
                return;
            }
            if (IsList(t))
            {
                var l = (IList)o;
                var et = t.GetGenericArguments()[0];
                w.Write(l.Count);
                for (int i = 0; i < l.Count; i++) Write(w, l[i], et);
                return;
            }
            if (IsDictionary(t))
            {
                var d = (IDictionary)o;
                var kt = t.GetGenericArguments()[0]; var vt = t.GetGenericArguments()[1];
                w.Write(d.Count);
                foreach (DictionaryEntry e in d) { Write(w, e.Key, kt); Write(w, e.Value, vt); }   // in its own order: the same fills give the same order
                return;
            }
            foreach (var f in Fields(t)) Write(w, f.GetValue(o), f.FieldType);
        }

        static void WritePrimitive(BinaryWriter w, object v, Type t)
        {
            switch (Type.GetTypeCode(t))
            {
                case TypeCode.Boolean: w.Write((bool)v); break;
                case TypeCode.Char: w.Write((char)v); break;
                case TypeCode.SByte: w.Write((sbyte)v); break;
                case TypeCode.Byte: w.Write((byte)v); break;
                case TypeCode.Int16: w.Write((short)v); break;
                case TypeCode.UInt16: w.Write((ushort)v); break;
                case TypeCode.Int32: w.Write((int)v); break;
                case TypeCode.UInt32: w.Write((uint)v); break;
                case TypeCode.Int64: w.Write((long)v); break;
                case TypeCode.UInt64: w.Write((ulong)v); break;
                case TypeCode.Single: w.Write((float)v); break;
                case TypeCode.Double: w.Write((double)v); break;
                default: throw new InvalidOperationException("a film holds an odd number type: " + t.FullName);
            }
        }

        // ----- reading -----

        /// <summary>Reads a value of type t; "into" is the object already there (arrays, lists and objects are filled in place when they fit).</summary>
        public static object Read(BinaryReader r, Type t, object into)
        {
            if (t.IsPrimitive) return ReadPrimitive(r, t);
            if (t.IsEnum) return Enum.ToObject(t, ReadPrimitive(r, Enum.GetUnderlyingType(t)));
            if (t == typeof(string)) { int n = r.ReadInt32(); return n < 0 ? null : Encoding.UTF8.GetString(r.ReadBytes(n)); }
            if (!t.IsValueType && r.ReadByte() == 0) return null;
            if (t.IsArray)
            {
                int n = r.ReadInt32();
                var et = t.GetElementType();
                var a = into is Array have && have.Length == n ? have : Array.CreateInstance(et, n);
                if (et.IsPrimitive)
                {
                    int bytes = Buffer.ByteLength(a);
                    var buf = r.ReadBytes(bytes);
                    if (buf.Length != bytes) throw new EndOfStreamException();
                    Buffer.BlockCopy(buf, 0, a, 0, bytes);
                }
                else for (int i = 0; i < n; i++) a.SetValue(Read(r, et, a.GetValue(i)), i);
                return a;
            }
            if (IsList(t))
            {
                int n = r.ReadInt32();
                var et = t.GetGenericArguments()[0];
                var l = (IList)(into ?? Activator.CreateInstance(t));
                var old = new List<object>();
                foreach (var x in l) old.Add(x);
                l.Clear();
                for (int i = 0; i < n; i++) l.Add(Read(r, et, i < old.Count ? old[i] : null));
                return l;
            }
            if (IsDictionary(t))
            {
                int n = r.ReadInt32();
                var kt = t.GetGenericArguments()[0]; var vt = t.GetGenericArguments()[1];
                var d = (IDictionary)(into ?? Activator.CreateInstance(t));
                d.Clear();
                for (int i = 0; i < n; i++) { var k = Read(r, kt, null); d[k] = Read(r, vt, null); }
                return d;
            }
            object o = into ?? (t.IsValueType ? Activator.CreateInstance(t) : System.Runtime.Serialization.FormatterServices.GetUninitializedObject(t));
            foreach (var f in Fields(t)) f.SetValue(o, Read(r, f.FieldType, f.GetValue(o)));
            return o;
        }

        static object ReadPrimitive(BinaryReader r, Type t)
        {
            switch (Type.GetTypeCode(t))
            {
                case TypeCode.Boolean: return r.ReadBoolean();
                case TypeCode.Char: return r.ReadChar();
                case TypeCode.SByte: return r.ReadSByte();
                case TypeCode.Byte: return r.ReadByte();
                case TypeCode.Int16: return r.ReadInt16();
                case TypeCode.UInt16: return r.ReadUInt16();
                case TypeCode.Int32: return r.ReadInt32();
                case TypeCode.UInt32: return r.ReadUInt32();
                case TypeCode.Int64: return r.ReadInt64();
                case TypeCode.UInt64: return r.ReadUInt64();
                case TypeCode.Single: return r.ReadSingle();
                case TypeCode.Double: return r.ReadDouble();
                default: throw new InvalidOperationException("a film holds an odd number type: " + t.FullName);
            }
        }

        /// <summary>The image of an object as bytes.</summary>
        public static byte[] Bytes(object o)
        {
            var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms, Encoding.UTF8, true)) Write(w, o, o.GetType());
            return ms.ToArray();
        }

        /// <summary>Reads an image back into an object of its type (filled in place).</summary>
        public static void Into(byte[] image, object o)
        {
            using (var r = new BinaryReader(new MemoryStream(image))) Read(r, o.GetType(), o);
        }

        // ----- deltas -----

        /// <summary>The runs of bytes that differ between two images of the same length: [gap from the last run's end][length][the bytes XOR the old ones], ending with a gap of -1.</summary>
        public static void WriteDelta(BinaryWriter w, byte[] before, byte[] now)
        {
            int pos = 0, last = 0;
            while (pos < now.Length)
            {
                if (now[pos] == before[pos]) { pos++; continue; }
                int start = pos;
                while (pos < now.Length && (now[pos] != before[pos] || (pos + 8 < now.Length && Differs(before, now, pos + 1, 8)))) pos++;
                w.Write(start - last);
                w.Write(pos - start);
                // The XOR with the frame before, not the new bytes: a position that moved a little keeps its high bytes, so the run is mostly
                // zeros and deflates far smaller (film format 2).
                for (int i = start; i < pos; i++) w.Write((byte)(now[i] ^ before[i]));
                last = pos;
            }
            w.Write(-1);
        }

        static bool Differs(byte[] a, byte[] b, int from, int n)
        {
            for (int i = from; i < from + n; i++) if (a[i] != b[i]) return true;
            return false;
        }

        /// <summary>Applies a delta to an image in place.</summary>
        public static void ApplyDelta(BinaryReader r, byte[] image)
        {
            int pos = 0;
            for (int gap = r.ReadInt32(); gap >= 0; gap = r.ReadInt32())
            {
                pos += gap;
                int len = r.ReadInt32();
                for (int i = 0; i < len; i++) image[pos + i] ^= r.ReadByte();
                pos += len;
            }
        }
    }

    /// <summary>One thing that happened in a film frame: the sim's event fields.</summary>
    public struct FilmEvent { public int Type, Id, Kind, Other; public float Amount, X, Y; }

    /// <summary>Writes one game's film. Call Events after every tick, Frame every second tick (and at the last), Close at the end.</summary>
    public sealed class FilmWriter : IDisposable
    {
        public const string Magic = "HTFILM";
        public const int Version = 2;
        public const int TicksPerChunk = 600;

        readonly Stream file;
        readonly BinaryWriter fw;
        readonly List<(int fromTick, int toTick, long offset, long length)> index = new List<(int, int, long, long)>();
        readonly List<FilmEvent> pending = new List<FilmEvent>();
        MemoryStream chunk;
        BinaryWriter cw;
        int chunkFrames, chunkFrom = -1, lastTick;
        byte[] last;

        /// <summary>Starts a film: the meta JSON, the content and map files as text (name, text), and the map's image.</summary>
        public FilmWriter(string path, string metaJson, IEnumerable<(string name, string text)> files, Hollowtide.Bridge.MapView map)
        {
            file = File.Create(path);
            fw = new BinaryWriter(file, Encoding.UTF8, true);
            fw.Write(Magic);
            fw.Write(Version);
            fw.Write(FilmImage.ShapeHash(typeof(Hollowtide.Bridge.RenderSnapshot)) ^ FilmImage.ShapeHash(typeof(Hollowtide.Bridge.MapView)));
            fw.Write(metaJson ?? "{}");
            var list = new List<(string, string)>(files ?? new (string, string)[0]);
            fw.Write(list.Count);
            foreach (var (name, text) in list) { fw.Write(name); fw.Write(text ?? ""); }
            var mapImage = map == null ? new byte[0] : FilmImage.Bytes(map);
            fw.Write(mapImage.Length);
            fw.Write(mapImage);
        }

        /// <summary>A tick's events, kept for the next frame.</summary>
        public void Events(ReadOnlySpan<Hollowtide.Core.SimEvent> events)
        {
            foreach (var e in events) pending.Add(new FilmEvent { Type = e.Type, Id = e.Id, Kind = e.Kind, Other = e.Other, Amount = e.Amount, X = e.Pos.x, Y = e.Pos.y });
        }

        /// <summary>A frame: the snapshot as filled after this tick, and the events since the last frame.</summary>
        public void Frame(int tick, Hollowtide.Bridge.RenderSnapshot s)
        {
            if (chunk != null && tick - chunkFrom >= TicksPerChunk) FlushChunk();
            if (chunk == null) { chunk = new MemoryStream(); cw = new BinaryWriter(chunk, Encoding.UTF8, true); chunkFrames = 0; chunkFrom = tick; last = null; }
            var image = FilmImage.Bytes(s);
            cw.Write(tick);
            cw.Write(pending.Count);
            foreach (var e in pending) { cw.Write(e.Type); cw.Write(e.Id); cw.Write(e.Kind); cw.Write(e.Other); cw.Write(e.Amount); cw.Write(e.X); cw.Write(e.Y); }
            pending.Clear();
            if (last == null || last.Length != image.Length) { cw.Write((byte)0); cw.Write(image.Length); cw.Write(image); }   // a keyframe, or the image changed size
            else { cw.Write((byte)1); FilmImage.WriteDelta(cw, last, image); }
            last = image;
            chunkFrames++;
            lastTick = tick;
        }

        void FlushChunk()
        {
            if (chunk == null) return;
            cw.Flush();
            long at = file.Position;
            var head = new BinaryWriter(file, Encoding.UTF8, true);
            head.Write(chunkFrames);
            head.Flush();
            using (var z = new DeflateStream(file, CompressionLevel.Optimal, true)) chunk.WriteTo(z);
            index.Add((chunkFrom, lastTick, at, file.Position - at));
            cw.Dispose(); chunk.Dispose(); chunk = null; cw = null;
        }

        public void Dispose()
        {
            if (file == null || !file.CanWrite) return;
            FlushChunk();
            long at = file.Position;
            fw.Write(index.Count);
            foreach (var (from, to, offset, length) in index) { fw.Write(from); fw.Write(to); fw.Write(offset); fw.Write(length); }
            fw.Write(at);
            fw.Write(Magic);
            fw.Flush();
            file.Dispose();
        }
    }

    /// <summary>Reads a film: its header, then frames by tick (a jump reads one chunk), each filled into the caller's RenderSnapshot.</summary>
    public sealed class FilmReader : IDisposable
    {
        readonly Stream file;
        readonly BinaryReader fr;
        readonly List<(int fromTick, int toTick, long offset, long length)> index = new List<(int, int, long, long)>();
        public readonly string MetaJson;
        public readonly List<(string name, string text)> Files = new List<(string, string)>();
        readonly byte[] mapImage;
        // The chunk in hand: its bytes inflated, each frame's tick and where it starts, and one image rolled forward to frame "at".
        int chunkAt = -1, at = -1;
        byte[] chunkBytes;
        readonly List<(int tick, int offset)> frames = new List<(int, int)>();
        byte[] image;
        FilmEvent[] atEvents = new FilmEvent[0];

        public FilmReader(string path)
        {
            file = File.OpenRead(path);
            fr = new BinaryReader(file, Encoding.UTF8, true);
            if (fr.ReadString() != FilmWriter.Magic) throw new InvalidDataException("not a film");
            if (fr.ReadInt32() != FilmWriter.Version) throw new InvalidDataException("a film of another format version");
            ulong shape = fr.ReadUInt64();
            if (shape != (FilmImage.ShapeHash(typeof(Hollowtide.Bridge.RenderSnapshot)) ^ FilmImage.ShapeHash(typeof(Hollowtide.Bridge.MapView))))
                throw new InvalidDataException("a film made for another RenderSnapshot: record it again with this build");
            MetaJson = fr.ReadString();
            int n = fr.ReadInt32();
            for (int i = 0; i < n; i++) Files.Add((fr.ReadString(), fr.ReadString()));
            mapImage = fr.ReadBytes(fr.ReadInt32());
            file.Seek(-(8 + 1 + FilmWriter.Magic.Length), SeekOrigin.End);
            long indexAt = fr.ReadInt64();
            file.Seek(indexAt, SeekOrigin.Begin);
            int chunks = fr.ReadInt32();
            for (int i = 0; i < chunks; i++) index.Add((fr.ReadInt32(), fr.ReadInt32(), fr.ReadInt64(), fr.ReadInt64()));
        }

        /// <summary>The first and last tick filmed.</summary>
        public int FirstTick => index.Count == 0 ? 0 : index[0].fromTick;
        public int LastTick => index.Count == 0 ? 0 : index[index.Count - 1].toTick;

        /// <summary>Fills a MapView with the film's map.</summary>
        public void Map(Hollowtide.Bridge.MapView into) { if (mapImage.Length > 0) FilmImage.Into(mapImage, into); }

        /// <summary>The frame at this tick or the last one before it: fills the snapshot and returns that frame's tick and events.</summary>
        public int Frame(int tick, Hollowtide.Bridge.RenderSnapshot into, out FilmEvent[] events)
        {
            int c = index.Count - 1;
            while (c > 0 && index[c].fromTick > tick) c--;
            if (c != chunkAt) LoadChunk(c);
            int f = frames.Count - 1;
            while (f > 0 && frames[f].tick > tick) f--;
            if (f < at) at = -1;                                                                  // back within the chunk: from its keyframe again
            using (var r = new BinaryReader(new MemoryStream(chunkBytes)))
                for (int i = at + 1; i <= f; i++)
                {
                    r.BaseStream.Position = frames[i].offset;
                    r.ReadInt32();
                    var ev = new FilmEvent[r.ReadInt32()];
                    for (int k = 0; k < ev.Length; k++) ev[k] = new FilmEvent { Type = r.ReadInt32(), Id = r.ReadInt32(), Kind = r.ReadInt32(), Other = r.ReadInt32(), Amount = r.ReadSingle(), X = r.ReadSingle(), Y = r.ReadSingle() };
                    if (r.ReadByte() == 0) image = r.ReadBytes(r.ReadInt32());
                    else FilmImage.ApplyDelta(r, image);
                    atEvents = ev;
                }
            at = f;
            FilmImage.Into(image, into);
            events = atEvents;
            return frames[f].tick;
        }

        /// <summary>Inflates one chunk and notes where each frame starts (the images are rebuilt as the frames are asked for).</summary>
        void LoadChunk(int c)
        {
            frames.Clear();
            chunkAt = c; at = -1;
            file.Seek(index[c].offset, SeekOrigin.Begin);
            int count = fr.ReadInt32();
            var ms = new MemoryStream();
            using (var z = new DeflateStream(file, CompressionMode.Decompress, true)) z.CopyTo(ms);
            chunkBytes = ms.ToArray();
            using (var r = new BinaryReader(new MemoryStream(chunkBytes)))
                for (int i = 0; i < count; i++)
                {
                    int offset = (int)r.BaseStream.Position;
                    int tick = r.ReadInt32();
                    // (a length is read before it moves the position: "Position += ReadInt32()" would take the position from before the read)
                    int events = r.ReadInt32();
                    r.BaseStream.Position += events * 28L;                                            // events: 4 ints and 3 floats each
                    if (r.BaseStream.Position >= chunkBytes.Length) throw new InvalidDataException($"film chunk {c} cut short: frame {i} of {count}, tick {tick}, {chunkBytes.Length} bytes inflated");
                    if (r.ReadByte() == 0) { int len = r.ReadInt32(); r.BaseStream.Position += len; }
                    else SkipDelta(r);
                    frames.Add((tick, offset));
                }
        }

        static void SkipDelta(BinaryReader r)
        {
            for (int gap = r.ReadInt32(); gap >= 0; gap = r.ReadInt32()) { int len = r.ReadInt32(); r.BaseStream.Position += len; }
        }

        public void Dispose() => file.Dispose();
    }
}
