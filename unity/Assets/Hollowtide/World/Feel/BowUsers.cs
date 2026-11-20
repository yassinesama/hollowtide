using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // The hero and our archer units shoot the crossbow with a visible reload, aim and shot each time (design, 11 Nov),
    // through CrossbowShot on their upper body. World builds them and puts the crossbow in their right hand
    // (UnitLook.AttachCrossbow, before HeroMade or UnitMade); feel only finds it. Only the shot is told (HeroShot,
    // UnitShot), so each shot plays the release and then reloads and aims for the next at once. The time between shots
    // is the hero's 0.6 s (1.6 a second), and for a unit the gap between its last two shots, at most 2 s.
    public sealed class BowUsers
    {
        const float HeroCycle = 0.6f, MaxCycle = 2f;

        sealed class User { public CrossbowShot Bow; public float LastShot = -99f; }

        CrossbowShot hero;
        readonly Dictionary<int, User> units = new Dictionary<int, User>();
        float now;

        public BowUsers()
        {
            FeelHooks.HeroMade += HeroMade;
            FeelHooks.HeroShot += HeroShot;
            FeelHooks.UnitMade += UnitMade;
            FeelHooks.UnitGone += UnitGone;
            FeelHooks.UnitShot += UnitShot;
            if (FeelHooks.HeroModel != null) HeroMade(FeelHooks.HeroModel);
        }

        public void Dispose()
        {
            FeelHooks.HeroMade -= HeroMade;
            FeelHooks.HeroShot -= HeroShot;
            FeelHooks.UnitMade -= UnitMade;
            FeelHooks.UnitGone -= UnitGone;
            FeelHooks.UnitShot -= UnitShot;
            Clear();
        }

        void HeroMade(Transform model)
        {
            hero?.Stop();
            hero = model != null ? CrossbowShot.Attach(model, model.GetComponentInChildren<Animation>(true), CrossbowShot.Model()) : null;
            if (hero != null) { hero.AutoReload = true; hero.Cycle = HeroCycle; }
        }

        // Each shot also says where he aims, so the torso turns that way (CrossbowShot.Twist). Held a little over a cycle, so a
        // steady shooter stays turned between shots and lets go soon after the last one.
        const float AimHold = 1.2f;

        void HeroShot(Vector3 from, Vector3 dir) { if (hero != null) { hero.Shot(now); hero.AimAt(from + dir * 12f, AimHold); } FeelClips.Event("hero_shot"); }
        void UnitMade(int id, string kind, Transform model, Animation anim)
        {
            if (LookTable.Unit(kind)?.Bow != true) return;   // only a soldier whose look says it carries the bow
            if (units.TryGetValue(id, out var old)) old.Bow?.Stop();
            var bow = CrossbowShot.Attach(model, anim, CrossbowShot.Model());
            if (bow == null) { units.Remove(id); return; }
            bow.AutoReload = true; bow.Cycle = 1f;
            units[id] = new User { Bow = bow };
        }

        void UnitGone(int id) { if (units.TryGetValue(id, out var u)) { u.Bow?.Stop(); units.Remove(id); } AimLegs.Forget(id); }

        void UnitShot(int id, Vector3 from, Vector3 dir)
        {
            if (!units.TryGetValue(id, out var u)) return;
            float gap = now - u.LastShot;
            if (gap > 0.2f && gap < MaxCycle) u.Bow.Cycle = gap;
            u.LastShot = now;
            u.Bow.Shot(now);
            u.Bow.AimAt(from + dir * 12f, Mathf.Max(AimHold, u.Bow.Cycle + 0.2f));
            FeelClips.Event("unit_shot");   // a test run's -clipevent unit_shot records the archer's own shot, not a tower's
        }

        // Each frame after the bodies' own clips are set (LateUpdate).
        public void Tick()
        {
            now += Time.deltaTime * Mathf.Max(1, FeelHooks.GameSpeed);
            // After the Animation has posed the bodies this frame: the clip for the next, the push on this one.
            if (hero != null && FeelHooks.HeroWeapon != 1) { hero.Tick(now); hero.Push(Time.deltaTime); }   // HeroLook shows the crossbow; the sword lets the arms go
            else hero?.Release();
            foreach (var u in units.Values) { u.Bow?.Tick(now); u.Bow?.Push(Time.deltaTime); }
        }

        public void Clear()
        {
            foreach (var u in units.Values) u.Bow?.Stop();
            units.Clear();
        }
    }
}
