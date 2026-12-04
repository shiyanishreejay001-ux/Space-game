using UnityEngine;

// Phase 3, step 1: completes a ReachOrbit mission using the EXISTING orbit
// telemetry on EarthOrbitalGravity (HasOrbitData / IsBoundOrbit / Periapsis).
// Read-only: no orbital math is duplicated and EarthOrbitalGravity is untouched.
// Lives in the same scene as EarthOrbitalGravity (SpaceScene).
public class ReachOrbitObjective : MonoBehaviour
{
    [SerializeField] private EarthOrbitalGravity orbitSource;
    [SerializeField] private Transform earth;

    private float earthRadius;
    private float holdTimer;
    private bool conditionMet;
    private MissionManager manager;

    /// <summary>True while the orbit currently satisfies the active ReachOrbit mission.</summary>
    public bool OrbitConditionMet => conditionMet;
    /// <summary>0..1 progress through the hold timer. For the HUD tracker.</summary>
    public float HoldProgress01 { get; private set; }
    /// <summary>Current lowest-point altitude above Earth's surface (scene units). For the HUD tracker.</summary>
    public float PeriapsisAltitude { get; private set; }
    /// <summary>True when orbit telemetry is available and the orbit is bound.</summary>
    public bool IsBound { get; private set; }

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
        holdTimer = 0f;
        HoldProgress01 = 0f;
        conditionMet = false;
    }

    void Update()
    {
        if (manager == null) return;
        var m = manager.ActiveMission;
        if (m == null || m.type != OrbitMissionType.ReachOrbit) { conditionMet = false; return; }

        if (orbitSource == null) orbitSource = FindFirstObjectByType<EarthOrbitalGravity>();
        if (orbitSource == null || !orbitSource.HasOrbitData) return;
        if (earthRadius <= 0f && !ResolveEarthRadius()) return;

        float periapsisAltitude = orbitSource.Periapsis - earthRadius;
        PeriapsisAltitude = periapsisAltitude;
        IsBound = orbitSource.IsBoundOrbit;
        bool ok = orbitSource.IsBoundOrbit && periapsisAltitude >= m.minPeriapsisAltitude;

        if (ok && !conditionMet)
            Debug.Log($"[Mission] Orbit valid (periapsis altitude {periapsisAltitude:F2}). Hold {m.holdSeconds:F1}s...");
        else if (!ok && conditionMet)
            Debug.Log("[Mission] Orbit lost, hold timer reset.");
        conditionMet = ok;

        if (!ok) { holdTimer = 0f; HoldProgress01 = 0f; return; }

        holdTimer += Time.deltaTime;
        HoldProgress01 = m.holdSeconds > 0f ? Mathf.Clamp01(holdTimer / m.holdSeconds) : 1f;
        if (holdTimer >= m.holdSeconds) manager.CompleteMission();
    }

    bool ResolveEarthRadius()
    {
        if (earth == null)
        {
            var go = GameObject.Find("Earth");
            if (go != null) earth = go.transform;
        }
        if (earth == null) return false;
        var col = earth.GetComponent<SphereCollider>();
        if (col == null) return false;
        var e = col.bounds.extents;
        earthRadius = (e.x + e.y + e.z) / 3f; // same radius method EarthLandingDetector uses
        return earthRadius > 0f;
    }
}
