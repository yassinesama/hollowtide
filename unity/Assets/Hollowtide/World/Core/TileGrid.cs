using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // A faint grid in build mode: thin lines on the tile edges, about 6 m round the ghost (at least three tiles), and
    // nothing in hero mode. Lines lie on the ground, instanced, drawn only while a tool is in hand.
    public sealed class TileGrid : MonoBehaviour
    {
        const float ReachMetres = 6f;
        const float Line = 0.04f, Lift = 0.03f;
        InstancedBatch lines;

        // at: the point under the ghost, or null when no tool is in hand.
        public void Show(Vector2? at)
        {
            if (at == null) return;
            lines ??= new InstancedBatch(WorldKit.Primitive(PrimitiveType.Cube), WorldKit.Flat(new Color(0.46f, 0.66f, 0.34f, 1f)), false);
            lines.Clear();
            var c = RealSim.SnapTile(at.Value);
            float tile = RenderSnapshot.TileSize;
            int reach = Mathf.Max(3, Mathf.CeilToInt(ReachMetres / tile));
            float half = (reach + 0.5f) * tile;
            // Each line in one-tile pieces, each at the ground under its own middle (11 Nov: one long bar at the height
            // under its middle floated over the valley floor and the ramps near a cliff).
            int pieces = reach * 2 + 1;
            for (int k = 0; k <= reach * 2 + 1; k++)
            {
                float edge = -half + k * tile;
                for (int q = 0; q < pieces; q++)
                {
                    float along = -half + (q + 0.5f) * tile;
                    lines.Add(Matrix4x4.TRS(WorldKit.ToWorld(c.x + edge, c.y + along, Lift), Quaternion.identity, new Vector3(Line, 0.01f, tile)));
                    lines.Add(Matrix4x4.TRS(WorldKit.ToWorld(c.x + along, c.y + edge, Lift), Quaternion.identity, new Vector3(tile, 0.01f, Line)));
                }
            }
            lines.Draw();
        }
    }
}
