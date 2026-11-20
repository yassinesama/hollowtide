using System.Collections.Generic;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The rifts and the ruins, the piles on the ground, and the buildings the player has not seen yet. (Moved as they are out of WorldGame.cs, 20 Nov.)
    public sealed partial class WorldGame
    {
        // Rifts: a wide portal facing the core, a stone arch with a dark tear and a glowing pool at its
        // foot, grey and empty once closed;
        // shown once their spot is seen (or an outpost sees them). Ruins: rubble, dark once looted.
        readonly List<(GameObject root, Material glow, GameObject tear, float x, float y)> riftLooks = new List<(GameObject, Material, GameObject, float, float)>();
        readonly List<PortalPlane> portalPlanes = new List<PortalPlane>();
        readonly List<RiftMotes> riftMotes = new List<RiftMotes>();
        readonly List<Light> riftLamps = new List<Light>();
        readonly List<List<(Transform t, Vector3 home, float phase)>> riftStones = new List<List<(Transform, Vector3, float)>>();
        readonly List<(GameObject root, float x, float y, bool looted)> ruinLooks = new List<(GameObject, float, float, bool)>();
        void BuildRiftsAndRuins(MapView map)
        {
            riftLooks.Clear(); ruinLooks.Clear(); portalPlanes.Clear(); riftMotes.Clear(); riftLamps.Clear(); riftStones.Clear();
            var core = new Vector2(runner.Cur.HearthX, runner.Cur.HearthY);
            var widths = (runner.Sim as RealSim)?.RiftWidths;
            int ri = 0;
            foreach (var (id, x, y) in map.Rifts)
            {
                // The rift's own portal width from the sim (the ranks walk out that wide); 10 m in a film or an old map.
                float w = widths != null && ri < widths.Count && widths[ri] > 0f ? widths[ri] : PortalLook.Width;
                ri++;
                var root = new GameObject("rift " + id).transform;
                root.SetParent(transform, false);
                root.position = WorldKit.ToWorld(x, y);
                // It faces the core in a straight line.
                var toCore = (core - new Vector2(x, y)).normalized;
                var way = new Vector3(toCore.x, 0f, toCore.y);
                if (way == Vector3.zero) way = Vector3.back;
                root.rotation = Quaternion.LookRotation(way);
                var tear = PortalLook.Make(root, w);
                var glow = WorldKit.Toon(new Color(0.45f, 0.15f, 0.6f), null, 0f, new Color(0.6f, 0.2f, 0.9f));
                WorldKit.Box(root, root.TransformPoint(0f, 0.06f, 0.5f), root.rotation, new Vector3(w - 1f, 0.05f, 3f), glow, PrimitiveType.Cylinder);
                riftLooks.Add((root.gameObject, glow, tear, x, y));
                // The warning from dusk (15 Nov, sim bbbebb3: no crowd gathers by day any more): a violet light in the chosen portal
                // that grows from nothing at dusk to full at nightfall, lighting the ground in front of it. Off by day and once closed.
                var lamp = new GameObject("rift warning light").AddComponent<Light>();
                lamp.transform.SetParent(root, false);
                lamp.transform.localPosition = new Vector3(0f, PortalLook.HeightFor(w) * 0.45f, 1.5f);
                lamp.type = LightType.Point; lamp.color = new Color(0.65f, 0.25f, 1f); lamp.range = w * 0.8f; lamp.intensity = 0f;
                lamp.shadows = LightShadows.None; lamp.enabled = false;
                riftLamps.Add(lamp);
                // Feel's violet motes rising off the rift (10 Nov): faint by day, strong at night on the one that attacks.
                var motes = root.gameObject.AddComponent<RiftMotes>();
                motes.Radius = w * 0.5f; motes.Strength = 0f;
                riftMotes.Add(motes);
                portalPlanes.Add(new PortalPlane { Centre = root.position, Out = way, Width = w, Height = PortalLook.HeightFor(w) });
                // 16 Nov, the abbey sketch "violet pulses and floating stones around the rifts": 7 small rocks round each rift, made
                // here once with the rift, that hang in the air and drift up and down (RiftStones in ShowRiftsAndRuins).
                var stones = new List<(Transform t, Vector3 home, float phase)>();
                for (int k = 0; k < 7; k++)
                {
                    float a = (k / 7f) * Mathf.PI * 2f + 0.4f;
                    var st = new GameObject("rift stone").transform;
                    st.SetParent(root, false);
                    float rad = w * 0.55f + (k % 3) * 0.6f;
                    var home = root.position + new Vector3(Mathf.Cos(a) * rad, 1.4f + (k % 4) * 0.7f, Mathf.Sin(a) * rad * 0.6f);
                    st.position = home;
                    WorldKit.Model(st, "Hex/rock_single_" + "AB"[k % 2], hexTex, new Color(0.62f, 0.55f, 0.72f), 0.5f + (k % 3) * 0.25f, false, 3f, true);
                    stones.Add((st, home, k * 1.3f));
                }
                riftStones.Add(stones);
            }
            foreach (var (id, x, y) in map.Ruins)
            {
                var root = new GameObject("ruin " + id).transform;
                root.SetParent(transform, false);
                root.position = WorldKit.ToWorld(x, y);
                WorldKit.Model(root, "World/Hex/rubble_large", null, new Color(0.62f, 0.58f, 0.54f), 3f);   // plain stone grey: the dungeon kit has no texture in the table
                ruinLooks.Add((root.gameObject, x, y, false));
            }
        }

        // A body stands back up (the necromancer's raise): the crowd or the creature model takes the nearest corpse.
        void RaisedFromCorpse(int id, string kind, Vector3 at, int raiser)
        {
            if (this == null) { FeelHooks.EnemyRaised -= RaisedFromCorpse; return; }
            int slot = SimIds.Slot(id);
            crowd?.Raised(slot, at.x, at.z);
            creatures?.Raised(slot, at);
        }
        void OnDestroy() { FeelHooks.EnemyRaised -= RaisedFromCorpse; UnhookPortrait(); }

        int riftFog = -1;
        // The rift that attacks tonight: the sim's chosen one when it says (RiftChosen), else any rift with a wave
        // written for tonight (boss nights open both, so both glow).
        static bool Chosen(RenderSnapshot s, int rift)
        {
            if (s.RiftChosen >= 0) return rift == s.RiftChosen;
            return rift < s.RiftCount && s.RiftWave[rift].Count > 0;
        }
        bool portalClosed;
        void ShowRiftsAndRuins(RenderSnapshot s)
        {
            for (int i = 0; i < riftLooks.Count; i++)
            {
                var (root, glow, tear, x, y) = riftLooks[i];
                bool seen = FogRenderer.Off || FogRenderer.Known(s, x, y) || (i < s.RiftCount && s.RiftVisible[i]);
                if (root.activeSelf != seen) root.SetActive(seen);
                // 18 Nov (easy mode): a rift asleep for the whole game is drawn closed and still: no tear, no glow, grey stone resting
                // on the ground, no motes, no warning light, so the player sees it will never open.
                bool dormant = i < s.RiftCount && s.RiftDormant[i];
                bool open = (i >= s.RiftCount || s.RiftOpen[i]) && !dormant;
                if (tear.activeSelf != open) { tear.SetActive(open); portalClosed = true; }
                // A dark violet pool that breathes, not a flat sticker: low base, a soft glow pulse.
                // From dusk (design, 10 Nov "the glowing side") the rift that attacks tonight glows strongly and
                // the others go dim, so the player sees which side to defend.
                float pulse = open ? 0.25f + 0.15f * Mathf.Sin(Time.time * 2.5f + i) : 0f;
                // 16 Nov, the abbey's 12 wide rifts: at 1.6 to 2.2 the pool read as one flat bright magenta disc; the chosen one now
                // breathes up to about 1 (still four times a sleeping one), the warning light does the rest.
                if (open && s.Phase >= 1) pulse = Chosen(s, i) ? (0.7f + 0.25f * Mathf.Sin(Time.time * 3.5f + i)) * Mathf.Max(0.3f, NightMood.Amount) + pulse : pulse * 0.4f;
                glow.SetColor("_EmissionColor", open ? new Color(0.55f, 0.2f, 0.85f) * pulse : Color.black);
                glow.SetColor("_BaseColor", open ? new Color(0.22f, 0.08f, 0.3f) : new Color(0.32f, 0.32f, 0.32f));
                // The floating stones: they drift slowly up and down and turn; a rift that attacks tonight lifts them higher and faster.
                if (i < riftStones.Count)
                {
                    float lift = open && s.Phase >= 1 && Chosen(s, i) ? 1f : 0.4f;
                    foreach (var (st, home, ph) in riftStones[i])
                    {
                        if (st == null) continue;
                        if (dormant) { st.position = home + Vector3.down * 0.15f; st.rotation = Quaternion.Euler(8f * Mathf.Sin(ph), ph * 40f, 6f * Mathf.Cos(ph)); continue; }   // fallen, still
                        st.position = home + Vector3.up * (lift * 0.6f + Mathf.Sin(Time.time * (0.6f + lift * 0.6f) + ph) * 0.35f);
                        st.rotation = Quaternion.Euler(0f, Time.time * 12f + ph * 40f, Mathf.Sin(Time.time * 0.5f + ph) * 10f);
                    }
                }
                // The motes: none by day or once closed; at night the chosen rift up to 1, a sleeping one about 0.3.
                if (i < riftMotes.Count && riftMotes[i] != null)
                    riftMotes[i].Strength = !open ? 0f : NightMood.Amount * (Chosen(s, i) ? 1f : 0.3f);
                if (i < riftLamps.Count && riftLamps[i] != null)
                {
                    float warn = open && s.Phase >= 1 && Chosen(s, i) ? Mathf.Clamp01(NightMood.Amount) : 0f;
                    var lamp = riftLamps[i];
                    // The world's shaders light in two hard steps, so a strong light is a flat magenta slab on the ground (15 Nov, savenight6
                    // pictures at intensity 6, range 1.3 portal widths): soft and short, a glow at the portal's foot.
                    lamp.intensity = warn * (1.2f + 0.3f * Mathf.Sin(Time.time * 3.5f + i));
                    bool lit = warn > 0.01f;
                    if (lamp.enabled != lit) lamp.enabled = lit;
                }
            }
            if (portalClosed)
            {
                // Feel's list holds the open portals only.
                portalClosed = false;
                var open = new List<PortalPlane>();
                for (int i = 0; i < riftLooks.Count; i++) if (riftLooks[i].tear.activeSelf) open.Add(portalPlanes[i]);
                FeelHooks.SetPortals(open);
            }
            if (s.FogVersion == riftFog) return;
            riftFog = s.FogVersion;
            foreach (var (root, x, y, _) in ruinLooks)
            {
                bool seen = FogRenderer.Off || FogRenderer.Known(s, x, y);
                if (root.activeSelf != seen) root.SetActive(seen);
            }
        }

        void LootRuinNear(float x, float y)
        {
            for (int i = 0; i < ruinLooks.Count; i++)
            {
                var r = ruinLooks[i];
                if (r.looted || (r.x - x) * (r.x - x) + (r.y - y) * (r.y - y) > 25f) continue;
                foreach (var rend in r.root.GetComponentsInChildren<Renderer>()) rend.material.SetColor("_BaseColor", new Color(0.35f, 0.32f, 0.3f));
                ruinLooks[i] = (r.root, r.x, r.y, true);
                break;
            }
        }

        // The pile at the fire, one heap per item kind beside the wood stack: each heap a little
        // pyramid of that item's belt look, one piece per 5 items, up to 15 pieces, in a ring round
        // the fire so the player sees stone, arrows and iron grow and shrink like the wood.
        readonly List<InstancedBatch> pileBatches = new List<InstancedBatch>();
        void ShowPiles(RenderSnapshot s)
        {
            while (pileBatches.Count < belts.Looks.Count) { var l = belts.Looks[pileBatches.Count]; pileBatches.Add(new InstancedBatch(l.Mesh, l.Material, true)); }
            foreach (var b in pileBatches) b.Clear();
            // Small heaps on the core's lower step, one spot per item, all inside its 2 by 2 tiles: never on
            // a neighbouring tile, where a belt or a building may stand.
            const float Small = 0.45f, Edge = 1.08f, Step = 0.3f;
            int slot = 0;
            var fire = WorldKit.ToWorld(s.HearthX, s.HearthY);
            for (int k = 0; k < belts.Looks.Count && k < s.Pile.Length; k++)
            {
                if (s.Pile[k] <= 0) continue;
                int pieces = Mathf.Clamp(Mathf.CeilToInt(s.Pile[k] / 10f), 1, 5);
                float a = Mathf.PI * (0.5f + 0.143f * slot++);
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var centre = fire + dir * (Edge / Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.z)));
                var look = belts.Looks[k];
                // Two by two, then one on top.
                for (int n = 0; n < pieces; n++)
                {
                    float ox = n < 4 ? (n % 2 - 0.5f) * 0.16f : 0f, oz = n < 4 ? (n / 2 - 0.5f) * 0.16f : 0f;
                    var at = centre + new Vector3(ox, Step + (look.Lift + (n < 4 ? 0f : look.Size.y)) * Small, oz);
                    pileBatches[k].Add(Matrix4x4.TRS(at, Quaternion.Euler(0, n * 25f, 0) * look.Turn, look.Scale * Small));
                }
            }
            foreach (var b in pileBatches) b.Draw();
        }

        // A building on ground never seen is not drawn (the map's own starting buildings in the dark):
        // the fog sheet lies at 3.5 m and a tower would stand through the black.
        int buildFog = -1, buildCount = -1;
        void HideUnknownBuildings(RenderSnapshot s)
        {
            if (s.FogVersion == buildFog && s.BuildingCount == buildCount) return;
            buildFog = s.FogVersion; buildCount = s.BuildingCount;
            for (int i = 0; i < s.BuildingCount; i++)
            {
                var root = buildings.Find(s.BuildingId[i]);
                if (root == null) continue;
                bool known = FogRenderer.Off || FogRenderer.Known(s, s.BuildingX[i], s.BuildingY[i]);
                if (root.gameObject.activeSelf != known) root.gameObject.SetActive(known);
            }
        }
    }
}
