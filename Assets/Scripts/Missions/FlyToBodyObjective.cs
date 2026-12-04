using UnityEngine;

// Phase 3, step 3: completes a FlyToBody mission when the ship gets within
// 'tolerance' of the target body's SURFACE. Body is found by GameObject name
// (OrbitMissionData.targetBodyName, e.g. "Mars"). Read-only: nothing is moved
// or modified. Ship is found the same way other systems do (ShipBlockRunner).
public class FlyToBodyObjective : MonoBehaviour
{
    private MissionManager manager;
    private Rigidbody ship;
    private Transform body;
    private string resolvedBodyName;
    private float bodyRadius;

    /// <summary>Surface distance to the active FlyToBody target, or -1 if none. For the HUD tracker.</summary>
    public float DistanceToTarget { get; private set; } = -1f;
    /// <summary>Surface distance when tracking began (first reading this mission), or -1. For the HUD progress bar.</summary>
    public float StartDistance { get; private set; } = -1f;
    /// <summary>The active target body, or null.</summary>
    public Transform TargetBody => body;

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
        body = null;
        resolvedBodyName = null;
        DistanceToTarget = -1f;
        StartDistance = -1f;
    }

    void Update()
    {
        if (manager == null) return;
        var m = manager.ActiveMission;
        if (m == null || m.type != OrbitMissionType.FlyToBody) { DistanceToTarget = -1f; return; }

        if (body == null || resolvedBodyName != m.targetBodyName)
        {
            if (!ResolveBody(m.targetBodyName)) return;
        }
        if (ship == null)
        {
            var runner = FindFirstObjectByType<ShipBlockRunner>();
            if (runner != null) ship = runner.GetComponent<Rigidbody>();
            if (ship == null) return;
        }

        float surfaceDistance = Vector3.Distance(ship.position, body.position) - bodyRadius;
        DistanceToTarget = Mathf.Max(0f, surfaceDistance);
        if (StartDistance < 0f) StartDistance = Mathf.Max(DistanceToTarget, 0.01f);

        if (surfaceDistance <= m.tolerance)
        {
            Debug.Log($"[Mission] Arrived at {m.targetBodyName} (surface distance {DistanceToTarget:F1}, tolerance {m.tolerance:F1}).");
            manager.CompleteMission();
        }
    }

    bool ResolveBody(string bodyName)
    {
        if (string.IsNullOrEmpty(bodyName))
        {
            Debug.LogWarning("[Mission] FlyToBody mission has no targetBodyName.");
            return false;
        }
        var go = GameObject.Find(bodyName);
        if (go == null)
        {
            Debug.LogWarning($"[Mission] FlyToBody target '{bodyName}' not found in scene.");
            return false;
        }
        body = go.transform;
        resolvedBodyName = bodyName;

        var col = go.GetComponent<SphereCollider>();
        if (col != null)
        {
            var e = col.bounds.extents;
            bodyRadius = (e.x + e.y + e.z) / 3f; // same radius method EarthLandingDetector uses
        }
        else
        {
            bodyRadius = go.transform.lossyScale.x * 0.5f; // unit-sphere fallback (e.g. Moon has no collider)
        }
        return true;
    }
}
