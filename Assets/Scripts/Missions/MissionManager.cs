using System;
using UnityEngine;

public class MissionManager : MonoBehaviour
{
    public static MissionManager Instance { get; private set; }

    public OrbitMissionData ActiveMission { get; private set; }
    public bool IsActive => ActiveMission != null;
    public float ElapsedTime { get; private set; }

    public event Action<OrbitMissionData> OnMissionStarted;
    public event Action<OrbitMissionData> OnMissionCompleted;
    public event Action<OrbitMissionData, string> OnMissionFailed;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (!IsActive) return;
        ElapsedTime += Time.deltaTime;
        if (ActiveMission.timeLimit > 0f && ElapsedTime >= ActiveMission.timeLimit)
            FailMission("Time limit reached");
    }

    public bool StartMission(OrbitMissionData mission)
    {
        if (mission == null)
        {
            Debug.LogWarning("[Mission] StartMission called with null mission.");
            return false;
        }
        if (IsActive)
        {
            Debug.LogWarning($"[Mission] Cannot start '{mission.title}': '{ActiveMission.title}' is already active.");
            return false;
        }
        ActiveMission = mission;
        ElapsedTime = 0f;
        Debug.Log($"[Mission] STARTED: {mission.title} ({mission.type})");
        OnMissionStarted?.Invoke(mission);
        return true;
    }

    public void CompleteMission()
    {
        if (!IsActive) return;
        var m = ActiveMission;
        ActiveMission = null;
        Debug.Log($"[Mission] COMPLETE: {m.title} | +{m.creditReward} credits, +{m.xpReward} XP, time {ElapsedTime:F1}s");
        OnMissionCompleted?.Invoke(m);
    }

    public void FailMission(string reason)
    {
        if (!IsActive) return;
        var m = ActiveMission;
        ActiveMission = null;
        Debug.Log($"[Mission] FAILED: {m.title} | reason: {reason}");
        OnMissionFailed?.Invoke(m, reason);
    }
}
