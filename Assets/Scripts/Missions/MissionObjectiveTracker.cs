using SpaceGame.Prototype.UI;
using TMPro;
using UnityEngine;

// Phase 5, step 2a: HUD objective tracker. Read-only view of the active mission.
// Pulls live values from the existing objective checkers (ReachOrbitObjective,
// FlyToBodyObjective, CheckpointScanObjective) and MissionManager; nothing is
// duplicated or modified. Hidden when no mission is active.
public class MissionObjectiveTracker : MonoBehaviour
{
    [Header("UI references")]
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text objectiveText;
    [SerializeField] private TMP_Text detailText;
    [SerializeField] private TMP_Text timerText;
    [SerializeField] private UIProgressBar progressBar;

    [Header("Sources (auto-found if empty)")]
    [SerializeField] private ReachOrbitObjective reachOrbit;
    [SerializeField] private FlyToBodyObjective flyToBody;
    [SerializeField] private CheckpointScanObjective checkpointScan;

    private MissionManager manager;
    private UITheme theme;

    void Awake()
    {
        theme = UITheme.Current;
        if (panelRoot == null) panelRoot = gameObject;
        panelRoot.SetActive(false);
    }

    void OnEnable()
    {
        manager = MissionManager.Instance;
        if (manager == null) manager = FindFirstObjectByType<MissionManager>();
        if (manager == null) return;
        manager.OnMissionStarted += HandleStarted;
        manager.OnMissionCompleted += HandleEnded;
        manager.OnMissionFailed += HandleFailed;

        if (reachOrbit == null) reachOrbit = FindFirstObjectByType<ReachOrbitObjective>();
        if (flyToBody == null) flyToBody = FindFirstObjectByType<FlyToBodyObjective>();
        if (checkpointScan == null) checkpointScan = FindFirstObjectByType<CheckpointScanObjective>();
    }

    void OnDisable()
    {
        if (manager == null) return;
        manager.OnMissionStarted -= HandleStarted;
        manager.OnMissionCompleted -= HandleEnded;
        manager.OnMissionFailed -= HandleFailed;
    }

    void HandleStarted(OrbitMissionData m)
    {
        if (titleText != null) titleText.text = m.title.ToUpperInvariant();
        if (objectiveText != null) objectiveText.text = ObjectiveLine(m);
        if (progressBar != null)
        {
            progressBar.Value = 0f;
            if (theme != null) progressBar.SetColor(theme.primary);
        }
        panelRoot.SetActive(true);
    }

    void HandleEnded(OrbitMissionData m) { panelRoot.SetActive(false); }
    void HandleFailed(OrbitMissionData m, string reason) { panelRoot.SetActive(false); }

    void Update()
    {
        if (manager == null || !manager.IsActive) return;
        var m = manager.ActiveMission;

        float progress = 0f;
        string detail = "";

        switch (m.type)
        {
            case OrbitMissionType.ReachOrbit:
                if (reachOrbit != null)
                {
                    progress = reachOrbit.HoldProgress01;
                    if (reachOrbit.OrbitConditionMet)
                        detail = $"Orbit stable - hold {Mathf.CeilToInt(m.holdSeconds * (1f - progress))}s";
                    else if (reachOrbit.IsBound)
                        detail = $"Raise lowest point: {reachOrbit.PeriapsisAltitude:F1} / {m.minPeriapsisAltitude:F1}";
                    else
                        detail = "Orbit not bound yet";
                }
                break;

            case OrbitMissionType.FlyToBody:
                if (flyToBody != null && flyToBody.DistanceToTarget >= 0f)
                {
                    detail = $"Distance: {flyToBody.DistanceToTarget:F0}";
                    if (flyToBody.StartDistance > 0f)
                        progress = 1f - Mathf.Clamp01(flyToBody.DistanceToTarget / flyToBody.StartDistance);
                }
                break;

            case OrbitMissionType.CheckpointScan:
                if (checkpointScan != null && checkpointScan.RequiredCount > 0)
                {
                    progress = (float)checkpointScan.ScannedCount / checkpointScan.RequiredCount;
                    detail = $"Scanned {checkpointScan.ScannedCount} / {checkpointScan.RequiredCount}";
                }
                break;
        }

        if (progressBar != null) progressBar.Value = progress;
        if (detailText != null) detailText.text = detail;
        if (timerText != null) timerText.text = TimerLine(m);
    }

    string TimerLine(OrbitMissionData m)
    {
        if (m.timeLimit > 0f)
        {
            float left = Mathf.Max(0f, m.timeLimit - manager.ElapsedTime);
            if (timerText != null && theme != null)
                timerText.color = left <= 10f ? theme.danger : theme.textPrimary;
            return $"{FormatTime(left)} left";
        }
        return FormatTime(manager.ElapsedTime);
    }

    static string FormatTime(float seconds)
    {
        int s = Mathf.FloorToInt(seconds);
        return $"{s / 60}:{s % 60:00}";
    }

    static string ObjectiveLine(OrbitMissionData m)
    {
        switch (m.type)
        {
            case OrbitMissionType.ReachOrbit: return "Reach a stable orbit";
            case OrbitMissionType.FlyToBody: return $"Fly to {m.targetBodyName}";
            default: return "Scan the checkpoints";
        }
    }
}
