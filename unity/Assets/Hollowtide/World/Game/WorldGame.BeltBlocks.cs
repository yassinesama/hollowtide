using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // 17 Nov, the belt blocks (sim 627ca758; the switch and lever dropped): drawn over their stand-in box until feel's models come.
    // - belt_gate: a bar across the belt, down when closed (red), swung up when open (green), so open or closed reads at a glance.
    // - belt_filter: a yellow arrow on its top pointing out of the side the chosen item leaves by (BuildingFilterSide, 0 north to
    //   3 west), and the chosen item's picture standing above it (none when no item is set).
    // - watcher: a lamp on top, lit warm when ON (the belt in front of it is empty), dark when OFF.
    public sealed partial class WorldGame
    {
        // A new run starts this part again (WorldGame.PerRun: each part declares its own reset, beside its state).
        static readonly bool newRunBeltBlocks = PerRun(w => { foreach (var bl in w.blockLooks.Values) if (bl.Root != null) Destroy(bl.Root.gameObject); w.blockLooks.Clear(); w.gateKind = w.filterKind = w.watcherKind = -2; });

        sealed class BlockLook { public Transform Root, Bar, Arrow, Picture, Lamp; public Renderer BarMesh;
            // 18 Nov (feel ead27d52): the model's own parts, when it has them; then no stand-in parts are made.
            public Transform Model, Shut, OpenBar, LampShut, LampOpen, ChuteL, ChuteR, LampOn, LampOff; public bool Feel; public int Side = -2; public int Kind; public string Item; public bool? Open, On; }
        readonly Dictionary<int, BlockLook> blockLooks = new Dictionary<int, BlockLook>();
        readonly HashSet<int> blockSeen = new HashSet<int>();
        Material barShut, barOpen, arrowMat, lampOn, lampOff;
        int gateKind = -2, filterKind = -2, watcherKind = -2;
        public int GatesOpenDrawn, GatesShutDrawn, FiltersDrawn, WatchersLitDrawn, WatchersDarkDrawn;


        // 18 Nov (Yassine: a gate drawn with its bar along the belt blocks nothing to the eye). A gate or a filter has no direction of its
        // own in the sim, so it is turned from the belt line it sits in: its front (+z) along the flow (the bar and the filter's sides
        // across it), the flow read from the next belt tile on either side (one feeding it, or one it feeds); with no belt beside it,
        // the placing turn. A watcher's eye (+z) looks at the belt tile beside it. Kept per block until a belt is laid or taken.
        readonly Dictionary<int, float> blockYaw = new Dictionary<int, float>();
        int yawBelts = -1;
        public Transform BlockRoot(int id) => blockLooks.TryGetValue(id, out var l) ? l.Root : null;   // the gates scene's check
        float BlockYaw(RenderSnapshot cur, int i, bool watcher)
        {
            int id = cur.BuildingId[i];
            if (blockYaw.TryGetValue(id, out var y)) return y;
            y = cur.BuildingRotation[i];
            float bx = cur.BuildingX[i], by = cur.BuildingY[i], best = 2.3f * 2.3f;
            for (int j = 0; j < cur.BeltCount; j++)
            {
                float dx = cur.BeltPosX[j] - bx, dy = cur.BeltPosY[j] - by;
                float d = dx * dx + dy * dy;
                if (d >= best || d < 0.04f) continue;
                if (Mathf.Min(Mathf.Abs(dx), Mathf.Abs(dy)) > 0.3f * Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy))) continue;   // only straight beside it
                best = d;
                // The side of the block the belt is on (0 north +y, 1 east +x, 2 south, 3 west), and Unity's turn toward it.
                int side = Mathf.Abs(dx) > Mathf.Abs(dy) ? (dx > 0f ? 1 : 3) : (dy > 0f ? 0 : 2);
                float toward = side * 90f;
                if (watcher) { y = toward; continue; }
                // A belt there pointing at the block feeds it: the flow runs from that side through the block, the other way.
                int facingBlock = (side + 2) % 4;
                y = cur.BeltOut[j] == facingBlock ? (toward + 180f) % 360f : toward;
            }
            blockYaw[id] = y;
            return y;
        }

        void BeltBlocks(RenderSnapshot cur)
        {
            if (cur == null) return;
            if (cur.BeltCount != yawBelts) { yawBelts = cur.BeltCount; blockYaw.Clear(); }
            if (gateKind == -2)
            {
                var names = runner.Sim.BuildingNames; gateKind = filterKind = watcherKind = -1;
                for (int k = 0; k < names.Count; k++) { var block = LookTable.BuildingWord(names[k], "block"); if (block == "gate") gateKind = k; if (block == "filter") filterKind = k; if (block == "watcher") watcherKind = k; }
                barShut = WorldKit.Toon(new Color(0.8f, 0.2f, 0.15f), null, 2f, new Color(0.3f, 0.05f, 0.03f));
                barOpen = WorldKit.Toon(new Color(0.3f, 0.75f, 0.3f), null, 2f, new Color(0.05f, 0.25f, 0.05f));
                arrowMat = WorldKit.Toon(new Color(1f, 0.85f, 0.1f), null, 2f, new Color(0.5f, 0.4f, 0.0f));
                lampOn = WorldKit.Toon(new Color(1f, 0.9f, 0.5f), null, 2f, new Color(1f, 0.8f, 0.3f));
                lampOff = WorldKit.Toon(new Color(0.18f, 0.18f, 0.2f), null, 2f, Color.black);
            }
            GatesOpenDrawn = GatesShutDrawn = FiltersDrawn = WatchersLitDrawn = WatchersDarkDrawn = 0;
            if (gateKind < 0 && filterKind < 0 && watcherKind < 0) return;
            blockSeen.Clear();
            for (int i = 0; i < cur.BuildingCount; i++)
            {
                int kind = cur.BuildingKind[i];
                if (kind != gateKind && kind != filterKind && kind != watcherKind) continue;
                int id = cur.BuildingId[i];
                blockSeen.Add(id);
                blockLooks.TryGetValue(id, out var look);
                var bRoot = buildings.Find(id);
                var bModel = bRoot != null && bRoot.childCount > 0 ? bRoot.GetChild(0) : null;
                if (look != null && look.Feel && look.Model != bModel) { if (look.Root != null) Destroy(look.Root.gameObject); look = null; blockLooks.Remove(id); }
                if (!blockLooks.TryGetValue(id, out look) || look.Kind != kind) { if (look != null) Destroy(look.Root.gameObject); look = FeelBlock(kind, bModel) ?? MakeBlock(kind); blockLooks[id] = look; }
                look.Root.position = WorldKit.ToWorld(cur.BuildingX[i], cur.BuildingY[i]);
                float yaw = BlockYaw(cur, i, kind == watcherKind);
                look.Root.rotation = Quaternion.Euler(0f, yaw, 0f);
                bool seen = FogRenderer.Revealed(cur, cur.BuildingX[i], cur.BuildingY[i]);
                if (look.Root.gameObject.activeSelf != seen) look.Root.gameObject.SetActive(seen);
                if (look.Feel)
                {
                    if (kind == gateKind)
                    {
                        bool open = cur.BuildingGateOpen[i];
                        if (look.Open != open)
                        {
                            look.Open = open;
                            if (look.Bar != null) look.Bar.localRotation = open ? Quaternion.Euler(0f, 0f, 75f) : Quaternion.identity;
                            Show(look.Shut, !open); Show(look.OpenBar, open); Show(look.LampShut, !open); Show(look.LampOpen, open);
                        }
                        if (open) GatesOpenDrawn++; else GatesShutDrawn++;
                    }
                    else if (kind == filterKind)
                    {
                        int item = cur.BuildingFilterItem[i], side = cur.BuildingFilterSide[i];
                        if (look.Arrow != null) look.Arrow.rotation = Quaternion.Euler(0f, side * 90f, 0f);
                        if (look.Side != side || item < 0)
                        {
                            look.Side = side;
                            // The side relative to the block's own front (+z): 90 its right (+x), 270 its left; straight on, no chute.
                            int rel = item < 0 ? 0 : ((side * 90 - Mathf.RoundToInt(yaw)) % 360 + 360) % 360;
                            Show(look.ChuteR, rel == 90); Show(look.ChuteL, rel == 270);
                        }
                        string name = item >= 0 && item < runner.Sim.ItemNames.Count ? runner.Sim.ItemNames[item] : null;
                        if (name != look.Item && look.Picture != null)
                        {
                            look.Item = name;
                            var tex = name != null ? Resources.Load<Texture2D>("Icons/Items/" + name) : null;
                            look.Picture.gameObject.SetActive(tex != null);
                            if (tex != null) look.Picture.GetComponent<Renderer>().sharedMaterial = WorldKit.Toon(Color.white, tex, 1f, new Color(0.6f, 0.6f, 0.6f));
                        }
                        FiltersDrawn++;
                    }
                    else
                    {
                        bool on = cur.BuildingSignalOn[i];
                        if (look.On != on) { look.On = on; Show(look.LampOn, on); Show(look.LampOff, !on); }
                        if (on) WatchersLitDrawn++; else WatchersDarkDrawn++;
                    }
                    continue;
                }
                if (kind == gateKind)
                {
                    bool open = cur.BuildingGateOpen[i];
                    if (look.Open != open)
                    {
                        look.Open = open;
                        look.Bar.localRotation = open ? Quaternion.Euler(0f, 0f, 75f) : Quaternion.identity;   // swung up about its end post
                        look.BarMesh.sharedMaterial = open ? barOpen : barShut;
                    }
                    if (open) GatesOpenDrawn++; else GatesShutDrawn++;
                }
                else if (kind == filterKind)
                {
                    int item = cur.BuildingFilterItem[i];
                    look.Arrow.rotation = Quaternion.Euler(0f, cur.BuildingFilterSide[i] * 90f, 0f);   // absolute side, not the block's turn
                    string name = item >= 0 && item < runner.Sim.ItemNames.Count ? runner.Sim.ItemNames[item] : null;
                    if (name != look.Item)
                    {
                        look.Item = name;
                        var tex = name != null ? Resources.Load<Texture2D>("Icons/Items/" + name) : null;
                        look.Picture.gameObject.SetActive(tex != null);
                        if (tex != null) look.Picture.GetComponent<Renderer>().sharedMaterial = WorldKit.Toon(Color.white, tex, 1f, new Color(0.6f, 0.6f, 0.6f));
                    }
                    var cam = Camera.main;
                    if (cam != null && look.Picture.gameObject.activeSelf) look.Picture.rotation = Quaternion.LookRotation(look.Picture.position - cam.transform.position);
                    FiltersDrawn++;
                }
                else
                {
                    bool on = cur.BuildingSignalOn[i];
                    if (look.On != on) { look.On = on; look.Lamp.GetComponent<Renderer>().sharedMaterial = on ? lampOn : lampOff; }
                    if (on) WatchersLitDrawn++; else WatchersDarkDrawn++;
                }
            }
            if (blockLooks.Count > blockSeen.Count)
            {
                var gone = new List<int>();
                foreach (var kv in blockLooks) if (!blockSeen.Contains(kv.Key)) gone.Add(kv.Key);
                foreach (var id in gone) { Destroy(blockLooks[id].Root.gameObject); blockLooks.Remove(id); }
            }
        }

        // feel's model, when it has its parts: switched in place. The filter's picture is a quad made on the sign's anchor.
        BlockLook FeelBlock(int kind, Transform model)
        {
            if (model == null) return null;
            Transform F(string n) => Deepest(model, n);
            var look = new BlockLook { Kind = kind, Model = model, Feel = true };
            if (kind == gateKind) { look.Bar = F("belt_gate_bar"); look.Shut = F("belt_gate_bar_shut"); look.OpenBar = F("belt_gate_bar_open"); look.LampShut = F("belt_gate_lamp_shut"); look.LampOpen = F("belt_gate_lamp_open"); if (look.Bar == null || look.Shut == null) return null; }
            else if (kind == filterKind)
            {
                look.Arrow = F("belt_filter_arrow"); look.ChuteL = F("belt_filter_chute_left"); look.ChuteR = F("belt_filter_chute_right");
                var anchor = F("belt_filter_picture");
                if (look.Arrow == null || anchor == null) return null;
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>());
                q.name = "filter item"; q.transform.SetParent(anchor, false); q.transform.localScale = Vector3.one * 0.5f;
                q.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // the board faces -z
                q.SetActive(false); look.Picture = q.transform;
            }
            else { look.LampOn = F("watcher_lamp_on"); look.LampOff = F("watcher_lamp_off"); if (look.LampOn == null || look.LampOff == null) return null; }
            look.Root = new GameObject("belt block (feel)").transform; look.Root.SetParent(transform, false);   // a holder, so the cleanup stays one rule
            return look;
        }

        BlockLook MakeBlock(int kind)
        {
            var look = new BlockLook { Kind = kind, Root = new GameObject("belt block").transform };
            look.Root.SetParent(transform, false);
            Transform Part(PrimitiveType type, string name, Vector3 at, Vector3 size, Material m, Transform parent = null)
            {
                var go = GameObject.CreatePrimitive(type);
                Destroy(go.GetComponent<Collider>());
                go.name = name;
                go.transform.SetParent(parent != null ? parent : look.Root, false);
                go.transform.localPosition = at; go.transform.localScale = size;
                go.GetComponent<Renderer>().sharedMaterial = m;
                return go.transform;
            }
            if (kind == gateKind)
            {
                // A post at one edge; the bar hangs from a pivot on it, across the belt (along x), 0.6 m up.
                Part(PrimitiveType.Cube, "gate post", new Vector3(-0.45f, 0.45f, 0f), new Vector3(0.12f, 0.9f, 0.12f), lampOff);
                var pivot = new GameObject("gate pivot").transform; pivot.SetParent(look.Root, false); pivot.localPosition = new Vector3(-0.45f, 0.65f, 0f);
                look.BarMesh = Part(PrimitiveType.Cube, "gate bar", new Vector3(0.45f, 0f, 0f), new Vector3(0.95f, 0.1f, 0.1f), barShut, pivot).GetComponent<Renderer>();
                look.Bar = pivot;
            }
            else if (kind == filterKind)
            {
                var arrow = new GameObject("filter arrow").transform; arrow.SetParent(look.Root, false); arrow.localPosition = new Vector3(0f, 0.62f, 0f);
                Part(PrimitiveType.Cube, "arrow shaft", new Vector3(0f, 0f, 0.1f), new Vector3(0.12f, 0.04f, 0.45f), arrowMat, arrow);
                var head = Part(PrimitiveType.Cube, "arrow head", new Vector3(0f, 0f, 0.38f), new Vector3(0.26f, 0.04f, 0.26f), arrowMat, arrow);
                head.localRotation = Quaternion.Euler(0f, 45f, 0f);
                look.Arrow = arrow;
                look.Picture = Part(PrimitiveType.Quad, "filter item", new Vector3(0f, 1.3f, 0f), new Vector3(0.6f, 0.6f, 0.6f), arrowMat);
                look.Picture.gameObject.SetActive(false);
            }
            else
            {
                Part(PrimitiveType.Cylinder, "lamp stem", new Vector3(0f, 0.7f, 0f), new Vector3(0.08f, 0.12f, 0.08f), lampOff);
                look.Lamp = Part(PrimitiveType.Sphere, "lamp", new Vector3(0f, 0.95f, 0f), new Vector3(0.32f, 0.32f, 0.32f), lampOff);
            }
            return look;
        }
    }
}
