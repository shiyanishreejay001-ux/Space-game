using UnityEngine;

// Phase 3, step 4: completes a CheckpointScan mission. The ship must stay within
// 'tolerance' of a MissionCheckpoint for 'scanSeconds' to scan it; the mission
// completes when 'targetCount' checkpoints are scanned (0 = all in the scene).
// Read-only: nothing is moved or modified except the checkpoint markers' own state.
public class CheckpointScanObjective : MonoBehaviour
{
    private MissionManager manager;
    private Rigidbody ship;
    private MissionCheckpoint[] checkpoints = new MissionCheckpoint[0];

    /// <summary>Checkpoints scanned so far in the active mission. For the Phase 5 HUD tracker.</summary>
    public int ScannedCount { get; private set; }
    /// <summary>Checkpoints required by the active mission.</summary>
    public int RequiredCount { get; private set; }

    void OnEnable()
    {
        manager = MissionManager.Instance;
        if (manager == null) manager = FindFirstObjectByType<MissionManager>();
        if (manager != null) manager.OnMissionStarted += HandleStarted;
    }

    void OnDisable()
    {
        if (manager != null) manager.OnMissionStarted -= HandleStarted;
    }

    void HandleStarted(OrbitMissionData m)
    {
        ScannedCount = 0;
        RequiredCount = 0;
        if (m.type != OrbitMissionType.CheckpointScan) return;

        checkpoints = FindObjectsByType<MissionCheckpoint>(FindObjectsSortMode.None);
        foreach (var c in checkpoints) c.ResetScan();
        RequiredCount = m.targetCount > 0 ? Mathf.Min(m.targetCount, checkpoints.Length) : checkpoints.Length;

        if (checkpoints.Length == 0)
            Debug.LogWarning("[Mission] CheckpointScan mission started but no MissionCheckpoint objects exist in the scene.");
        else
            Debug.Log($"[Mission] Scan {RequiredCount} checkpoint(s). {checkpoints.Length} in scene.");
    }

    void Update()
    {
        if (manager == null) return;
        var m = manager.ActiveMission;
        if (m == null || m.type != OrbitMissionType.CheckpointScan || RequiredCount <= 0) return;

        if (ship == null)
        {
            var runner = FindFirstObjectByType<ShipBlockRunner>();
            if (runner != null) ship = runner.GetComponent<Rigidbody>();
            if (ship == null) return;
        }

        foreach (var c in checkpoints)
        {
            if (c == null || c.Scanned) continue;

            bool inside = Vector3.Distance(ship.position, c.transform.position) <= m.tolerance;
            if (!inside) { c.ScanProgress = 0f; continue; }

            c.ScanProgress += m.scanSeconds <= 0f ? 1f : Time.deltaTime / m.scanSeconds;
            if (c.ScanProgress >= 1f)
            {
                c.MarkScanned();
                ScannedCount++;
                Debug.Log($"[Mission] Scanned {c.name} ({ScannedCount}/{RequiredCount}).");
                if (ScannedCount >= RequiredCount)
                {
                    manager.CompleteMission();
                    return;
                }
            }
        }
    }
}
