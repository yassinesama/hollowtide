using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // FTT-424 (his order 27 Nov: a review map with every building, opened in the web build): the test gallery map lists its bays under "gallery"
    // in its map file (kind, label, pos). This draws each label above its bay, facing the camera, and frames the whole gallery once at the start;
    // the camera stays free after that. Any map with a "gallery" list gets it, no kind is named here.
    public sealed class GalleryLabels : MonoBehaviour
    {
        const float LabelHeight = 4.5f;       // metres above the ground at the bay's middle
        const float FrameMargin = 1.5f;       // the frame is this much wider than the bays' box: room for the top strip and the Tonight panel above, the build bar and the hero panel below, the last name beside the minimap
        const float LowerBy = 0.03f;          // the box sits this share of its side lower on the screen: the top HUD is a little taller than the bottom one
        const float MetresPerDistance = 1.0f; // camera distance per metre of the box's longer side

        // FTT-455 (his picture: the names were tiny white text, unreadable at the starting camera): each name stands on a dark plate and is kept
        // PixelHeight tall on the screen whatever the camera distance, but never wider than its bay (the picture: neighbours ran into each other).
        const float PixelHeight = 26f, PlatePad = 0.25f, WidthShare = 0.9f;   // PlatePad: the plate's margin, in text heights

        sealed class Label { public string text; public Vector2 at; public TextMesh mesh; public float lineHeight, textWidth, maxWidth; public Transform plate; }
        readonly List<Label> labels = new List<Label>();
        CameraRig rig;
        bool framed;

        /// <summary>Adds the labels to this world when the run's map has a gallery; does nothing otherwise.</summary>
        public static void For(GameObject host, string mapName, CameraRig rig)
        {
            var bays = Bays(mapName);
            if (bays.Count == 0) return;
            var me = host.AddComponent<GalleryLabels>();
            me.rig = rig;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            foreach (var (text, at) in bays)
            {
                // A name may be no wider than 90% of the gap to the nearest other bay, so neighbours never run into each other.
                float gap = float.MaxValue;
                foreach (var (_, other) in bays) if (other != at) gap = Mathf.Min(gap, Vector2.Distance(at, other));
                var go = new GameObject("gallery label " + text);
                go.transform.SetParent(host.transform, false);
                var mesh = go.AddComponent<TextMesh>();
                mesh.text = Wrapped(text); mesh.font = font; mesh.fontSize = 64; mesh.characterSize = 0.07f;
                mesh.anchor = TextAnchor.LowerCenter; mesh.alignment = TextAlignment.Center;
                mesh.color = new Color(1f, 0.95f, 0.75f);
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = font.material;
                me.labels.Add(new Label { text = text, at = at, mesh = mesh, maxWidth = gap * WidthShare });
            }
        }

        /// <summary>The gallery's bays of a map ("maps/test-gallery"): the label and the middle of each; empty when the map has none.</summary>
        public static List<(string text, Vector2 at)> Bays(string mapName)
        {
            var found = new List<(string, Vector2)>();
            var row = ContentSource.Map(mapName);   // the rules' typed row: its Gallery list is read there, not here
            if (row != null) foreach (var bay in row.Gallery) found.Add((bay.Label, new Vector2(bay.X, bay.Y)));
            return found;
        }

        /// <summary>The box round all the bays, widened by the frame margin: its middle and its longer side in metres.</summary>
        public static (Vector2 middle, float side) Box(IList<(string text, Vector2 at)> bays)
        {
            var lo = new Vector2(float.MaxValue, float.MaxValue); var hi = new Vector2(float.MinValue, float.MinValue);
            foreach (var (_, at) in bays) { lo = Vector2.Min(lo, at); hi = Vector2.Max(hi, at); }
            var size = hi - lo;
            return ((lo + hi) * 0.5f, Mathf.Max(size.x, size.y) * FrameMargin);
        }

        // A long name on two lines (at its first space), so it fits a bay's width at a bigger size.
        const int WrapFrom = 10;
        static string Wrapped(string text)
        {
            int cut = text.IndexOf(' ');
            return text.Length > WrapFrom && cut > 0 ? text.Substring(0, cut) + "\n" + text.Substring(cut + 1) : text;
        }

        // Once the text has a size: a dark plate behind it, a little wider and taller than the words. False while the size is still unknown.
        static bool AddPlate(Label l)
        {
            var size = l.mesh.GetComponent<MeshRenderer>().localBounds.size;   // the text's own size before any scaling
            if (size.y < 0.001f) return false;
            float h = size.y;
            l.lineHeight = h; l.textWidth = size.x + h * PlatePad * 2f;   // with the plate's margin
            var plate = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(plate.GetComponent<Collider>());
            plate.name = "gallery plate " + l.text;
            plate.transform.SetParent(l.mesh.transform, false);
            // The text is anchored at its lower middle, so the plate is centred half a height above the anchor, a hair behind the text.
            plate.transform.localPosition = new Vector3(0f, h * 0.5f, 0.02f);
            plate.transform.localScale = new Vector3(size.x + h * PlatePad * 2f, h * (1f + PlatePad * 2f), 1f);
            var mat = new Material(Shader.Find("Sprites/Default")) { color = new Color(0.05f, 0.05f, 0.07f, 0.85f), renderQueue = 2990 };
            plate.GetComponent<MeshRenderer>().sharedMaterial = mat;
            l.plate = plate.transform;
            return true;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            foreach (var l in labels)
            {
                if (l.plate == null && !AddPlate(l)) continue;   // the text's mesh is built a frame after it is made
                var t = l.mesh.transform;
                t.position = WorldKit.ToWorld(l.at.x, l.at.y, LabelHeight);
                t.rotation = cam.transform.rotation;
                // Metres one screen pixel spans at the label, then the scale that makes the text PixelHeight pixels tall, capped so it is no wider than its bay.
                float metresPerPixel = cam.orthographic ? 2f * cam.orthographicSize / Screen.height
                    : 2f * Vector3.Distance(cam.transform.position, t.position) * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Screen.height;
                float fit = PixelHeight * metresPerPixel / l.lineHeight;   // tall enough to read, but never wider than its bay
                t.localScale = Vector3.one * Mathf.Min(fit, l.maxWidth / l.textWidth);
            }
            if (!framed && rig != null) Frame();
        }

        // Once: the camera over the middle of the bays, far enough back for the whole box, its limits widened to allow it.
        void Frame()
        {
            framed = true;
            var bays = new List<(string, Vector2)>();
            foreach (var l in labels) bays.Add((l.text, l.at));
            var (middle, side) = Box(bays);
            float distance = side * MetresPerDistance;
            rig.MaxDistance = Mathf.Max(rig.MaxDistance, distance * 1.3f);
            rig.Bounds = new Rect(middle.x - side, middle.y - side, side * 2f, side * 2f);
            rig.Jump(WorldKit.ToWorld(middle.x, middle.y + side * LowerBy), distance);   // aiming further north puts the bays lower on the screen
        }
    }
}
