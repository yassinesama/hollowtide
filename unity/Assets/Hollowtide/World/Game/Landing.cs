using UnityEngine;

namespace Hollowtide.World
{
    // What each kind of shot leaves where it lands (VFX brief 2a, 2c, 2e, 2f; sizes from there):
    // a burst, a mark on the ground that stays a while, a short flash of light.
    public static class Landing
    {
        // Fire (2a): a 2.5 m orange burst for 0.3 s, a 3 m scorch that fades over 4 s, an orange flash.
        public static void Fire(GroundMarks m, Vector3 at, WorldGame world, float radius = 1.5f)
        {
            float size = radius > 0.1f ? radius * 2f : 1.2f;   // a fire arrow (no splash) leaves a small scorch
            m.Spawn(GroundMarks.Kind.FireBurst, at, 0.6f, Mathf.Max(1.2f, size * 0.85f), 0.3f, 0.12f, 0.2f);
            m.Spawn(GroundMarks.Kind.Scorch, at, size, size, 4f, 0f, 3f);
            world.Flash(at, new Color(1f, 0.55f, 0.2f), 0.15f);
        }

        // Frost (2c): a ring spreading to the 2 m splash in 0.2 s, a white rime circle for the slow
        // time (2 s, fading over the last 0.5 s), four ice crystals standing in it, a pale blue flash.
        public static void Frost(GroundMarks m, Vector3 at, WorldGame world, float radius = 2f, float seconds = 2f)
        {
            float size = Mathf.Max(1f, radius * 2f), life = seconds > 0.1f ? seconds : 2f;
            m.Spawn(GroundMarks.Kind.FrostRing, at, 0.2f, size * 1.1f, 0.4f, 0.2f, 0.2f);
            m.Spawn(GroundMarks.Kind.Rime, at, size, size, life, 0f, 0.5f);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI / 2f + Random.Range(-0.5f, 0.5f), r = Random.Range(0.5f, 1.5f);
                m.Spawn(GroundMarks.Kind.Crystal, at + new Vector3(Mathf.Cos(a) * r * size / 4f, 0, Mathf.Sin(a) * r * size / 4f), 0.3f, 0.35f, life, 0.1f, 0.6f);
            }
            world.Flash(at, new Color(0.55f, 0.85f, 1f), 0.15f);
        }

        // Rock (2f): a dust ring to the 2.5 m splash for 0.5 s, five chips thrown out and falling,
        // a 1.5 m crack that fades over 3 s. The shake is the caller's (it knows the camera).
        public static void Rock(GroundMarks m, Vector3 at, WorldGame world, float radius = 2.5f)
        {
            m.Spawn(GroundMarks.Kind.DustRing, at, 0.5f, Mathf.Max(2f, radius * 2f), 0.5f, 0.3f, 0.3f);
            m.Spawn(GroundMarks.Kind.Crack, at, 1.5f, 1.5f, 3f, 0f, 2.5f);
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * 2f / 5f + Random.Range(-0.4f, 0.4f);
                m.Spawn(GroundMarks.Kind.Chip, at + Vector3.up * 0.3f, 0.22f, 0.22f, 0.4f, 0f, 0.15f, new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 3.5f, 2.5f);
            }
            world.Flash(at, new Color(1f, 0.85f, 0.6f), 0.1f);
        }

        // A runner climbing out of the rift mother: a purple ring and a burst.
        public static void Spawn(GroundMarks m, Vector3 at, WorldGame world)
        {
            m.Spawn(GroundMarks.Kind.SpawnRing, at, 0.3f, 2.4f, 0.45f, 0.25f, 0.2f);
            m.Spawn(GroundMarks.Kind.SpawnHole, at, 1.6f, 1.6f, 1.5f, 0f, 1f);
        }

        // Holy (2e): a warm ring growing from 0.5 m to 12 m across in 0.4 s, six light shafts on the
        // ring rising a metre while they fade, a gold flash at the tower for 0.3 s.
        public static void Holy(GroundMarks m, Vector3 at, WorldGame world)
        {
            m.Spawn(GroundMarks.Kind.HolyRing, at, 0.5f, 12f, 0.5f, 0.4f, 0.2f);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                m.Spawn(GroundMarks.Kind.HolyShaft, at + new Vector3(Mathf.Cos(a) * 4f, 0, Mathf.Sin(a) * 4f), 0.5f, 0.5f, 0.6f, 0f, 0.4f, default, 1.6f);
            }
            world.Flash(at, new Color(1f, 0.9f, 0.55f), 0.3f);
        }
    }
}
