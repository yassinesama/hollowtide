using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;

namespace Hollowtide.Game
{
    /// <summary>A saved game state that this build cannot load: from an older build, other content, or damaged. Start from the command log instead.</summary>
    public sealed class SnapshotRefused : Exception
    {
        public SnapshotRefused(string why) : base("old_save: " + why) { }
    }

    /// <summary>
    /// An exact copy of a running game's memory as bytes (11 Nov 2026, Continue in an instant instead of replaying every tick).
    ///
    /// Every field of every object the root reaches is written as it is, private ones too, so nothing has to be listed by hand and a new field is
    /// saved the day it is added. What the game was built from (the content and the map) is not stored: the reader builds a fresh game from the same
    /// files and points those references at its own copies, matched by the order a fixed walk finds them in. Delegates are skipped; the owner wires
    /// them again after a read.
    ///
    /// A save from another build is refused, never loaded wrong: the type table carries each type's name and the shape of its fields (names and
    /// types), and a type that is gone or changed shape stops the read with SnapshotRefused before anything is touched. Sim.ResumeState also checks
    /// the hash, so a state that does not come back exactly is refused too.
    /// </summary>
    public static class Snapshot
    {
        /// <summary>
        /// 20 Nov: one plain number written as its bytes, for the save and the film (View/Film), which each had their own copy. A boxed enum
        /// is written as its underlying number. False for a type that is no plain number: the caller says why in its words.
        /// </summary>
        public static bool WriteNumber(BinaryWriter w, object v, Type t)
        {
            switch (Type.GetTypeCode(t))
            {
                case TypeCode.Boolean: w.Write(Convert.ToBoolean(v)); return true;
                case TypeCode.Char: w.Write(Convert.ToChar(v)); return true;
                case TypeCode.SByte: w.Write(Convert.ToSByte(v)); return true;
                case TypeCode.Byte: w.Write(Convert.ToByte(v)); return true;
                case TypeCode.Int16: w.Write(Convert.ToInt16(v)); return true;
                case TypeCode.UInt16: w.Write(Convert.ToUInt16(v)); return true;
                case TypeCode.Int32: w.Write(Convert.ToInt32(v)); return true;
                case TypeCode.UInt32: w.Write(Convert.ToUInt32(v)); return true;
                case TypeCode.Int64: w.Write(Convert.ToInt64(v)); return true;
                case TypeCode.UInt64: w.Write(Convert.ToUInt64(v)); return true;
                case TypeCode.Single: w.Write(Convert.ToSingle(v)); return true;
                case TypeCode.Double: w.Write(Convert.ToDouble(v)); return true;
                default: return false;
            }
        }

        /// <summary>The same number read back; false for a type that is no plain number.</summary>
        public static bool TryReadNumber(BinaryReader r, Type t, out object v)
        {
            switch (Type.GetTypeCode(t))
            {
                case TypeCode.Boolean: v = r.ReadBoolean(); return true;
                case TypeCode.Char: v = r.ReadChar(); return true;
                case TypeCode.SByte: v = r.ReadSByte(); return true;
                case TypeCode.Byte: v = r.ReadByte(); return true;
                case TypeCode.Int16: v = r.ReadInt16(); return true;
                case TypeCode.UInt16: v = r.ReadUInt16(); return true;
                case TypeCode.Int32: v = r.ReadInt32(); return true;
                case TypeCode.UInt32: v = r.ReadUInt32(); return true;
                case TypeCode.Int64: v = r.ReadInt64(); return true;
                case TypeCode.UInt64: v = r.ReadUInt64(); return true;
                case TypeCode.Single: v = r.ReadSingle(); return true;
                case TypeCode.Double: v = r.ReadDouble(); return true;
                default: v = 0; return false;
            }
        }

        const int Magic = 0x31535448;   // "HTS1"
        const int Format = 4;                                                     // 2 (12 Nov): the guided game in the header; 3 (13 Nov): portable type names; 4: collections by contents

        const byte TagNull = 0, TagRef = 1, TagExternal = 2, TagNew = 3, TagString = 4, TagBoxed = 5;

        static readonly Dictionary<Type, FieldInfo[]> fieldCache = new Dictionary<Type, FieldInfo[]>();
        static readonly Dictionary<Type, ulong> shapeCache = new Dictionary<Type, ulong>();

        /// <summary>The header a reader needs before it can build the fresh game to read into.</summary>
        public sealed class Header
        {
            public string Map;
            public ulong Seed;
            public int Ring;
            public bool Tutorial;
            /// <summary>The guided game (12 Nov, format 2).</summary>
            public int GuidedGame;
            public int Tick;
            public ulong Hash;
        }

        // ----- writing -----

        public static byte[] Write(object root, Header header, IEnumerable<object> externalRoots) => Write(root, header, externalRoots, -1);

