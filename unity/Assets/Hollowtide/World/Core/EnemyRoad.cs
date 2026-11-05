using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // The enemies' road in build mode: one faint dash on each tile centre from the rift to the core,
    // pointing along the road, so the player sees where to build. Lies on the ground under the fog,
    // so it never shows what has not been seen. Nothing in hero mode.
    public sealed class EnemyRoad : MonoBehaviour
    {
        const float Length = 0.8f, Width = 0.16f, Lift = 0.04f;
        static readonly Color Colour = new Color(0.72f, 0.22f, 0.16f, 0.6f);
        InstancedBatch dashes;
        IReadOnlyList<IReadOnlyList<Vector2>> shown;

        // roads: one list of tile centres per seen rift, in order, a new object when they change. Drawn only while on.
        public void Show(IReadOnlyList<IReadOnlyList<Vector2>> roads, bool on)
        {
            if (!on || roads == null || roads.Count == 0) return;
            dashes ??= new InstancedBatch(WorldKit.Primitive(PrimitiveType.Cube), WorldKit.Flat(Colour), false);
            if (!ReferenceEquals(roads, shown))
            {
                shown = roads;
                dashes.Clear();
                foreach (var tiles in roads)
                    for (int i = 0; i + 1 < tiles.Count; i++)
                    {
                        var way = tiles[i + 1] - tiles[i];
                        if (way.sqrMagnitude < 0.0001f) continue;
                        var turn = Quaternion.LookRotation(new Vector3(way.x, 0f, way.y));
                        dashes.Add(Matrix4x4.TRS(WorldKit.ToWorld(tiles[i].x, tiles[i].y, Lift), turn, new Vector3(Width, 0.01f, Length)));
                    }
            }
            dashes.Draw();
        }
    }
}
