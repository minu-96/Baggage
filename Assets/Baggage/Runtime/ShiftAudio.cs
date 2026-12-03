using UnityEngine;

namespace Baggage
{
    public static class ShiftAudio
    {
        public static AudioClip Tone(string name, float duration, float frequency, float endFrequency)
        {
            const int rate = 16000;
            var samples = new float[Mathf.CeilToInt(rate * duration)];
            float phase = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / samples.Length;
                phase += 2 * Mathf.PI * Mathf.Lerp(frequency, endFrequency, t) / rate;
                samples[i] = 0.28f * Mathf.Sin(phase) * Mathf.Min(1f, Mathf.Min(t * 18f, (1f - t) * 12f));
            }
            var clip = AudioClip.Create(name, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
