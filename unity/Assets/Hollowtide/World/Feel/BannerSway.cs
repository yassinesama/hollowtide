using UnityEngine;

namespace Hollowtide.World
{
    // The status banners swing a little in the wind (shift-feel, for world's BuildingLights.Sway): about
    // 4 degrees toward and away from the camera, one swing every 2.5 s, each building at its own point of
    // the swing so a row of banners never moves as one. On game time: still on pause, quicker at 2x.
    public static class BannerSway
    {
        const float MostDegrees = 4f, SwingSeconds = 2.5f;
        static float clock;

        public static void Tick() => clock += Time.deltaTime * FeelHooks.GameSpeed;

        public static float Angle(int building)
        {
            // A fixed spread from the id (Knuth's multiplier), so the same building keeps its point.
            float phase = (unchecked((uint)building * 2654435761u) % 1000u) / 1000f;
            float swing = Mathf.Sin((clock / SwingSeconds + phase) * Mathf.PI * 2f);
            // A second, smaller wave so it does not read as a metronome.
            float flutter = Mathf.Sin((clock / (SwingSeconds * 0.37f) + phase * 3f) * Mathf.PI * 2f);
            return MostDegrees * (0.8f * swing + 0.2f * flutter);
        }
    }
}