        /// <param name="generation">Tests only (13 Nov evening, generations 15 Nov): the state as a build of that save generation wrote it (0: before
        /// any [SaveAdded] field); -1 is this build.</param>
        internal static byte[] Write(object root, Header header, IEnumerable<object> externalRoots, int generation)
        {
            var externals = Walk(externalRoots);
            bool asBefore = generation >= 0 && generation < TopGeneration;
            Func<Type, ulong> shapeOf = t => asBefore ? ShapeAt(t, generation) : Shape(t);
            var w = new Writer(externals.index, asBefore ? generation : -1);
            w.ids[root] = 0;
            w.WriteFields(root, root.GetType());

            var outStream = new MemoryStream();
            var o = new BinaryWriter(outStream);
            o.Write(Magic);
            o.Write(Format);
            o.Write(header.Map ?? "");
            o.Write(header.Seed);
            o.Write(header.Ring);
            o.Write(header.Tutorial);
            o.Write(header.GuidedGame);
            o.Write(header.Tick);
            o.Write(header.Hash);
            o.Write(PortableName(root.GetType()));
            o.Write(shapeOf(root.GetType()));
            o.Write(externals.list.Count);
            o.Write(asBefore ? externals.shapes[generation] : externals.shape);
            o.Write(w.types.Count);
            foreach (var t in w.types)
            {
                o.Write(PortableName(t));
                o.Write(shapeOf(t));
            }
            var body = Pack(w.stream.ToArray());                         // squeezed: most of a game is zeros and repeats (44 MB raw, 11 Nov)
            o.Write(body.Length);
            o.Write(body);
            return outStream.ToArray();
        }

        public static Header ReadHeader(byte[] data)
        {
            var r = new BinaryReader(new MemoryStream(data));
            try
            {
                if (r.ReadInt32() != Magic) throw new SnapshotRefused("not a game state");
                if (r.ReadInt32() != Format) throw new SnapshotRefused("an older save format");
                return new Header { Map = r.ReadString(), Seed = r.ReadUInt64(), Ring = r.ReadInt32(), Tutorial = r.ReadBoolean(), GuidedGame = r.ReadInt32(), Tick = r.ReadInt32(), Hash = r.ReadUInt64() };
            }
            catch (EndOfStreamException) { throw new SnapshotRefused("the save is cut short"); }
        }

        /// <summary>A reader of the state placed just past its header, once the header is found sound (ReadHeader refuses it otherwise).</summary>
        static BinaryReader PastHeader(byte[] data)
        {
            ReadHeader(data);
            var r = new BinaryReader(new MemoryStream(data));
            r.ReadInt32(); r.ReadInt32(); r.ReadString(); r.ReadUInt64(); r.ReadInt32(); r.ReadBoolean(); r.ReadInt32(); r.ReadInt32(); r.ReadUInt64();
            return r;
        }

        /// <summary>The type names in a state's type table, as written (for tests and tools).</summary>
        internal static List<string> TypeNames(byte[] data)
        {
            var r = PastHeader(data);
            var names = new List<string> { r.ReadString() };
            r.ReadUInt64(); r.ReadInt32(); r.ReadUInt64();
            int n = r.ReadInt32();
            for (int i = 0; i < n; i++) { names.Add(r.ReadString()); r.ReadUInt64(); }
            return names;
        }

        /// <summary>19 Nov night: the content check of ReadInto alone: null when the state's content count and shape match these roots, else the refusal text.</summary>
        public static string ContentRefusal(byte[] data, IEnumerable<object> externalRoots)
        {
            try
            {
                var r = PastHeader(data);
                r.ReadString(); r.ReadUInt64();   // the root's type and shape: read on load
                var externals = Walk(externalRoots, null);
                int savedCount = r.ReadInt32(); ulong savedShape = r.ReadUInt64();
                if (savedCount != externals.list.Count || (savedShape != externals.shape && Array.IndexOf(externals.shapes, savedShape) < 0))
                    return $"old_save: the content has changed since this save ({savedCount} content objects, shape {savedShape:x16}; this build {externals.list.Count}, {externals.shape:x16})";
                return null;
            }
            catch (EndOfStreamException) { return "old_save: the save is cut short"; }
            catch (SnapshotRefused e) { return e.Message; }
        }

