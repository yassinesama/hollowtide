using UnityEngine;

namespace Hollowtide.World
{
    // Seasons you see (design, 10 Nov, "do all of the animation"): in winter snow falls round the camera's view; in
    // autumn orange leaves drift down. World turns the ground white and the trees orange (its own materials) and puts
    // the snow on buildings, walls and units (WorldToon); this adds only what falls. All from FeelHooks.Season, so a
    // season change shows at once. The white slab on each roof is gone (13 Nov, Yassine: "why during the winter all
    // building have a roof. I don't like that").
    public sealed class SeasonLooks
    {
        const int Flakes = 260, Leaves = 70;
        const float Box = 22f, Top = 9f;

        readonly InstancedBatch snow, leaves;
        readonly Vector3[] flake = new Vector3[Flakes], leaf = new Vector3[Leaves];
        readonly float[] leafSeed = new float[Leaves];

        public SeasonLooks(Transform parent)
        {
            snow = new InstancedBatch(WorldKit.Primitive(PrimitiveType.Cube), WorldKit.Flat(new Color(0.95f, 0.97f, 1f)), false);
            leaves = new InstancedBatch(WorldKit.Primitive(PrimitiveType.Cube), WorldKit.Flat(new Color(0.92f, 0.45f, 0.12f)), false);
            var r = new System.Random(11);
            for (int i = 0; i < Flakes; i++) flake[i] = new Vector3((float)r.NextDouble() * Box, (float)r.NextDouble() * Top, (float)r.NextDouble() * Box);
            for (int i = 0; i < Leaves; i++) { leaf[i] = new Vector3((float)r.NextDouble() * Box, (float)r.NextDouble() * Top, (float)r.NextDouble() * Box); leafSeed[i] = (float)r.NextDouble() * 10f; }
        }

        public void Show(Rect view, float dt)
        {
            string season = FeelHooks.Season ?? "";
            bool winter = season == "winter", autumn = season == "autumn";
            // Round the middle of what the camera sees, wrapped in a box that follows it, so nothing pops.
            var mid = new Vector3(view.center.x, 0f, view.center.y);
            float ground = WorldKit.ToWorld(mid.x, mid.z).y;
            var corner = mid - new Vector3(Box / 2f, 0f, Box / 2f);
            if (winter)
            {
                snow.Clear();
                for (int i = 0; i < Flakes; i++)
                {
                    var f = flake[i];
                    f.y -= 1.1f * dt;
                    f.x += 0.25f * dt * Mathf.Sin(i + Time.time * 0.7f);
                    if (f.y < 0f) f.y += Top;
                    flake[i] = f;
                    var at = new Vector3(corner.x + Mathf.Repeat(f.x - corner.x, Box), ground + f.y, corner.z + Mathf.Repeat(f.z - corner.z, Box));
                    snow.Add(Matrix4x4.TRS(at, Quaternion.identity, Vector3.one * 0.05f));
                }
                snow.Draw();
            }
            if (autumn)
            {
                leaves.Clear();
                for (int i = 0; i < Leaves; i++)
                {
                    var l = leaf[i];
                    float s = leafSeed[i];
                    l.y -= 0.7f * dt;
                    l.x += 0.6f * dt * Mathf.Sin(s + Time.time * 1.3f);
                    l.z += 0.3f * dt;
                    if (l.y < 0f) l.y += Top;
                    leaf[i] = l;
                    var at = new Vector3(corner.x + Mathf.Repeat(l.x - corner.x, Box), ground + l.y, corner.z + Mathf.Repeat(l.z - corner.z, Box));
                    var turn = Quaternion.Euler(Time.time * 90f + s * 36f, s * 50f, Mathf.Sin(Time.time * 2f + s) * 40f);
                    leaves.Add(Matrix4x4.TRS(at, turn, new Vector3(0.12f, 0.012f, 0.08f)));
                }
                leaves.Draw();
            }
        }

        // Nothing settles any more (the caps went on 13 Nov); kept so WorkLayer's call stays as it is.
        public void Clear() { }
    }
}
