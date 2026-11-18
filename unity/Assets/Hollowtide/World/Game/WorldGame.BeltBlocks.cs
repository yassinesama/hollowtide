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
        sealed class BlockLook { public Transform Root, Bar, Arrow, Picture, Lamp; public Renderer BarMesh; public int Kind; public string Item; public bool? Open, On; }
        readonly Dictionary<int, BlockLook> blockLooks = new Dictionary<int, BlockLook>();
        readonly HashSet<int> blockSeen = new HashSet<int>();
        Material barShut, barOpen, arrowMat, lampOn, lampOff;
        int gateKind = -2, filterKind = -2, watcherKind = -2;
        public int GatesOpenDrawn, GatesShutDrawn, FiltersDrawn, WatchersLitDrawn, WatchersDarkDrawn;

        void BeltBlocks(RenderSnapshot cur)
        {
            if (cur == null) return;
            if (gateKind == -2)
            {
                var names = runner.Sim.BuildingNames; gateKind = filterKind = watcherKind = -1;
                for (int k = 0; k < names.Count; k++) { if (names[k] == "belt_gate") gateKind = k; if (names[k] == "belt_filter") filterKind = k; if (names[k] == "watcher") watcherKind = k; }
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
                if (!blockLooks.TryGetValue(id, out var look) || look.Kind != kind) { if (look != null) Destroy(look.Root.gameObject); look = MakeBlock(kind); blockLooks[id] = look; }
                look.Root.position = WorldKit.ToWorld(cur.BuildingX[i], cur.BuildingY[i]);
                look.Root.rotation = Quaternion.Euler(0f, cur.BuildingRotation[i], 0f);
                bool seen = FogRenderer.Revealed(cur, cur.BuildingX[i], cur.BuildingY[i]);
                if (look.Root.gameObject.activeSelf != seen) look.Root.gameObject.SetActive(seen);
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
