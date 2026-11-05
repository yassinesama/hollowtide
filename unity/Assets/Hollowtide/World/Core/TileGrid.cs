using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // A faint grid in build mode: thin lines on the tile edges, three tiles round the ghost, and
    // nothing in hero mode. Lines lie on the ground, instanced, drawn only while a tool is in hand.
    public sealed class TileGrid : MonoBehaviour
    {
        const int Reach = 3;
        const float Line = 0.04f, Lift = 0.03f;
        InstancedBatch lines;

        // at: the point under the ghost, or null when no tool is in hand.
        public void Show(Vector2? at)
        {
            if (at == null) return;
            lines ??= new InstancedBatch(WorldKit.Primitive(PrimitiveType.Cube), WorldKit.Flat(new Color(0.46f, 0.66f, 0.34f, 1f)), false);
            lines.Clear();
            var c = RealSim.SnapTile(at.Value);
            float tile = RenderSnapshot.TileSize, half = (Reach + 0.5f) * tile, length = half * 2f;
            for (int k = 0; k <= Reach * 2 + 1; k++)
            {
                float edge = -half + k * tile;
                lines.Add(Matrix4x4.TRS(WorldKit.ToWorld(c.x + edge, c.y, Lift), Quaternion.identity, new Vector3(Line, 0.01f, length)));
                lines.Add(Matrix4x4.TRS(WorldKit.ToWorld(c.x, c.y + edge, Lift), Quaternion.identity, new Vector3(length, 0.01f, Line)));
            }
            lines.Draw();
        }
    }
}
