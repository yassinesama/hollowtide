using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // The volley tower's moving parts and the stake trap's fire (17 Nov). World draws the volley's twelve arrows and swaps its
    // strings; feel turns the swivel toward the sim's target, snaps the release bar on FeelHooks.VolleyLoosed and lets it ease back,
    // turns the winch while the sim's reload fills, and on VolleyLanded raises dust across the landing circle. A burning stake
    // trap (FeelHooks.StakeBurnStart and StakeBurnEnd) keeps flames, smoke and embers going along it until it stops.
    // Design's rule (14 Nov): nothing made per event. The flames, smoke, embers and dust are the pooled puffs.
    public sealed partial class CreatureMotion
    {
        const float ReleaseKick = 14f, ReleaseBack = 0.5f, WinchTurnsPerReload = 2f, VolleyTurnSpeed = 120f;
        const float StakeFlameEvery = 0.09f, StakeSmokeEvery = 0.3f, StakeSpread = 0.6f;
        const int VolleyDustPuffs = 7;

        sealed class Volley { public int Id; public Transform Root; public Part Swivel, Release, Winch; public float Yaw, LooseAt = -99f, Radius = 1.5f, Wound, LastReload = 1f; }
        readonly Dictionary<int, Volley> volleys = new Dictionary<int, Volley>();
        readonly HashSet<int> volleySeen = new HashSet<int>();
        readonly List<int> volleyGone = new List<int>();
        sealed class StakeFire { public Vector3 From, To; public float NextFlame, NextSmoke; }
        readonly Dictionary<int, StakeFire> stakeFires = new Dictionary<int, StakeFire>();

        void HookVolleys(bool on)
        {
            if (on) { FeelHooks.VolleyLoosed += VolleyLoosed; FeelHooks.VolleyLanded += VolleyLanded; FeelHooks.StakeBurnStart += StakeBurnStart; FeelHooks.StakeBurnRow += StakeBurnRow; FeelHooks.StakeBurnEnd += StakeBurnEnd; }
            else { FeelHooks.VolleyLoosed -= VolleyLoosed; FeelHooks.VolleyLanded -= VolleyLanded; FeelHooks.StakeBurnStart -= StakeBurnStart; FeelHooks.StakeBurnRow -= StakeBurnRow; FeelHooks.StakeBurnEnd -= StakeBurnEnd; }
        }

        void ClearVolleys() { volleys.Clear(); stakeFires.Clear(); }

        void VolleyLoosed(int tower, Vector3 land, float radius, float seconds)
        {
            if (!volleys.TryGetValue(tower, out var v)) return;
            v.LooseAt = now;
            v.Radius = Mathf.Max(0.5f, radius * 0.75f);   // world spreads the arrows over three quarters of the circle
        }

        void VolleyLanded(int tower, Vector3 spot)
        {
            if (!FeelHooks.InSight(spot.x, spot.z)) return;
            float r = volleys.TryGetValue(tower, out var v) ? v.Radius : 1.1f;
            for (int i = 0; i < VolleyDustPuffs; i++)
            {
                float a = i * 2.39996f + Random.value, d = r * Mathf.Sqrt((i + 0.5f) / VolleyDustPuffs);
                dust.Spawn(spot + new Vector3(Mathf.Cos(a) * d, 0.05f, Mathf.Sin(a) * d));
            }
        }

        // The middle first; world's StakeBurnRow right after gives the first and last tile centres, so the fire runs the whole row.
        void StakeBurnStart(int trap, Vector3 at) => stakeFires[trap] = new StakeFire { From = at, To = at, NextFlame = now, NextSmoke = now };
        void StakeBurnRow(int trap, Vector3 from, Vector3 to) { if (stakeFires.TryGetValue(trap, out var f)) { f.From = from; f.To = to; } }
        void StakeBurnEnd(int trap) => stakeFires.Remove(trap);

        void Volleys(float dt)
        {
            volleySeen.Clear();
            var stores = FeelHooks.Stores;
            for (int i = 0; i < stores.Count; i++)
            {
                var st = stores[i];
                if (st.Wrecked || !FeelKinds.Is(st.Kind, "crew", "volley")) continue;
                var root = FeelHooks.Building(st.BuildingId);
                if (root == null) continue;
                if (!volleys.TryGetValue(st.BuildingId, out var v) || v.Root != root) volleys[st.BuildingId] = v = BindVolley(st.BuildingId, root);
                volleySeen.Add(st.BuildingId);
                // Aim: the swivel turns toward what the sim's tower aims at; the rack is built leant back, so no pitch.
                if (v.Swivel != null && FeelHooks.TowerTargetAt(v.Id, out var aim))
                {
                    var lt = v.Swivel.T.parent.InverseTransformPoint(aim) - v.Swivel.P0;
                    if (new Vector2(lt.x, lt.z).sqrMagnitude > 0.01f) v.Yaw = Mathf.MoveTowardsAngle(v.Yaw, Mathf.Atan2(lt.x, lt.z) * Mathf.Rad2Deg, VolleyTurnSpeed * dt);
                }
                Turn(v.Swivel, Ry(v.Yaw));
                // The release bar snaps over at the loose and eases back.
                float since = now - v.LooseAt;
                Turn(v.Release, Rx(since < 0f ? 0f : ReleaseKick * (1f - Smooth(since / ReleaseBack))));
                // The winch turns while the reload fills (0 just shot, 1 loaded): two turns per reload.
                float r01 = FeelHooks.Reload(v.Id);
                if (r01 > v.LastReload) v.Wound += (r01 - v.LastReload) * WinchTurnsPerReload * 360f;
                v.LastReload = r01;
                Turn(v.Winch, Rx(-v.Wound));
            }
            volleyGone.Clear();
            foreach (var id in volleys.Keys) if (!volleySeen.Contains(id)) volleyGone.Add(id);
            foreach (var id in volleyGone) volleys.Remove(id);

            foreach (var f in stakeFires.Values)
            {
                var mid = (f.From + f.To) * 0.5f;
                if (!FeelHooks.InSight(mid.x, mid.z)) continue;
                Vector3 Spot(float up) => Vector3.Lerp(f.From, f.To, Random.value) + new Vector3(Random.Range(-StakeSpread, StakeSpread), up, Random.Range(-StakeSpread, StakeSpread));
                if (now >= f.NextFlame) { fire.Spawn(Spot(0.25f)); if (Random.value < 0.35f) embers.Spawn(Spot(0.5f)); f.NextFlame = now + StakeFlameEvery; }
                if (now >= f.NextSmoke) { smoke.Spawn(Spot(0.7f)); f.NextSmoke = now + StakeSmokeEvery; }
            }
        }

        Volley BindVolley(int id, Transform root)
        {
            Part F(string n) { var t = Oak.Find(root, "volley_tower_" + n); return t == null ? null : new Part { T = t, R0 = t.localRotation, P0 = t.localPosition, S0 = t.localScale }; }
            return new Volley { Id = id, Root = root, Swivel = F("swivel"), Release = F("release"), Winch = F("winch"), LastReload = FeelHooks.Reload(id) };
        }
    }
}
