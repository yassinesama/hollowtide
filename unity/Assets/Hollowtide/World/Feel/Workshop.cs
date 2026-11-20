using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // A combiner or refiner at work, for a maker no pass draws through: items hop in from the sides and
    // out of the giving side (see WorkLayer), so two things go in and one comes out. A maker the pass
    // draws (MakerPass: the item rides straight through the machine) gets no hops, or it would show
    // twice; the sawmill never does, world or the pass always draws it. The old roof hammer is gone: the
    // oak forge and mason move their own hammer and wheel (OakMotion).
    public sealed class Workshop
    {
        const float InScale = 1f, HopSeconds = 0.35f;

        readonly Transform home;
        readonly string kind;
        readonly Dictionary<string, int> sides = new Dictionary<string, int>();
        readonly float roof;
        // How far from the middle an item starts or lands: the building's edge, its half width.
        readonly float edge;

        public Transform Home => home;

        public Workshop(Transform building, float half, string kind)
        {
            home = building;
            this.kind = kind;
            edge = half > 0f ? half : 1f;
            roof = WorldKit.Bounds(building).max.y - building.position.y;
        }

        // Asked at every hop: the pass may start after this workshop was made.
        bool Hops => !FeelKinds.Is(kind, "maker", "saw") && !MakerPass.Draws(kind);

        // An item in: each kind of item keeps its own side, the sides the building takes from.
        public void TakeIn(ItemHops hops, string item, Vector3 at)
        {
            if (!Hops) return;
            if (!sides.TryGetValue(item, out int side)) { side = sides.Count % 3; sides[item] = side; }
            var from = side == 0 ? home.forward : side == 1 ? -home.forward : -home.right;
            hops.Add(item, at + from * edge + Vector3.up * 0.3f, at + Vector3.up * roof, HopSeconds, InScale, InScale * 0.5f);
        }

        // An item out, toward the giving side.
        public void GiveOut(ItemHops hops, string item, Vector3 at)
        {
            if (Hops) hops.Add(item, at + Vector3.up * roof, at + home.right * edge + Vector3.up * 0.3f, HopSeconds, InScale * 0.5f, InScale);
        }

        public void Remove() { }
    }
}