        /// <summary>Reads a state written by Write into root, a fresh object of the same type built from the same content and map.</summary>
        public static void ReadInto(byte[] data, object root, IEnumerable<object> externalRoots, IEnumerable<object> savedExternalRoots = null)
        {
            BinaryReader r = null;
            try
            {
                r = PastHeader(data);
                if (r.ReadString() != PortableName(root.GetType())) throw new SnapshotRefused("the game has changed since this save");
                ulong rootShape = r.ReadUInt64();
                var olderTypes = new Dictionary<Type, int>();
                if (rootShape != Shape(root.GetType()))
                {
                    int g = GenerationOf(root.GetType(), rootShape);
                    if (g < 0) throw new SnapshotRefused("the game has changed since this save");
                    olderTypes[root.GetType()] = g;
                }
                var newKeys = savedExternalRoots != null ? new List<string>() : null;
                var externals = Walk(externalRoots, newKeys);
                int savedCount = r.ReadInt32(); ulong savedShape = r.ReadUInt64();
                var externalList = externals.list;
                if (savedExternalRoots != null)
                {
                    // 19 Nov (content's bench): the save's content is given; each of its objects is found in today's by its place. Today's may
                    // only have gained rows: an old row missing or moved refuses.
                    var oldKeys = new List<string>();
                    var old = Walk(savedExternalRoots, oldKeys);
                    if (savedCount != old.list.Count || (savedShape != old.shape && Array.IndexOf(old.shapes, savedShape) < 0))
                        throw new SnapshotRefused($"the content given as the save's is not ({savedCount} content objects saved, {old.list.Count} given)");
                    var byKey = new Dictionary<string, object>();
                    for (int i = 0; i < newKeys.Count; i++) if (!byKey.ContainsKey(newKeys[i])) byKey[newKeys[i]] = externals.list[i];
                    externalList = new List<object>(oldKeys.Count);
                    foreach (var k in oldKeys)
                    {
                        if (!byKey.TryGetValue(k, out var o)) throw new SnapshotRefused("the content lost or moved a row since this save: " + k);
                        externalList.Add(o);
                    }
                }
                else if (savedCount != externals.list.Count || (savedShape != externals.shape && Array.IndexOf(externals.shapes, savedShape) < 0))   // 14 Nov: content numbers added since ([SaveAdded]) keep old saves
                    throw new SnapshotRefused($"the content has changed since this save ({savedCount} content objects, shape {savedShape:x16}; this build {externals.list.Count}, {externals.shape:x16})");
                int nTypes = r.ReadInt32();
                var types = new Type[nTypes];
                for (int i = 0; i < nTypes; i++)
                {
                    string name = r.ReadString();
                    ulong shape = r.ReadUInt64();
                    var t = Resolve(name);
                    if (t == null) throw new SnapshotRefused("a part of the game is gone: " + name);
                    if (Shape(t) != shape)
                    {
                        // 13 Nov evening (his Continue refused after PlaceBelt gained PressedOn and ReleasedOn): saved before fields marked
                        // [SaveAdded] existed, it loads without them; any other change of shape still refuses. 15 Nov: by generation, so a save
                        // made between two added fields (his day 5 save, before leadWaited) loads with the fields it had.
                        int g = GenerationOf(t, shape);
                        if (g < 0) throw new SnapshotRefused("a part of the game changed shape: " + t.FullName);
                        olderTypes[t] = g;
                    }
                    types[i] = t;
                }
                int len = r.ReadInt32();
                var body = r.ReadBytes(len);
                if (body.Length != len) throw new SnapshotRefused("the save is cut short");
                var rd = new Reader(new BinaryReader(new MemoryStream(Unpack(body))), types, externalList);
                foreach (var ot in olderTypes) rd.older[ot.Key] = ot.Value;
                rd.objects.Add(root);
                rd.ReadFields(root, root.GetType(), root);   // the root is the fresh game itself: its fields are the templates of what replaces them
                foreach (var o in rd.objects) Rehash(o);
            }
            catch (EndOfStreamException) { throw new SnapshotRefused("the save is cut short"); }
            catch (InvalidDataException) { throw new SnapshotRefused("the save is damaged"); }
        }

        /// <summary>
        /// A key's hash code may differ from one run of the program to the next (a tuple's hash is seeded per process), so a table copied field by
        /// field into a new process would look in the wrong buckets. Every Dictionary and HashSet whose key is not a number, an enum or a string is
        /// emptied and filled again in its own order after a read, so its buckets are this process's.
        /// </summary>
        static void Rehash(object o)
        {
            var t = o.GetType();
            if (!t.IsGenericType) return;
            var def = t.GetGenericTypeDefinition();
            bool dict = def == typeof(Dictionary<,>), set = def == typeof(HashSet<>);
            if (!dict && !set) return;
            var key = t.GetGenericArguments()[0];
            if (key.IsPrimitive || key.IsEnum || key == typeof(string)) return;
            var items = new List<object>();
            foreach (var e in (System.Collections.IEnumerable)o) items.Add(e);
            t.GetMethod("Clear").Invoke(o, null);
            if (dict)
            {
                var d = (System.Collections.IDictionary)o;
                var kvType = typeof(KeyValuePair<,>).MakeGenericType(t.GetGenericArguments());
                var k = kvType.GetProperty("Key"); var v = kvType.GetProperty("Value");
                foreach (var e in items) d.Add(k.GetValue(e), v.GetValue(e));
            }
            else
            {
                var add = t.GetMethod("Add");
                foreach (var e in items) add.Invoke(o, new[] { e });
            }
        }

        static byte[] Pack(byte[] raw)
        {
            var o = new MemoryStream();
            using (var z = new System.IO.Compression.GZipStream(o, System.IO.Compression.CompressionLevel.Fastest, true)) z.Write(raw, 0, raw.Length);
            return o.ToArray();
        }

        static byte[] Unpack(byte[] packed)
        {
            var o = new MemoryStream();
            using (var z = new System.IO.Compression.GZipStream(new MemoryStream(packed), System.IO.Compression.CompressionMode.Decompress)) z.CopyTo(o);
            return o.ToArray();
        }

        // ----- the shape of a type, for the version stamp -----

        static readonly Dictionary<Type, FieldInfo[]> savedFieldCache = new Dictionary<Type, FieldInfo[]>();

        /// <summary>The fields a save of this build writes: every field but delegates and [SaveRemoved] ones.</summary>
        static FieldInfo[] Fields(Type t)
        {
            lock (savedFieldCache)
            {
                if (savedFieldCache.TryGetValue(t, out var f)) return f;
                var list = new List<FieldInfo>();
                foreach (var fi in AllFields(t)) if (fi.GetCustomAttribute<Hollowtide.Core.SaveRemovedAttribute>() == null) list.Add(fi);
                f = list.ToArray();
                savedFieldCache[t] = f;
                return f;
            }
        }

        static readonly Dictionary<Type, FieldInfo[]> notSavedCache = new Dictionary<Type, FieldInfo[]>();

