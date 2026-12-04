using UnityEngine;

public enum OrbitMissionType
{
    ReachOrbit,
    FlyToBody,
    CheckpointScan
}

[CreateAssetMenu(fileName = "NewMission", menuName = "Orbit Logic/Orbit Mission Data")]
public class OrbitMissionData : ScriptableObject
{
    [Header("Info")]
    public string title = "New Mission";
    [TextArea(2, 4)] public string description;
    public Sprite icon;

    [Header("Objective")]
    public OrbitMissionType type = OrbitMissionType.ReachOrbit;
    [Tooltip("Not used by the current objectives.")]
    public float targetAltitude = 100f;
    [Tooltip("FlyToBody: distance from the body's surface that counts as arrived. CheckpointScan: radius around a checkpoint.")]
    public float tolerance = 10f;
    [Tooltip("CheckpointScan: how many checkpoints must be scanned. 0 = all checkpoints in the scene.")]
    public int targetCount = 0;
    [Tooltip("Name of the body to fly to (FlyToBody only).")]
    public string targetBodyName;
    [Tooltip("0 = no time limit.")]
    public float timeLimit = 0f;

    [Header("Reach Orbit")]
    [Tooltip("The orbit must be bound AND its lowest point (periapsis) must be at least this far above Earth's surface (scene units).")]
    public float minPeriapsisAltitude = 1f;
    [Tooltip("The orbit must stay valid this many seconds before the mission completes.")]
    public float holdSeconds = 3f;

    [Header("Checkpoint Scan")]
    [Tooltip("Seconds the ship must stay inside a checkpoint's radius to scan it. 0 = instant.")]
    public float scanSeconds = 1f;

    [Header("Limits")]
    [Tooltip("Maximum fuel the mission allows to be used. 0 = no limit.")]
    public float fuelLimit = 0f;

    [Header("Rewards")]
    public int creditReward = 100;
    public int xpReward = 50;

    [Header("Display")]
    [Range(1, 5)] public int difficulty = 1;
}
