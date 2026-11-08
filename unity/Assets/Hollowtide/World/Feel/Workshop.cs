using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // A combiner or refiner at work: a forge or a mason gets a small wooden hammer on its roof. The hammer is read from the
    // sim's progress on the recipe: three blows, the last one landing as the item is made. It rests
    // raised when the building is idle. Items hop in from the sides and out of the giving side
    // (see WorkLayer), so two things go in and one comes out.
    public sealed class Workshop
    {
        const float RestAngle = 50f, RaisedAngle = 55f, Blows = 3f, Sharpness = 3f, SettleSpeed = 120f;
        const float InScale = 1f, HopSeconds = 0.35f;

        readonly Transform home, frame, arm;
        readonly Dictionary<string, int> sides = new Dictionary<string, int>();
        readonly float roof;
        // How far from the middle an item starts or lands: the building's edge, its half width.
        readonly float edge;
        float angle = RestAngle;

        public Transform Home => home;

        // Only things that are struck get the hammer: the forge and the mason. A kiln bakes, a pot maker
        // shapes, and so on, so those only get the items hopping in and out.
        static readonly HashSet<string> Struck = new HashSet<string> { "forge", "mason" };
        // Makers whose whole pass world draws itself (the sawmill's bundle rides through the blade and
        // splits): no hops here, or the item would show twice. World says each one before it lands.
        static readonly HashSet<string> DrawnByWorld = new HashSet<string> { "sawmill" };
        readonly bool hops;

        public Workshop(Transform building, float half, string kind)
        {
            home = building;
            edge = half > 0f ? half : 1f;
            roof = WorldKit.Bounds(building).max.y - building.position.y;
            hops = !DrawnByWorld.Contains(kind);
            if (!Struck.Contains(kind)) return;
            var wood = WorldKit.Toon(new Color(0.45f, 0.3f, 0.18f), null, 2f);
            var iron = WorldKit.Toon(new Color(0.58f, 0.6f, 0.64f), null, 2f);
            frame = new GameObject("hammer").transform;
            frame.SetParent(building, false);
            frame.localPosition = Vector3.up * roof;
            var pivot = frame.position + Vector3.up * 0.22f;
            WorldKit.Box(frame, frame.position + Vector3.up * 0.11f, frame.rotation, new Vector3(0.1f, 0.22f, 0.1f), wood);
            WorldKit.Box(frame, frame.position + frame.right * 0.42f + Vector3.up * 0.05f, frame.rotation, new Vector3(0.3f, 0.1f, 0.3f), iron);
            arm = new GameObject("arm").transform;
            arm.SetParent(frame, false);
            arm.position = pivot;
            WorldKit.Box(arm, pivot + frame.right * 0.25f, frame.rotation, new Vector3(0.55f, 0.07f, 0.07f), wood);
            WorldKit.Box(arm, pivot + frame.right * 0.47f, frame.rotation, new Vector3(0.16f, 0.2f, 0.2f), iron);
        }

        public void Tick(in FeelHooks.Worksite site)
        {
            if (arm == null) return;
            if (site.Stall == "")
                angle = RaisedAngle * (1f - Mathf.Pow(Mathf.Abs(Mathf.Cos(Mathf.PI * Blows * site.Progress)), Sharpness));
            else
                angle = Mathf.MoveTowards(angle, RestAngle, SettleSpeed * Time.deltaTime);
            arm.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        // An item in: each kind of item keeps its own side, the sides the building takes from.
        public void TakeIn(ItemHops hops, string item, Vector3 at)
        {
            if (!this.hops) return;
            if (!sides.TryGetValue(item, out int side)) { side = sides.Count % 3; sides[item] = side; }
            var from = side == 0 ? home.forward : side == 1 ? -home.forward : -home.right;
            hops.Add(item, at + from * edge + Vector3.up * 0.3f, at + Vector3.up * roof, HopSeconds, InScale, InScale * 0.5f);
        }

        // An item out, toward the giving side.
        public void GiveOut(ItemHops hops, string item, Vector3 at)
        {
            if (this.hops) hops.Add(item, at + Vector3.up * roof, at + home.right * edge + Vector3.up * 0.3f, HopSeconds, InScale * 0.5f, InScale);
        }

        public void Remove() { if (frame != null) Object.Destroy(frame.gameObject); }
    }
}
