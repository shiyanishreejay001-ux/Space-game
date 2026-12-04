using UnityEngine;

/// <summary>
/// Calm looping ambient pad for the Main Menu. The project ships no music, so a seamless
/// 24-second loop (Am - F - C - G pads with a slow shimmer) is synthesized once at start.
/// Assign a real clip to "overrideClip" to replace it. Volume follows GameSettings via
/// AudioListener.volume; this component only controls its own relative level and fade-in.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class MenuMusic : MonoBehaviour
{
    [SerializeField] private AudioClip overrideClip;
    [Range(0f, 1f)] [SerializeField] private float volume = 0.35f;
    [SerializeField] private float fadeInSeconds = 2.5f;

    private const int SampleRate = 44100;
    private const float SegmentSeconds = 6f;
    private const float NoteSeconds = 9f;   // overlaps the next chord for a smooth crossfade

    private AudioSource source;
    private float fade;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 0f;
        source.volume = 0f;
        source.clip = overrideClip != null ? overrideClip : BuildAmbientLoop();
    }

    private void Start()
    {
        source.Play();
    }

    private void Update()
    {
        if (fadeInSeconds <= 0f) { source.volume = volume; return; }
        fade = Mathf.MoveTowards(fade, 1f, Time.unscaledDeltaTime / fadeInSeconds);
        source.volume = volume * fade;
    }

    private static AudioClip BuildAmbientLoop()
    {
        // Chords as frequencies (Hz): Am, F, C, G (low, spacious voicings).
        float[][] chords =
        {
            new[] { 110.00f, 164.81f, 220.00f, 261.63f },
            new[] {  87.31f, 130.81f, 174.61f, 261.63f },
            new[] {  98.00f, 130.81f, 196.00f, 329.63f },
            new[] {  98.00f, 146.83f, 196.00f, 246.94f },
        };

        int total = Mathf.RoundToInt(SampleRate * SegmentSeconds * chords.Length);
        int segLen = Mathf.RoundToInt(SampleRate * SegmentSeconds);
        int noteLen = Mathf.RoundToInt(SampleRate * NoteSeconds);
        var data = new float[total];

        for (int s = 0; s < chords.Length; s++)
        {
            foreach (float hz in chords[s])
            {
                for (int j = 0; j < noteLen; j++)
                {
                    float x = (float)j / noteLen;
                    float env = Mathf.Sin(Mathf.PI * x);
                    env *= env;                                  // smooth swell, zero at both ends
                    float t = (float)j / SampleRate;
                    float shimmer = 1f + 0.003f * Mathf.Sin(2f * Mathf.PI * 0.3f * t);
                    float ph = 2f * Mathf.PI * hz * shimmer * t;
                    float v = Mathf.Sin(ph) + 0.35f * Mathf.Sin(ph * 2f) + 0.12f * Mathf.Sin(ph * 3f);
                    data[(s * segLen + j) % total] += v * env * 0.05f;   // wraps => seamless loop
                }
            }
        }

        float peak = 0.0001f;
        for (int i = 0; i < total; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
        float norm = 0.8f / peak;
        for (int i = 0; i < total; i++) data[i] *= norm;

        var clip = AudioClip.Create("MenuAmbientLoop", total, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
