using UnityEngine;

namespace Hollowtide.UI
{
    // The square a building is marked and clicked by (17 Nov, Yassine on the main base: "why doesn't it automatically use the
    // size of the building?"): the larger of its footprint in the game and its drawn model, measured by the world each ask
    // (BuildingRenderer.Footprint), centred on the drawn middle when the drawn one is bigger.
    public static class BuildingBox
    {
        // Building id to its drawn side and middle in map metres (size 0: unknown). Set by the world (MainBoot).
        public static System.Func<int, (float size, Vector2 centre)> Drawn;

        public static (Vector2 centre, float side) Of(int id, Vector2 pos, float rowSize)
        {
            if (Drawn != null && id != 0)
            {
                var d = Drawn(id);
                if (d.size > rowSize) return (d.centre, d.size);
            }
            return (pos, rowSize);
        }

        public static bool Holds(Vector2 centre, float side, Vector2 p) => Mathf.Abs(p.x - centre.x) <= side / 2f && Mathf.Abs(p.y - centre.y) <= side / 2f;
    }
}
