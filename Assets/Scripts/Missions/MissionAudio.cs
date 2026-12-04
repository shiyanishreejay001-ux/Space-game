using UnityEngine;

// Phase 7, sub-task 2: audio feedback for the mission loop. Purely additive and read-only:
// it listens to the same events MissionFeedback uses (plus PlayerProgress.OnRankUp) and plays
// short sounds. The project ships no mission audio, so the sounds are synthesized once at
// runtime (same approach as UISound). Assign the Override* clips later to swap in real audio.
// Plays through its own AudioSource, which ignores timeScale (the world is frozen while the
// result / shop screens are open) and respects the master volume (AudioListener.volume).
public class MissionAudio : MonoBehaviour
{
    [Header("Optional real clips (leave empty to use the built-in synthesized sounds)")]
    [SerializeField] private AudioClip successClip;
    [SerializeField] private AudioClip failClip;
    [SerializeField] private AudioClip purchaseClip;
    [SerializeField] private AudioClip rankUpClip;

    [Header("Volume")]
    [Range(0f, 1f)] [SerializeField] private float volume = 0.8f;

    private const int SampleRate = 44100;

    private MissionManager manager;
    private ShipUpgrades upgrades;
    private PlayerProgress progress;
    private AudioSource source;

    private AudioClip successBuilt, failBuilt, purchaseBuilt, rankUpBuilt;

    void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.ignoreListenerPause = true;
    }

    void OnEnable()
    {
        manager = MissionManager.Instance != null ? MissionManager.Instance : FindFirstObjectByType<MissionManager>();
        if (manager != null)
        {
            manager.OnMissionCompleted += HandleCompleted;
            manager.OnMissionFailed += HandleFailed;
        }
        SubscribeLate();
    }

    void OnDisable()
    {
        if (manager != null)
        {
            manager.OnMissionCompleted -= HandleCompleted;
            manager.OnMissionFailed -= HandleFailed;
        }
        if (upgrades != null) upgrades.OnUpgradePurchased -= HandlePurchased;
        if (progress != null) progress.OnRankUp -= HandleRankUp;
        upgrades = null;
        progress = null;
    }

    void Start() { SubscribeLate(); }

    // ShipUpgrades / PlayerProgress may not exist yet when this enables on first scene entry.
    void SubscribeLate()
    {
        if (upgrades == null && ShipUpgrades.Instance != null)
        {
            upgrades = ShipUpgrades.Instance;
            upgrades.OnUpgradePurchased += HandlePurchased;
        }
        if (progress == null && PlayerProgress.Instance != null)
        {
            progress = PlayerProgress.Instance;
            progress.OnRankUp += HandleRankUp;
        }
    }

    void HandleCompleted(OrbitMissionData m)
    {
        if (successBuilt == null) successBuilt = BuildSequence("Mission_Success", new[] { 523.25f, 659.25f, 783.99f }, 0.11f, 0.4f);
        Play(successClip != null ? successClip : successBuilt);
    }

    void HandleFailed(OrbitMissionData m, string reason)
    {
        if (failBuilt == null) failBuilt = BuildSequence("Mission_Fail", new[] { 311.13f, 233.08f }, 0.18f, 0.4f);
        Play(failClip != null ? failClip : failBuilt);
    }

    void HandlePurchased(ShipUpgradeType t, int level)
    {
        if (purchaseBuilt == null) purchaseBuilt = BuildSequence("Upgrade_Purchase", new[] { 880f, 1318.5f }, 0.07f, 0.35f);
        Play(purchaseClip != null ? purchaseClip : purchaseBuilt);
    }

    void HandleRankUp(int rankIndex, string rankName)
    {
        if (rankUpBuilt == null) rankUpBuilt = BuildSequence("Rank_Up", new[] { 659.25f, 783.99f, 987.77f, 1318.5f }, 0.09f, 0.4f);
        Play(rankUpClip != null ? rankUpClip : rankUpBuilt);
    }

    void Play(AudioClip clip)
    {
        if (clip == null || source == null) return;
        // Pitch/PlayOneShot are unaffected by Time.timeScale, so this works on the frozen result screen.
        source.PlayOneShot(clip, volume);
    }

    // A short chime: each frequency plays for noteSeconds back to back, with a soft attack and decay.
    static AudioClip BuildSequence(string clipName, float[] freqs, float noteSeconds, float amplitude)
    {
        int perNote = Mathf.CeilToInt(SampleRate * noteSeconds);
        int tail = Mathf.CeilToInt(SampleRate * 0.12f);
        int total = perNote * freqs.Length + tail;
        var data = new float[total];
        float attackSamples = SampleRate * 0.004f;

        for (int n = 0; n < freqs.Length; n++)
        {
            double phase = 0.0;
            int start = n * perNote;
            int len = perNote + tail; // let each note ring slightly into the next
            for (int i = 0; i < len && start + i < total; i++)
            {
                float t = (float)i / len;
                phase += 2.0 * System.Math.PI * freqs[n] / SampleRate;
                float attack = Mathf.Min(1f, i / attackSamples);
                float decay = (1f - t) * (1f - t);
                float tone = Mathf.Sin((float)phase) + 0.25f * Mathf.Sin((float)phase * 2f);
                data[start + i] += tone * attack * decay * amplitude;
            }
        }

        for (int i = 0; i < total; i++) data[i] = Mathf.Clamp(data[i], -1f, 1f);

        var clip = AudioClip.Create(clipName, total, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
