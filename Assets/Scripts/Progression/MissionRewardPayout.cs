using System.Collections.Generic;
using UnityEngine;

// Phase 4, step 2: pays the mission's credit and XP reward when it completes.
// Listens to MissionManager.OnMissionCompleted; failed missions pay nothing.
//
// Phase 7 balance addition: repeating a mission you have already cleared pays
// replayMultiplier of the listed reward (default 50%), so replaying the easiest mission is not
// the best way to earn credits. Set replayMultiplier to 1 to turn this off. The cleared list is
// in memory only (like the wallet and XP), so it resets when the game restarts.
public class MissionRewardPayout : MonoBehaviour
{
    [Tooltip("Share of the listed reward paid when the mission was already cleared before (1 = full pay, replay reduction off).")]
    [Range(0f, 1f)] [SerializeField] private float replayMultiplier = 0.5f;

    // What the last payout actually gave, so the result screen can show the real numbers.
    public static OrbitMissionData LastMission { get; private set; }
    public static int LastCredits { get; private set; }
    public static int LastXP { get; private set; }
    public static bool LastWasReplay { get; private set; }

    private static readonly HashSet<OrbitMissionData> cleared = new HashSet<OrbitMissionData>();

    private MissionManager manager;

    void OnEnable()
    {
        manager = MissionManager.Instance;
        if (manager == null) manager = FindFirstObjectByType<MissionManager>();
        if (manager != null) manager.OnMissionCompleted += HandleCompleted;
    }

    void OnDisable()
    {
        if (manager != null) manager.OnMissionCompleted -= HandleCompleted;
    }

    void HandleCompleted(OrbitMissionData m)
    {
        var wallet = PlayerWallet.Instance;
        var progress = PlayerProgress.Instance;
        if (wallet == null || progress == null)
        {
            Debug.LogWarning("[Reward] PlayerWallet or PlayerProgress missing; reward not paid.");
            return;
        }

        bool replay = !cleared.Add(m);
        float k = replay ? replayMultiplier : 1f;
        int credits = Mathf.RoundToInt(m.creditReward * k);
        int xp = Mathf.RoundToInt(m.xpReward * k);

        LastMission = m;
        LastCredits = credits;
        LastXP = xp;
        LastWasReplay = replay;

        Debug.Log($"[Reward] Paying '{m.title}'{(replay ? " (replay)" : "")}: {credits} credits, {xp} XP");
        wallet.AddCredits(credits);
        progress.AddXP(xp);
    }
}
