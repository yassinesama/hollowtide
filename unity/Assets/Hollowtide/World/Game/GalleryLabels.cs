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
        const float FrameMargin = 1.15f;      // the frame is this much wider than the bays' box
        const float MetresPerDistance = 1.0f; // camera distance per metre of the box's longer side

        readonly List<(string text, Vector2 at, TextMesh mesh)> labels = new List<(string, Vector2, TextMesh)>();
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
                var go = new GameObject("gallery label " + text);
                go.transform.SetParent(host.transform, false);
                var mesh = go.AddComponent<TextMesh>();
                mesh.text = text; mesh.font = font; mesh.fontSize = 64; mesh.characterSize = 0.07f;
                mesh.anchor = TextAnchor.LowerCenter; mesh.alignment = TextAlignment.Center;
                mesh.color = new Color(1f, 0.95f, 0.75f);
                go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                me.labels.Add((text, at, mesh));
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

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            foreach (var (_, at, mesh) in labels)
            {
                mesh.transform.position = WorldKit.ToWorld(at.x, at.y, LabelHeight);
                mesh.transform.rotation = cam.transform.rotation;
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
            rig.Jump(WorldKit.ToWorld(middle.x, middle.y), distance);
        }
    }
}
