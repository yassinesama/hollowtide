using UnityEngine;

namespace Hollowtide.World
{
    // 19 Nov (sound, the exploder's boom: three booms within half a second, each near -1 dB, add up to 4.5 dB over full scale and
    // crackle): a soft limiter on everything the listener hears. Ceiling -1 dB (0.891). It looks 2 ms ahead (the sound is delayed by
    // that much) and eases its turn-down over those 2 ms, so a big low boom gets no click from a gain jumping on one sample (sound's
    // page renders it the same way); it comes back over about 0.15 s. Sits on the AudioListener's GameObject, after every source.
    [RequireComponent(typeof(AudioListener))]
    public sealed class MasterLimiter : MonoBehaviour
    {
        public float Ceiling = 0.891f;          // -1 dB
        public float ReleaseSeconds = 0.15f, LookaheadSeconds = 0.002f;
        float gain = 1f, releasePerSample;
        int ahead;                                // lookahead in samples
        float[] ring; int ringAt, ringChannels;  // the delayed sound, frame by frame
        float[] peaks;                            // each delayed frame's loudest channel
        public static float LowestGain = 1f;    // the deepest it turned down (checks)

        void Awake()
        {
            int rate = AudioSettings.outputSampleRate;
            releasePerSample = 1f / Mathf.Max(1f, ReleaseSeconds * rate);
            ahead = Mathf.Max(1, Mathf.RoundToInt(LookaheadSeconds * rate));
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (ring == null || ringChannels != channels) { ring = new float[(ahead + 1) * channels]; peaks = new float[ahead + 1]; ringChannels = channels; ringAt = 0; }
            int frames = data.Length / channels;
            for (int f = 0; f < frames; f++)
            {
                int i = f * channels;
                // In: this frame goes into the ring; out: the frame from 2 ms ago comes back, turned down as needed.
                float peak = 0f;
                for (int c = 0; c < channels; c++) { float a = Mathf.Abs(data[i + c]); if (a > peak) peak = a; }
                int slot = ringAt;
                for (int c = 0; c < channels; c++) { float d = ring[slot * channels + c]; ring[slot * channels + c] = data[i + c]; data[i + c] = d; }
                peaks[slot] = peak;
                ringAt = (ringAt + 1) % (ahead + 1);
                // The loudest frame anywhere in the next 2 ms decides the gain wanted now.
                float most = 0f;
                for (int k = 0; k <= ahead; k++) if (peaks[k] > most) most = peaks[k];
                float want = most > Ceiling ? Ceiling / most : 1f;
                if (want < gain) gain = Mathf.Max(want, gain - (gain - want) / ahead * 1.5f);   // eased down over the lookahead
                else gain = Mathf.Min(want, gain + releasePerSample);
                for (int c = 0; c < channels; c++) data[i + c] *= gain;
                if (gain < LowestGain) LowestGain = gain;
            }
        }
    }
}
