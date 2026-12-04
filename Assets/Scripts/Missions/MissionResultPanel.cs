using System.Collections;
using SpaceGame.Prototype.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Phase 5, step 3: mission complete / failed screen.
// Listens to MissionManager events (does not change them), shows a banner, the rewards
// (or the fail reason), rank progress, a "what you learned" card and a Continue button.
// Rewards are read from the mission data; the panel opens a moment after the event so
// MissionRewardPayout has already updated XP/rank when the rank bar is drawn.
public class MissionResultPanel : MonoBehaviour
{
    [Header("UI references")]
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private TMP_Text bannerText;
    [SerializeField] private TMP_Text missionNameText;
    [SerializeField] private TMP_Text reasonText;
    [SerializeField] private TMP_Text rewardText;
    [SerializeField] private TMP_Text timeText;
    [SerializeField] private TMP_Text rankText;
    [SerializeField] private UIProgressBar rankBar;
    [SerializeField] private TMP_Text lessonText;
    [SerializeField] private Button continueButton;

    [Header("Timing")]
    [SerializeField] private float showDelay = 0.5f;

    private MissionManager manager;
    private UITheme theme;
    private Coroutine pending;

    public bool IsOpen => panelRoot != null && panelRoot.activeSelf;

    void Awake()
    {
        theme = UITheme.Current;
        if (panelRoot == null) panelRoot = gameObject;
        panelRoot.SetActive(false);
        if (continueButton != null) continueButton.onClick.AddListener(Hide);
    }

    void OnEnable()
    {
        manager = MissionManager.Instance;
        if (manager == null) manager = FindFirstObjectByType<MissionManager>();
        if (manager == null) return;
        manager.OnMissionCompleted += HandleCompleted;
        manager.OnMissionFailed += HandleFailed;
        manager.OnMissionStarted += HandleStarted;
    }

    void OnDisable()
    {
        if (manager == null) return;
        manager.OnMissionCompleted -= HandleCompleted;
        manager.OnMissionFailed -= HandleFailed;
        manager.OnMissionStarted -= HandleStarted;
    }

    void HandleStarted(OrbitMissionData m)
    {
        if (pending != null) { StopCoroutine(pending); pending = null; }
        Hide();
    }

    void HandleCompleted(OrbitMissionData m)
    {
        float t = manager != null ? manager.ElapsedTime : 0f;
        Restart(ShowAfterDelay(m, true, null, t));
    }

    void HandleFailed(OrbitMissionData m, string reason)
    {
        float t = manager != null ? manager.ElapsedTime : 0f;
        Restart(ShowAfterDelay(m, false, reason, t));
    }

    void Restart(IEnumerator routine)
    {
        if (pending != null) StopCoroutine(pending);
        pending = StartCoroutine(routine);
    }

    IEnumerator ShowAfterDelay(OrbitMissionData m, bool success, string reason, float elapsed)
    {
        yield return new WaitForSecondsRealtime(showDelay);
        pending = null;
        Populate(m, success, reason, elapsed);
        panelRoot.SetActive(true);
    }

    public void Hide()
    {
        if (panelRoot != null) panelRoot.SetActive(false);
    }

    void Populate(OrbitMissionData m, bool success, string reason, float elapsed)
    {
        Color good = theme != null ? theme.success : Color.green;
        Color bad = theme != null ? theme.danger : Color.red;
        Color soft = theme != null ? theme.textSecondary : Color.gray;

        if (bannerText != null)
        {
            bannerText.text = success ? "MISSION COMPLETE" : "MISSION FAILED";
            bannerText.color = success ? good : bad;
        }
        if (missionNameText != null) missionNameText.text = m.title.ToUpperInvariant();

        if (reasonText != null)
        {
            reasonText.gameObject.SetActive(!success);
            if (!success) { reasonText.text = string.IsNullOrEmpty(reason) ? "Mission failed" : reason; reasonText.color = bad; }
        }

        if (rewardText != null)
        {
            // Show what was really paid (replays pay less); fall back to the listed reward.
            bool paid = MissionRewardPayout.LastMission == m;
            int shownCredits = paid ? MissionRewardPayout.LastCredits : m.creditReward;
            int shownXp = paid ? MissionRewardPayout.LastXP : m.xpReward;
            string replayTag = paid && MissionRewardPayout.LastWasReplay ? "  (replay)" : "";
            rewardText.text = success ? $"+{shownCredits} credits    +{shownXp} XP{replayTag}" : "No reward this time";
            rewardText.color = success ? good : soft;
        }
        if (timeText != null) timeText.text = $"Time {FormatTime(elapsed)}";

        var progress = PlayerProgress.Instance;
        if (rankText != null)
        {
            if (progress == null) rankText.text = "";
            else rankText.text = progress.IsMaxRank
                ? $"RANK: {progress.RankName.ToUpperInvariant()} (MAX)"
                : $"RANK: {progress.RankName.ToUpperInvariant()}   -   {progress.XPToNextRank} XP to next";
        }
        if (rankBar != null)
        {
            rankBar.gameObject.SetActive(progress != null);
            if (progress != null)
            {
                rankBar.Value = progress.RankProgress01;
                if (theme != null) rankBar.SetColor(theme.primary);
            }
        }

        if (lessonText != null) lessonText.text = Lesson(m, success, reason);
    }

    static string Lesson(OrbitMissionData m, bool success, string reason)
    {
        if (!success && !string.IsNullOrEmpty(reason))
        {
            string r = reason.ToLowerInvariant();
            if (r.Contains("fuel"))
                return "Fuel is limited. Burn only when it changes your orbit, then coast: in space you keep moving without thrust.";
            if (r.Contains("crash") || r.Contains("collid") || r.Contains("impact"))
                return "Your lowest point (periapsis) was too low. Raise it with a burn at your highest point so the orbit clears the surface.";
            if (r.Contains("time"))
                return "Plan the route before you burn. Fewer, well-timed burns beat constant thrusting.";
        }

        switch (m.type)
        {
            case OrbitMissionType.ReachOrbit:
                return success
                    ? "An orbit is a fall you keep missing. Enough sideways speed keeps your lowest point above the surface."
                    : "To stay up you need sideways speed, not just height. Raise your lowest point until the orbit is stable.";
            case OrbitMissionType.FlyToBody:
                return success
                    ? "Planets keep moving along their own orbits. Aiming where the target will be saves fuel."
                    : "Aim where the target is going, not where it is now, and coast between burns.";
            default:
                return success
                    ? "Scanning takes time on target. Slow down near a checkpoint so you can stay inside its range."
                    : "Fast flybys miss scans. Slow down near each checkpoint and hold position until it completes.";
        }
    }

    static string FormatTime(float seconds)
    {
        int s = Mathf.FloorToInt(seconds);
        return $"{s / 60}:{s % 60:00}";
    }
}
