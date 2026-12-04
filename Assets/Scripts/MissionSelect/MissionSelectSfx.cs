using UnityEngine;

// Synthesized placeholder SFX for the Mission Select scene (same approach as UISound: no audio files needed).
// MissionSelectController lets you override each clip with a real asset later.
public static class MissionSelectSfx
{
    private const int SampleRate = 44100;

    public static AudioClip Whoosh()
    {
        return NoiseSweep("MS_Whoosh", 0.55f, 500f, 3800f, 0.5f, 0f, 0f);
    }

    public static AudioClip CardSlide()
    {
        return NoiseSweep("MS_CardSlide", 0.38f, 3200f, 700f, 0.28f, 620f, 340f);
    }

    /// <summary>Seamless 1-second loop (all components are whole-Hz).</summary>
    public static AudioClip ChargeLoop()
    {
        int count = SampleRate;
        var data = new float[count];
        for (int i = 0; i < count; i++)
        {
            float t = (float)i / SampleRate;
            float tone = 0.35f * Mathf.Sin(2f * Mathf.PI * 110f * t)
                       + 0.22f * Mathf.Sin(2f * Mathf.PI * 220f * t)
                       + 0.12f * Mathf.Sin(2f * Mathf.PI * 330f * t);
            float trem = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 6f * t);
            data[i] = tone * trem * 0.6f;
        }
        var clip = AudioClip.Create("MS_ChargeLoop", count, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    public static AudioClip Warp()
    {
        float seconds = 1.6f;
        int count = Mathf.CeilToInt(SampleRate * seconds);
        var data = new float[count];
        var rng = new System.Random(11);
        double phase = 0.0;
        float lp = 0f;
        for (int i = 0; i < count; i++)
        {
            float t = (float)i / count;
            float hz = Mathf.Lerp(180f, 1900f, t * t);
            phase += 2.0 * System.Math.PI * hz / SampleRate;
            float tone = Mathf.Sin((float)phase) * 0.35f + Mathf.Sin((float)phase * 0.5f) * 0.2f;

            float cutoff = Mathf.Lerp(300f, 6500f, t);
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / SampleRate);
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += a * (noise - lp);

            float env = Mathf.Clamp01(t * 6f) * (t < 0.88f ? 1f : Mathf.Clamp01((1f - t) / 0.12f));
            data[i] = (tone + lp * 0.9f) * env * 0.55f;
        }
        var clip = AudioClip.Create("MS_Warp", count, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip NoiseSweep(string name, float seconds, float startCut, float endCut, float amp,
                                        float toneStart, float toneEnd)
    {
        int count = Mathf.CeilToInt(SampleRate * seconds);
        var data = new float[count];
        var rng = new System.Random(name.GetHashCode());
        float lp = 0f;
        double phase = 0.0;
        for (int i = 0; i < count; i++)
        {
            float t = (float)i / count;
            float cutoff = Mathf.Lerp(startCut, endCut, t);
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / SampleRate);
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += a * (noise - lp);

            float tone = 0f;
            if (toneStart > 0f)
            {
                phase += 2.0 * System.Math.PI * Mathf.Lerp(toneStart, toneEnd, t) / SampleRate;
                tone = Mathf.Sin((float)phase) * 0.25f;
            }

            float env = Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.6f));
            data[i] = (lp * 1.4f + tone) * env * amp;
        }
        var clip = AudioClip.Create(name, count, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
