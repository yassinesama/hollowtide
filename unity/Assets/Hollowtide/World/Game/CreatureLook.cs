using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // The second wave's five creatures (Art/Models/creatures, README there): carrion_kite, mire_eel, drowned,
    // bone_archer, shield_husk. One live model each, like the bosses, since they are built from parts with no
    // rig. This class owns the anchor only: one GameObject per live creature, put every frame where the sim
    // says (on the ground, on the water's surface for a swimmer in water (the sim's InWater), FlyHeight up for a flyer), turned to its facing, hidden in the
    // fog, its toon material tinted for a hit or a freeze. Every part inside the anchor (flying height, wing
    // flaps, walks, the archer's draw, the eel's wave) is feel's Feel/CreatureMotion, which reads
    // FeelHooks.Creatures after this has run. A dead one keeps its anchor DeathSeconds with the state Dying,
    // so feel can play its fall, then goes.
    public sealed class CreatureLook : MonoBehaviour
    {
        public static readonly string[] Names = { "carrion_kite", "mire_eel", "drowned", "bone_archer", "shield_husk", "golem" };   // golem: content 7818765, 9 Nov
        public const byte Dying = 255;   // the State a dead creature's row carries while its anchor lingers
        const float DeathSeconds = 2f, FlashSeconds = 0.06f, FlashEvery = 0.4f, WaterTop = 0.02f;
        static readonly Color Frozen = new Color(0.55f, 0.85f, 1.6f, 1f), Flash = new Color(1.5f, 1.5f, 1.5f, 1f);

        public sealed class Creature
        {
            public int Id, Slot, Kind, Generation;
            public string Name;
            public Transform Anchor;
            public byte State, Effects;
            public bool InWater, Flies;
            public int Target, Carry = -1;   // what it attacks now (0 none), the item it carries off (-1 none)
            public float HitAt = -9f, DiedAt = -1f;
            public Renderer[] Renderers;
        }

        public IReadOnlyList<string> KindNames;
        // Per enemy kind: flies (the sim's EnemyFlying). A flyer's anchor is FlyHeight up until feel takes the
        // height over (feel sets FlyHeight to 0 and lifts the parts itself).
        public IReadOnlyList<bool> Flying;
        public static float FlyHeight = 3.6f;
        readonly Dictionary<int, string> files = new Dictionary<int, string>();
        readonly Dictionary<int, Creature> bySlot = new Dictionary<int, Creature>();
        readonly List<Creature> dying = new List<Creature>();
        readonly List<int> gone = new List<int>();
        // This frame's creatures, live and dying, for feel (FeelHooks.Creatures).
        public readonly List<Creature> All = new List<Creature>();
        MaterialPropertyBlock block;
        static Material skin, glow;
        // A ..._glow part's colour and emission per creature kind; a kind not listed keeps the blue (glow).
        static readonly Dictionary<string, (Color color, Color emission)> GlowOf = new Dictionary<string, (Color, Color)>
        {
            ["golem"] = (new Color(0.86f, 0.56f, 0.2f), new Color(0.9f, 0.5f, 0.15f)),   // dull amber (content, 9 Nov)
        };
        static readonly Dictionary<string, Material> glowByKind = new Dictionary<string, Material>();

        // The kinds the crowd must leave alone: those with a model here.
        public HashSet<int> Kinds()
        {
            files.Clear();
            var set = new HashSet<int>();
            if (KindNames == null) return set;
            for (int k = 0; k < KindNames.Count; k++)
                if (System.Array.IndexOf(Names, KindNames[k]) >= 0 && ArtTable.Model(KindNames[k]) != null) { files[k] = KindNames[k]; set.Add(k); }
            return set;
        }

        public bool Owns(int kind) => files.ContainsKey(kind);

        public void Show(RenderSnapshot prev, RenderSnapshot cur, float alpha)
        {
            float t = Time.time;
            var p = prev.Enemies; var c = cur.Enemies;
            gone.Clear();
            foreach (var kv in bySlot)
            {
                var b = kv.Value;
                int s = kv.Key;
                if (s >= c.High || !c.Alive[s] || c.Generation[s] != b.Generation || c.Kind[s] != b.Kind) gone.Add(s);
            }
            foreach (var s in gone) { var b = bySlot[s]; bySlot.Remove(s); if (b.DiedAt < 0f) b.DiedAt = t; b.State = Dying; dying.Add(b); }

            All.Clear();
            for (int s = 0; s < c.High; s++)
            {
                if (!c.Alive[s] || !files.TryGetValue(c.Kind[s], out var file)) continue;
                if (!bySlot.TryGetValue(s, out var b)) { b = Make(s, c.Kind[s], c.Generation[s], file); if (b == null) continue; bySlot[s] = b; }
                float x = c.X[s], y = c.Y[s], face = c.Facing[s];
                if (s < p.High && p.Alive[s] && p.Generation[s] == c.Generation[s])
                {
                    x = Mathf.Lerp(p.X[s], x, alpha); y = Mathf.Lerp(p.Y[s], y, alpha);
                    face = Mathf.LerpAngle(p.Facing[s], face, alpha);
                }
                bool seen = FogRenderer.Revealed(cur, x, y);
                if (b.Anchor.gameObject.activeSelf != seen) b.Anchor.gameObject.SetActive(seen);
                b.InWater = c.InWater[s];
                b.Target = c.Target[s]; b.Carry = c.Carry[s];
                var at = b.InWater ? new Vector3(x, WaterTop, y) : WorldKit.ToWorld(x, y);
                if (b.Flies) at.y += FlyHeight;
                b.Anchor.SetPositionAndRotation(at, WorldKit.Facing(face));
                b.State = c.State[s]; b.Effects = c.Effects[s];
                Tint(b, t);
                All.Add(b);
            }
            for (int i = dying.Count - 1; i >= 0; i--)
            {
                var b = dying[i];
                if (t - b.DiedAt > DeathSeconds) { Object.Destroy(b.Anchor.gameObject); dying.RemoveAt(i); continue; }
                All.Add(b);
            }
        }

        // White for a moment when hit, blue while slowed or frozen, its own colour otherwise.
        void Tint(Creature b, float t)
        {
            var tint = t - b.HitAt < FlashSeconds ? Flash : (b.Effects & 14) != 0 ? Frozen : Color.white;
            block ??= new MaterialPropertyBlock();
            block.SetColor("_BaseColor", tint);
            foreach (var r in b.Renderers) r.SetPropertyBlock(block);
        }

        public void Hit(int slot)
        {
            if (bySlot.TryGetValue(slot, out var b) && Time.time - b.HitAt >= FlashEvery) b.HitAt = Time.time;
        }

        public void Died(int slot)
        {
            if (bySlot.TryGetValue(slot, out var b) && b.DiedAt < 0f) { b.DiedAt = Time.time; b.State = Dying; }
        }

        public Transform Anchor(int id)
        {
            foreach (var b in All) if (b.Id == id) return b.Anchor;
            return null;
        }

        Creature Make(int slot, int kind, int generation, string file)
        {
            if (ArtTable.Model(file) == null) return null;
            var anchor = new GameObject(file + " " + SimIds.Enemy(slot, generation)).transform;
            anchor.SetParent(transform, false);
            // Not Oak.Make: that renames the top node to the file and zeroes its pose, right for a building, but a
            // creature's top node is a moving part at its joint (<walker>_hips at hip height, carrion_kite_body,
            // mire_eel_head; feel, 8 Nov). Kept as built: its own name and its local pose from the glb.
            var prefab = ArtTable.Model(file);
            var go = Object.Instantiate(prefab, anchor, false);
            go.name = prefab.name;
            // Content's one "creature" material over its palette picture, in our toon look (point filter, as the oak set).
            skin ??= WorldKit.Toon(Color.white, Oak.Picture("creature_palette"), 2f);
            // A part named ..._glow (the eyes, the husk's visor slit) takes the bright glow instead and no tint.
            glow ??= WorldKit.Toon(new Color(0.45f, 0.88f, 1f), null, 0f, new Color(0.4f, 0.8f, 1.3f));
            var all = go.GetComponentsInChildren<Renderer>(true);
            var tinted = new List<Renderer>();
            foreach (var r in all)
            {
                bool isGlow = r.name.EndsWith("_glow");
                var mats = new Material[r.sharedMaterials.Length];
                var glowHere = glow;
                if (isGlow && GlowOf.TryGetValue(file, out var gc) && !glowByKind.TryGetValue(file, out glowHere))
                    glowByKind[file] = glowHere = WorldKit.Toon(gc.color, null, 0f, gc.emission);
                for (int i = 0; i < mats.Length; i++) mats[i] = isGlow ? glowHere : skin;
                r.sharedMaterials = mats;
                if (!isGlow) tinted.Add(r);
            }
            var renderers = tinted.ToArray();
            bool flies = Flying != null && kind >= 0 && kind < Flying.Count && Flying[kind];
            return new Creature { Id = SimIds.Enemy(slot, generation), Slot = slot, Kind = kind, Generation = generation, Name = file, Anchor = anchor, Renderers = renderers, Flies = flies };
        }

        // A new run: every creature goes.
        public void Clear()
        {
            foreach (var b in bySlot.Values) if (b.Anchor != null) Object.Destroy(b.Anchor.gameObject);
            foreach (var b in dying) if (b.Anchor != null) Object.Destroy(b.Anchor.gameObject);
            bySlot.Clear(); dying.Clear(); All.Clear();
        }
    }
}
