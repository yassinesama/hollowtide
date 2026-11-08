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
            float half = (reach + 0.5f) * tile, length = half * 2f;
            for (int k = 0; k <= reach * 2 + 1; k++)
            {
                float edge = -half + k * tile;
                lines.Add(Matrix4x4.TRS(WorldKit.ToWorld(c.x + edge, c.y, Lift), Quaternion.identity, new Vector3(Line, 0.01f, length)));
                lines.Add(Matrix4x4.TRS(WorldKit.ToWorld(c.x, c.y + edge, Lift), Quaternion.identity, new Vector3(length, 0.01f, Line)));
            }
            lines.Draw();
        }
    }
}
