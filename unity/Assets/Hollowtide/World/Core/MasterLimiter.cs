using UnityEngine;

namespace Hollowtide.World
{
    // 19 Nov (sound, the exploder's boom: three booms within half a second, each near -1 dB, add up to 4.5 dB over full scale and
    // crackle): a soft limiter on everything the listener hears. Ceiling -1 dB (0.891); it turns down at once when a sample would go
    // over (instant attack) and comes back over about 0.15 s. Sits on the AudioListener's GameObject, after every source is mixed.
    [RequireComponent(typeof(AudioListener))]
    public sealed class MasterLimiter : MonoBehaviour
    {
        public float Ceiling = 0.891f;        // -1 dB
        public float ReleaseSeconds = 0.15f;
        float gain = 1f, releasePerSample;
        public static float LowestGain = 1f;  // the deepest it turned down since it was last read (checks)

        void Awake() { releasePerSample = 1f / Mathf.Max(1f, ReleaseSeconds * AudioSettings.outputSampleRate); }

        void OnAudioFilterRead(float[] data, int channels)
        {
            for (int i = 0; i < data.Length; i += channels)
            {
                float peak = 0f;
                for (int c = 0; c < channels; c++) { float a = Mathf.Abs(data[i + c]); if (a > peak) peak = a; }
                float want = peak * gain > Ceiling ? Ceiling / peak : 1f;   // the gain that keeps this sample at the ceiling
                gain = want < gain ? want : Mathf.Min(want, gain + releasePerSample);
                for (int c = 0; c < channels; c++) data[i + c] *= gain;
                if (gain < LowestGain) LowestGain = gain;
            }
        }
    }
}
