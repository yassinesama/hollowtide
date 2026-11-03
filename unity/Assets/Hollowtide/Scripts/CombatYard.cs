using System;
using UnityEngine;

namespace Hollowtide
{
    // The training yard, same steps and numbers as the Godot combat_yard.gd.
    // Mage lane: fireball from the staff tip at a Runner, explosion, flinch, every fourth hit the
    // Runner collapses into bones and pulls itself back together.
    // Archer lane: crossbow bolt in an arc at an Armoured husk, who blocks it with the shield.
    public class CombatYard : MonoBehaviour
    {
        // Unity's camera looks from the other side, so the lanes sit at the same x and z as Godot.
        static readonly Vector3 MageAt = new Vector3(-10, 0, 8), MageAim = new Vector3(-3.5f, 0, 8);
        static readonly Vector3 ArcherAt = new Vector3(-10, 0, -8), ArcherAim = new Vector3(-3, 0, -8);
        const float MageCycle = 2.4f, ArcherCycle = 2.2f;

        public event Action FireballHit, BoltHit;
        CastMember mage, dummy, archer, husk;
        Transform staff;
        Vector3 staffTip;
        GameObject boltModel;
        float mt = MageCycle - 0.3f, mageWait, dummyT = 9f, dummyPush, at = ArcherCycle - 0.6f, huskT = 9f, huskPush;
        bool mFired, aFired;
        int hits;

        public void Begin(CastMember m, CastMember d, CastMember a, CastMember h)
        {
            mage = m; dummy = d; archer = a; husk = h;
            foreach (var c in new[] { m, d, a, h }) c.Wander = false;
            m.transform.position = MageAt; d.transform.position = MageAim;
            a.transform.position = ArcherAt; h.transform.position = ArcherAim;
            m.Face(MageAim - MageAt, 1f, 100f); d.Face(MageAt - MageAim, 1f, 100f);
            a.Face(ArcherAim - ArcherAt, 1f, 100f); h.Face(ArcherAt - ArcherAim, 1f, 100f);
            h.Play("Blocking");
            staff = m.FindPart("2H_Staff");
            staffTip = staff != null ? Effects.WeaponTip(staff) : Vector3.zero;
            boltModel = Resources.Load<GameObject>("Props/arrow");
            CastMember.Avoid.Add(((MageAt + MageAim) / 2f, 4.6f));
            CastMember.Avoid.Add(((ArcherAt + ArcherAim) / 2f, 4.8f));
        }

        void Update()
        {
            if (mage == null) return;
            MageLane(Time.deltaTime);
            ArcherLane(Time.deltaTime);
        }

        void MageLane(float dt)
        {
            dummyT += dt;
            dummyPush = Mathf.MoveTowards(dummyPush, 0f, dt * 0.9f);
            dummy.transform.position = MageAim + (MageAim - MageAt).normalized * dummyPush;
            if (dummyT > 0.8f && dummyT < 1f && dummy.CurrentAnim.StartsWith("Hit")) dummy.Play("Idle", 0.25f);
            if (mageWait > 0f)
            {
                mageWait -= dt;
                if (mageWait <= 2.7f && dummy.CurrentAnim == "Death_C_Skeletons") dummy.Play("Death_C_Skeletons_Resurrect", 0.1f);
                if (mageWait <= 0f) dummy.Play("Idle", 0.3f);
                return;
            }
            mt += dt;
            if (mt >= MageCycle) { mt = 0f; mFired = false; mage.Play("Spellcast_Shoot", 0.15f, 1f, true); }
            if (!mFired && mt >= 0.42f)
            {
                mFired = true;
                var fb = new GameObject("fireball").AddComponent<Fireball>();
                fb.transform.position = staff != null ? staff.TransformPoint(staffTip) : mage.transform.position + Vector3.up * 1.3f;
                fb.Setup(dummy.transform.position + Vector3.up, OnFireballHit);
            }
            if (mt >= 0.95f && mage.CurrentAnim == "Spellcast_Shoot") mage.Play("Idle", 0.25f);
        }

        void OnFireballHit(Vector3 p)
        {
            Effects.Burst(p, 26, new Color(0.95f, 0.25f, 0.04f), 4f, 0.6f, 0.65f, 0.9f);
            Effects.Burst(p, 10, new Color(1f, 0.75f, 0.15f), 6f, 0.16f, 0.4f);
            Effects.Burst(p + Vector3.up * 0.3f, 6, new Color(0.25f, 0.22f, 0.2f, 0.8f), 1.2f, 0.6f, 1.1f, 1.2f);
            Effects.Flash(p, new Color(1f, 0.55f, 0.2f), 2.5f, 5f);
            dummy.Flash();
            FireballHit?.Invoke();
            hits++;
            dummyT = 0f;
            if (hits % 4 == 0) { dummy.Play("Death_C_Skeletons", 0.08f); mageWait = 4.9f; dummyPush = 0.7f; }
            else { dummy.Play(hits % 2 == 1 ? "Hit_A" : "Hit_B", 0.08f, 1f, true); dummyPush = 0.45f; }
        }

        void ArcherLane(float dt)
        {
            at += dt;
            huskT += dt;
            huskPush = Mathf.MoveTowards(huskPush, 0f, dt * 0.6f);
            husk.transform.position = ArcherAim + (ArcherAim - ArcherAt).normalized * huskPush;
            if (huskT > 0.9f && husk.CurrentAnim == "Block_Hit") husk.Play("Blocking", 0.25f);
            if (at >= ArcherCycle) { at = 0f; aFired = false; archer.Play("1H_Ranged_Shoot", 0.1f, 1f, true); }
            if (!aFired && at >= 0.28f)
            {
                aFired = true;
                var fwd = (ArcherAim - ArcherAt).normalized;
                var from = ArcherAt + fwd * 0.7f + Vector3.up * 1.25f;
                var to = husk.transform.position - fwd * 0.45f + Vector3.up;
                new GameObject("bolt").AddComponent<Bolt>().Setup(from, to, boltModel, OnBoltHit);
            }
            if (at >= 1.07f && archer.CurrentAnim == "1H_Ranged_Shoot") archer.Play("1H_Ranged_Reload", 0.15f);
        }

        void OnBoltHit(Vector3 p)
        {
            Effects.Burst(p, 12, new Color(1f, 0.75f, 0.2f), 3.5f, 0.13f, 0.35f);
            Effects.Flash(p, new Color(1f, 0.9f, 0.7f), 2f, 3f);
            husk.Play("Block_Hit", 0.08f, 1f, true);
            BoltHit?.Invoke();
            huskT = 0f;
            huskPush = 0.15f;
        }
    }
}