        /// <summary>The [NotSaved] fields of a type and its bases, delegates excepted (they are wired again after a load, never shared with the old object).</summary>
        static FieldInfo[] NotSavedFields(Type t)
        {
            lock (notSavedCache)
            {
                if (notSavedCache.TryGetValue(t, out var f)) return f;
                var list = new List<FieldInfo>();
                for (var b = t; b != null && b != typeof(object) && b != typeof(ValueType); b = b.BaseType)
                    foreach (var fi in b.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                        if (!typeof(Delegate).IsAssignableFrom(fi.FieldType) && fi.GetCustomAttribute<Hollowtide.Core.NotSavedAttribute>() != null) list.Add(fi);
                f = list.ToArray();
                notSavedCache[t] = f;
                return f;
            }
        }

        /// <summary>Every field but delegates, removed ones included, base type first... in name order per type.</summary>
        static FieldInfo[] AllFields(Type t)
        {
            lock (fieldCache)
            {
                if (fieldCache.TryGetValue(t, out var f)) return f;
                var all = new List<FieldInfo>();
                for (var b = t; b != null && b != typeof(object) && b != typeof(ValueType); b = b.BaseType)
                {
                    var own = b.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                    Array.Sort(own, (x, y) => string.CompareOrdinal(x.Name, y.Name));
                    foreach (var fi in own) if (!typeof(Delegate).IsAssignableFrom(fi.FieldType) && fi.GetCustomAttribute<Hollowtide.Core.NotSavedAttribute>() == null) all.Add(fi);
                }
                f = all.ToArray();
                fieldCache[t] = f;
                return f;
            }
        }

        /// <summary>
        /// 13 Nov (a state must load on the app's runtime and on .NET alike): a type's name with no assembly in it, generic arguments and arrays
        /// spelled out the same way: "System.Collections.Generic.List`1[Hollowtide.Core.Vec2]", "System.Int32[]". Assembly-qualified names differ
        /// between runtimes (mscorlib against System.Private.CoreLib, Version=0.0.0.0 against 1.0.0.0), which refused every state across them.
        /// </summary>
        internal static string PortableName(Type t)
        {
            if (t.IsArray) return PortableName(t.GetElementType()) + "[]";
            if (t.IsGenericType && !t.IsGenericTypeDefinition)
            {
                var args = t.GetGenericArguments();
                var parts = new string[args.Length];
                for (int i = 0; i < args.Length; i++) parts[i] = PortableName(args[i]);
                return t.GetGenericTypeDefinition().FullName + "[" + string.Join(",", parts) + "]";
            }
            return t.FullName ?? t.Name;
        }

        static readonly Dictionary<string, Type> resolved = new Dictionary<string, Type>();

        /// <summary>The type a portable name stands for, looked up in the core library and the sim's own assemblies; null when it is gone.</summary>
        internal static Type Resolve(string name)
        {
            lock (resolved)
            {
                if (resolved.TryGetValue(name, out var known)) return known;
                var t = ResolveUncached(name);
                resolved[name] = t;
                return t;
            }
        }

        static Type ResolveUncached(string name)
        {
            if (name.EndsWith("[]")) return ResolveUncached(name.Substring(0, name.Length - 2))?.MakeArrayType();
            int open = name.IndexOf('[');
            if (open > 0 && name.EndsWith("]"))
            {
                var def = ResolveUncached(name.Substring(0, open));
                if (def == null) return null;
                var args = new List<Type>();
                int depth = 0, start = open + 1;
                for (int i = open + 1; i < name.Length - 1; i++)
                {
                    if (name[i] == '[') depth++;
                    else if (name[i] == ']') depth--;
                    else if (name[i] == ',' && depth == 0) { args.Add(ResolveUncached(name.Substring(start, i - start))); start = i + 1; }
                }
                args.Add(ResolveUncached(name.Substring(start, name.Length - 1 - start)));
                if (args.Contains(null)) return null;
                return def.MakeGenericType(args.ToArray());
            }
            // The collections live in different assemblies on each runtime (HashSet: System.Collections on .NET, System.Core on Mono): ask them all.
            foreach (var a in new[] { typeof(object).Assembly, typeof(List<>).Assembly, typeof(HashSet<>).Assembly, typeof(Queue<>).Assembly, typeof(SortedSet<>).Assembly,
                                      typeof(SortedDictionary<,>).Assembly, typeof(LinkedList<>).Assembly, typeof(Hollowtide.Core.World).Assembly, typeof(Snapshot).Assembly })
            {
                var t = a.GetType(name, false);
                if (t != null) return t;
            }
            return Type.GetType(name, false);
        }


        static readonly Dictionary<(Type, int), FieldInfo[]> oldFieldCache = new Dictionary<(Type, int), FieldInfo[]>();
        static readonly Dictionary<(Type, int), ulong> oldShapeCache = new Dictionary<(Type, int), ulong>();
        static int topGeneration = -1;

        /// <summary>
        /// 15 Nov: the highest save generation any [SaveAdded] or [SaveRemoved] field names (Core and Game). A save of generation g holds the fields
        /// added up to g and not removed by g; this build writes the top one and reads any from 0 up.
        /// </summary>
        internal static int TopGeneration
        {
            get
            {
                if (topGeneration >= 0) return topGeneration;
                int top = 0;
                foreach (var a in new[] { typeof(Hollowtide.Core.World).Assembly, typeof(Snapshot).Assembly })
                    foreach (var t in a.GetTypes())
                        foreach (var fi in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                        {
                            var add = fi.GetCustomAttribute<Hollowtide.Core.SaveAddedAttribute>();
                            var rem = fi.GetCustomAttribute<Hollowtide.Core.SaveRemovedAttribute>();
                            if (add != null) top = Math.Max(top, add.Since);
                            if (rem != null) top = Math.Max(top, rem.Since);
                        }
                return topGeneration = top;
            }
        }

        /// <summary>The type's fields as a save of that generation wrote them (0: before any [SaveAdded] field).</summary>
        static FieldInfo[] FieldsAt(Type t, int generation)
        {
            lock (oldFieldCache)
            {
                if (oldFieldCache.TryGetValue((t, generation), out var f)) return f;
                var list = new List<FieldInfo>();
                foreach (var fi in AllFields(t))
                {
                    var add = fi.GetCustomAttribute<Hollowtide.Core.SaveAddedAttribute>();
                    var rem = fi.GetCustomAttribute<Hollowtide.Core.SaveRemovedAttribute>();
                    if (add != null && add.Since > generation) continue;     // not saved yet then
                    if (rem != null && rem.Since <= generation) continue;    // no longer saved by then
                    list.Add(fi);
                }
                f = list.ToArray();
                oldFieldCache[(t, generation)] = f;
                return f;
            }
        }

        /// <summary>Shape over FieldsAt: what a save of that generation wrote for this type.</summary>
        internal static ulong ShapeAt(Type t, int generation)
        {
            lock (oldShapeCache)
            {
                if (oldShapeCache.TryGetValue((t, generation), out ulong h)) return h;
                if (t.IsArray || t.IsPrimitive || t.IsEnum || t == typeof(string) || Collection(t) != CollectionKind.None) { h = Shape(t); oldShapeCache[(t, generation)] = h; return h; }
                h = 14695981039346656037UL;
                void Mix(string s) { foreach (char c in s) { h ^= c; h *= 1099511628211UL; } h ^= 0xff; h *= 1099511628211UL; }
                Mix(PortableName(t));
                foreach (var f in FieldsAt(t, generation)) { Mix(f.Name); Mix(PortableName(f.FieldType)); }
                oldShapeCache[(t, generation)] = h;
                return h;
            }
        }

        /// <summary>The generation whose shape of this type is that one, newest first; -1 when none is.</summary>
        static int GenerationOf(Type t, ulong shape)
        {
            if (Shape(t) == shape) return TopGeneration;
            for (int g = TopGeneration; g >= 0; g--) if (ShapeAt(t, g) == shape) return g;
            return -1;
        }

        internal static ulong OldShape(Type t) => ShapeAt(t, 0);

        static ulong Shape(Type t)
        {
            lock (shapeCache)
            {
                if (shapeCache.TryGetValue(t, out ulong h)) return h;
                h = 14695981039346656037UL;
                void Mix(string s) { foreach (char c in s) { h ^= c; h *= 1099511628211UL; } h ^= 0xff; h *= 1099511628211UL; }
                Mix(PortableName(t));
                if (t.IsArray) Mix("[]" + PortableName(t.GetElementType()));
                else if (Collection(t) != CollectionKind.None) { }                             // by its contents, never its private fields (they differ between runtimes)
                else if (!t.IsPrimitive && !t.IsEnum && t != typeof(string))
                    foreach (var f in Fields(t)) { Mix(f.Name); Mix(PortableName(f.FieldType)); }
                if (t.IsEnum) Mix(Enum.GetUnderlyingType(t).FullName);
                shapeCache[t] = h;
                return h;
            }
        }

        // ----- the BCL collections: by their contents, the same on every runtime (13 Nov) -----

        internal enum CollectionKind { None, List, Dictionary, HashSet, Queue, Stack, SortedDictionary, SortedSet, LinkedList }

        /// <summary>Which of the BCL collections a type is. Their private fields differ between .NET and Unity's class library, so a state holds them by contents.</summary>
        internal static CollectionKind Collection(Type t)
        {
            if (!t.IsGenericType || t.IsGenericTypeDefinition) return CollectionKind.None;
            var d = t.GetGenericTypeDefinition();
            if (d == typeof(List<>)) return CollectionKind.List;
            if (d == typeof(Dictionary<,>)) return CollectionKind.Dictionary;
            if (d == typeof(HashSet<>)) return CollectionKind.HashSet;
            if (d == typeof(Queue<>)) return CollectionKind.Queue;
            if (d == typeof(Stack<>)) return CollectionKind.Stack;
            if (d == typeof(SortedDictionary<,>)) return CollectionKind.SortedDictionary;
            if (d == typeof(SortedSet<>)) return CollectionKind.SortedSet;
            if (d == typeof(LinkedList<>)) return CollectionKind.LinkedList;
            return CollectionKind.None;
        }

        const byte ComparerDefault = 0, ComparerOrdinal = 1, ComparerOwn = 2;

        /// <summary>A collection's comparer: the default one, string ordinal, or one of the game's own objects; null for kinds without one.</summary>
        static object ComparerOf(object c, CollectionKind k)
        {
            switch (k)
            {
                case CollectionKind.Dictionary: case CollectionKind.HashSet: case CollectionKind.SortedDictionary: case CollectionKind.SortedSet:
                    return c.GetType().GetProperty("Comparer").GetValue(c);
                default: return null;
            }
        }

        static object DefaultComparer(Type t, CollectionKind k)
        {
            var key = t.GetGenericArguments()[0];
            bool sorted = k == CollectionKind.SortedDictionary || k == CollectionKind.SortedSet;
            var def = (sorted ? typeof(Comparer<>) : typeof(EqualityComparer<>)).MakeGenericType(key);
            return def.GetProperty("Default").GetValue(null);
        }

        // ----- the content and map: matched by the order a fixed walk finds them in -----

        sealed class RefEq : IEqualityComparer<object>
        {
            public static readonly RefEq Instance = new RefEq();
            public new bool Equals(object a, object b) => ReferenceEquals(a, b);
            public int GetHashCode(object o) => RuntimeHelpers.GetHashCode(o);
        }

        /// <summary>A leaf of the walk: its own object is matched but nothing inside it is followed (the content's JSON tree).</summary>
        static bool Leaf(Type t) => t.Namespace != null && t.Namespace.StartsWith("Newtonsoft", StringComparison.Ordinal);

        /// <summary>
        /// keys (19 Nov, content's bench): where each object sits, as a path of field names, list places with the row's Name, and dictionary keys,
        /// in the list's order; null when not asked.
        /// </summary>
        static (List<object> list, Dictionary<object, int> index, ulong shape, ulong[] shapes) Walk(IEnumerable<object> roots, List<string> keys = null)
        {
            var list = new List<object>();
            var index = new Dictionary<object, int>(RefEq.Instance);
            var stack = new Stack<object>();
            ulong h = 14695981039346656037UL;
            var ho = new ulong[TopGeneration + 1];   // the same over each generation's shapes, as a build of that generation saw the content
            for (int g = 0; g < ho.Length; g++) ho[g] = h;
            string Place(string at, int i, object e)
            {
                if (keys == null) return null;
                string name = null;
                if (e != null && !(e is string) && !e.GetType().IsPrimitive)
                {
                    var nf = e.GetType().GetField("Name");
                    if (nf != null && nf.FieldType == typeof(string)) name = nf.GetValue(e) as string;
                }
                return at + "[" + i + (name != null ? ":" + name : "") + "]";
            }
            void Visit(object o, string at)
            {
                if (o == null || o is string || o is Delegate || o is Type || index.ContainsKey(o)) return;
                var t = o.GetType();
                if (t.IsValueType) { if (!t.IsPrimitive && !t.IsEnum) foreach (var f in Fields(t)) Visit(f.GetValue(o), keys == null ? null : at + "." + f.Name); return; }
                index[o] = list.Count;
                list.Add(o);
                keys?.Add(at);
                h ^= Shape(t); h *= 1099511628211UL;
                for (int g = 0; g < ho.Length; g++) { ho[g] ^= ShapeAt(t, g); ho[g] *= 1099511628211UL; }
                if (Leaf(t)) return;
                if (o is Array a)
                {
                    var et = t.GetElementType();
                    if (et.IsPrimitive || et.IsEnum) return;
                    int i = 0;
                    foreach (var e in a) Visit(e, Place(at, i++, e));
                    return;
                }
                if (Collection(t) != CollectionKind.None)
                {
                    // Its elements in its own order (keys then values for a dictionary), never its private fields: those differ between runtimes.
                    if (o is System.Collections.IDictionary d) foreach (System.Collections.DictionaryEntry e in d) { string k = keys == null ? null : at + "{" + e.Key + "}"; Visit(e.Key, k == null ? null : k + "#key"); Visit(e.Value, k); }
                    else { int i = 0; foreach (var e in (System.Collections.IEnumerable)o) Visit(e, Place(at, i++, e)); }
                    return;
                }
                foreach (var f in Fields(t)) Visit(f.GetValue(o), keys == null ? null : at + "." + f.Name);
            }
            int ri = 0;
            foreach (var r in roots) Visit(r, keys == null ? null : "root" + ri++);
            return (list, index, h, ho);
        }

        // ----- writer -----

        sealed class Writer
        {
            public readonly MemoryStream stream = new MemoryStream();
            readonly BinaryWriter w;
            public readonly Dictionary<object, int> ids = new Dictionary<object, int>(RefEq.Instance);
            public readonly List<Type> types = new List<Type>();
            readonly Dictionary<Type, int> typeIndex = new Dictionary<Type, int>();
            readonly Dictionary<object, int> externals;

            /// <summary>Tests only: write as a build of this save generation did (its fields, their shapes); -1 is this build.</summary>
            public readonly int generation;

            public Writer(Dictionary<object, int> externals, int generation = -1) { w = new BinaryWriter(stream); this.externals = externals; this.generation = generation; }

            int TypeId(Type t)
            {
                if (typeIndex.TryGetValue(t, out int i)) return i;
                if (typeof(Delegate).IsAssignableFrom(t) || typeof(MemberInfo).IsAssignableFrom(t) || t.IsPointer || t == typeof(IntPtr) || t == typeof(UIntPtr))
                    throw new InvalidOperationException("a game state cannot hold a " + t.FullName);
                if (Leaf(t)) throw new InvalidOperationException("a game state holds content JSON of its own: " + t.FullName);
                typeIndex[t] = types.Count;
                types.Add(t);
                return types.Count - 1;
            }

            public void WriteFields(object o, Type t)
            {
                foreach (var f in generation >= 0 ? FieldsAt(t, generation) : Fields(t)) WriteValue(f.GetValue(o), f.FieldType);
            }

            public void WriteValue(object v, Type declared)
            {
                if (declared.IsPrimitive || declared.IsEnum) { WritePrimitive(v, declared.IsEnum ? Enum.GetUnderlyingType(declared) : declared); return; }
                if (declared.IsValueType)
                {
                    var under = Nullable.GetUnderlyingType(declared);
                    if (under != null) { w.Write(v != null); if (v != null) WriteValue(v, under); return; }
                    WriteFields(v, declared);
                    return;
                }
                WriteRef(v);
            }

            void WriteRef(object v)
            {
                if (v == null) { w.Write(TagNull); return; }
                if (v is string s) { w.Write(TagString); w.Write(s); return; }
                if (v is Delegate) { w.Write(TagNull); return; }
                if (ids.TryGetValue(v, out int id)) { w.Write(TagRef); w.Write(id); return; }
                if (externals.TryGetValue(v, out int ext)) { w.Write(TagExternal); w.Write(ext); return; }
                var t = v.GetType();
                if (t.IsValueType)
                {
                    w.Write(TagBoxed);
                    w.Write(TypeId(t));
                    WriteValue(v, t);
                    return;
                }
                w.Write(TagNew);
                w.Write(TypeId(t));
                ids[v] = ids.Count;
                if (v is Array a)
                {
                    if (a.Rank != 1) throw new InvalidOperationException("a game state holds a many-sided array: " + t.FullName);
                    w.Write(a.Length);
                    var et = t.GetElementType();
                    if (et.IsPrimitive || et.IsEnum)
                    {
                        var raw = et.IsEnum ? EnumAsNumbers(a, et) : a;                              // 13 Nov: Unity's runtime will not block copy an enum array
                        int bytes = PrimitiveBytes(raw);
                        var buf = new byte[bytes];
                        PrimitiveCopy(raw, buf, bytes, toBytes: true);
                        w.Write(buf);
                    }
                    else for (int i = 0; i < a.Length; i++) WriteValue(a.GetValue(i), et);
                    return;
                }
                var kind = Collection(t);
                if (kind != CollectionKind.None) { WriteCollection(v, t, kind); return; }
                WriteFields(v, t);
            }

            /// <summary>[comparer][count][elements in its own order]: a dictionary's as key, value; a stack's from the top.</summary>
            void WriteCollection(object v, Type t, CollectionKind kind)
            {
                var args = t.GetGenericArguments();
                if (kind == CollectionKind.Dictionary || kind == CollectionKind.HashSet || kind == CollectionKind.SortedDictionary || kind == CollectionKind.SortedSet)
                {
                    var cmp = ComparerOf(v, kind);
                    if (cmp == null || ReferenceEquals(cmp, DefaultComparer(t, kind)) || cmp.Equals(DefaultComparer(t, kind))) w.Write(ComparerDefault);
                    else if (ReferenceEquals(cmp, StringComparer.Ordinal)) w.Write(ComparerOrdinal);
                    else { w.Write(ComparerOwn); WriteRef(cmp); }
                }
                var items = new List<object>();
                foreach (var e in (System.Collections.IEnumerable)v) items.Add(e);
                w.Write(items.Count);
                if (kind == CollectionKind.Dictionary || kind == CollectionKind.SortedDictionary)
                {
                    var kv = typeof(KeyValuePair<,>).MakeGenericType(args);
                    var key = kv.GetProperty("Key"); var val = kv.GetProperty("Value");
                    foreach (var e in items) { WriteValue(key.GetValue(e), args[0]); WriteValue(val.GetValue(e), args[1]); }
                }
                else foreach (var e in items) WriteValue(e, args[0]);
            }

            void WritePrimitive(object v, Type t)
            {
                if (!WriteNumber(w, v, t)) throw new InvalidOperationException("a game state holds an odd number type: " + t.FullName);
            }
        }

        /// <summary>
        /// 13 Nov (world: the app's dawn save failed with "Object must be an array of primitives"): Unity's runtime will not block copy an
        /// enum array, .NET will. The enum array as an array of its number type, the same bytes, so saves written either way read alike.
        /// </summary>
        static Array EnumAsNumbers(Array a, Type et)
        {
            var under = Enum.GetUnderlyingType(et);
            var raw = Array.CreateInstance(under, a.Length);
            for (int i = 0; i < a.Length; i++) raw.SetValue(Convert.ChangeType(a.GetValue(i), under), i);
            return raw;
        }

        /// <summary>Buffer.ByteLength as Unity's runtime allows it: primitive element types only (.NET also takes enums; refused here so a .NET test fails the same way).</summary>
        internal static int PrimitiveBytes(Array a)
        {
            if (!a.GetType().GetElementType().IsPrimitive) throw new ArgumentException("Object must be an array of primitives.");
            return Buffer.ByteLength(a);
        }

        static void PrimitiveCopy(Array a, byte[] buf, int bytes, bool toBytes)
        {
            if (!a.GetType().GetElementType().IsPrimitive) throw new ArgumentException("Object must be an array of primitives.");
            if (toBytes) Buffer.BlockCopy(a, 0, buf, 0, bytes); else Buffer.BlockCopy(buf, 0, a, 0, bytes);
        }

        // ----- reader -----

        sealed class Reader
        {
            readonly BinaryReader r;
            readonly Type[] types;
            readonly List<object> externals;
            public readonly List<object> objects = new List<object>();
            /// <summary>Types saved by an older generation: read with the fields that generation saved (the others keep their default).</summary>
            public readonly Dictionary<Type, int> older = new Dictionary<Type, int>();

            public Reader(BinaryReader r, Type[] types, List<object> externals) { this.r = r; this.types = types; this.externals = externals; }

            /// <summary>The fresh object (built by the game before the read) that the object about to be made replaces, or null.</summary>
            object pendingTemplate;

            /// <param name="template">
            /// 15 Nov: the fresh object this one replaces. An object of an older generation is made without running its constructor, so the fields
            /// added since would stay empty (a null set, 0 for -1): harmless while such a game kept its old rules, a crash once it resumed under
            /// today's. They take the fresh object's values, at every depth (the world inside the game, the enemy store inside the world...).
            /// </param>
            public void ReadFields(object o, Type t, object template = null)
            {
                bool olderType = older.TryGetValue(t, out int g);
                foreach (var f in olderType ? FieldsAt(t, g) : Fields(t))
                {
                    pendingTemplate = template != null && !f.FieldType.IsValueType ? f.GetValue(template) : null;
                    object read = ReadValue(f.FieldType);
                    pendingTemplate = null;
                    f.SetValue(o, read);
                }
                if (template == null || ReferenceEquals(template, o) || template.GetType() != t) return;
                if (olderType)
                {
                    var had = new HashSet<FieldInfo>(FieldsAt(t, g));
                    foreach (var added in Fields(t)) if (!had.Contains(added)) added.SetValue(o, added.GetValue(template));
                }
                // 25 Nov (card two-faults: every building card threw after a night retry): an object made here runs no field initializer, so a
                // [NotSaved] scratch list stayed null. It takes the value of the object it replaces, as if the restore had left it as it was.
                foreach (var kept in NotSavedFields(t)) kept.SetValue(o, kept.GetValue(template));
            }

            public object ReadValue(Type declared)
            {
                if (declared.IsEnum) return Enum.ToObject(declared, ReadPrimitive(Enum.GetUnderlyingType(declared)));
                if (declared.IsPrimitive) return ReadPrimitive(declared);
                if (declared.IsValueType)
                {
                    var under = Nullable.GetUnderlyingType(declared);
                    if (under != null) return r.ReadBoolean() ? ReadValue(under) : null;
                    var box = FormatterServices.GetUninitializedObject(declared);
                    ReadFields(box, declared);
                    return box;
                }
                return ReadRef();
            }

            object ReadRef()
            {
                byte tag = r.ReadByte();
                switch (tag)
                {
                    case TagNull: return null;
                    case TagString: return r.ReadString();
                    case TagRef: return objects[r.ReadInt32()];
                    case TagExternal: return externals[r.ReadInt32()];
                    case TagBoxed: return ReadValue(types[r.ReadInt32()]);
                    case TagNew:
                        {
                            var t = types[r.ReadInt32()];
                            if (t.IsArray)
                            {
                                int n = r.ReadInt32();
                                var et = t.GetElementType();
                                var a = Array.CreateInstance(et, n);
                                objects.Add(a);
                                if (et.IsPrimitive || et.IsEnum)
                                {
                                    var raw = et.IsEnum ? Array.CreateInstance(Enum.GetUnderlyingType(et), n) : a;   // the same bytes, through the enum's number type
                                    int bytes = PrimitiveBytes(raw);
                                    var buf = r.ReadBytes(bytes);
                                    if (buf.Length != bytes) throw new EndOfStreamException();
                                    PrimitiveCopy(raw, buf, bytes, toBytes: false);
                                    if (et.IsEnum) for (int i = 0; i < n; i++) a.SetValue(Enum.ToObject(et, raw.GetValue(i)), i);
                                }
                                else for (int i = 0; i < n; i++) a.SetValue(ReadValue(et), i);
                                return a;
                            }
                            var tp = pendingTemplate;
                            pendingTemplate = null;
                            var kind = Collection(t);
                            if (kind != CollectionKind.None) return ReadCollection(t, kind);
                            var o = FormatterServices.GetUninitializedObject(t);
                            objects.Add(o);
                            ReadFields(o, t, tp != null && tp.GetType() == t ? tp : null);
                            return o;
                        }
                    default: throw new SnapshotRefused("the save is damaged");
                }
            }

            /// <summary>A collection written by WriteCollection: made new with its comparer, its elements added back in their order.</summary>
            object ReadCollection(Type t, CollectionKind kind)
            {
                int slot = objects.Count;
                objects.Add(null);                                                                  // its id is taken before its comparer is read
                var args = t.GetGenericArguments();
                object c;
                if (kind == CollectionKind.Dictionary || kind == CollectionKind.HashSet || kind == CollectionKind.SortedDictionary || kind == CollectionKind.SortedSet)
                {
                    byte tag = r.ReadByte();
                    object cmp = tag == ComparerDefault ? null : tag == ComparerOrdinal ? StringComparer.Ordinal : ReadRef();
                    c = cmp == null ? Activator.CreateInstance(t) : Activator.CreateInstance(t, cmp);
                }
                else c = Activator.CreateInstance(t);
                objects[slot] = c;
                int n = r.ReadInt32();
                switch (kind)
                {
                    case CollectionKind.Dictionary:
                    case CollectionKind.SortedDictionary:
                        {
                            var d = (System.Collections.IDictionary)c;
                            for (int i = 0; i < n; i++) { var k = ReadValue(args[0]); d.Add(k, ReadValue(args[1])); }
                            break;
                        }
                    case CollectionKind.Stack:
                        {
                            var items = new object[n];
                            for (int i = 0; i < n; i++) items[i] = ReadValue(args[0]);
                            var push = t.GetMethod("Push");
                            for (int i = n - 1; i >= 0; i--) push.Invoke(c, new[] { items[i] });   // written from the top: pushed back from the bottom
                            break;
                        }
                    default:
                        {
                            var add = t.GetMethod(kind == CollectionKind.Queue ? "Enqueue" : kind == CollectionKind.LinkedList ? "AddLast" : "Add", new[] { args[0] });
                            for (int i = 0; i < n; i++) add.Invoke(c, new[] { ReadValue(args[0]) });
                            break;
                        }
                }
                return c;
            }

            object ReadPrimitive(Type t) => TryReadNumber(r, t, out var v) ? v : throw new SnapshotRefused("the save is damaged");
        }
    }
}
