using UnityEngine;

// Phase 3: fail conditions for the active mission. Read-only hooks into
// existing systems: EarthLandingDetector.OnHardImpactDetected (crash) and
// RocketFuelSystem (out of fuel / fuel limit). Time limit is handled by MissionManager.
public class MissionFailConditions : MonoBehaviour
{
    [Tooltip("Fuel must stay at zero this long (seconds) while the ship is 'stuck' before 'Out of fuel' fails the mission.")]
    [SerializeField] private float outOfFuelGraceSeconds = 1.5f;

    private MissionManager manager;
    private RocketFuelSystem fuel;
    private ReachOrbitObjective orbitObjective;
    private EscapeStateMonitor escapeMonitor;
    private float startFuel;
    private float emptyTimer;

    void OnEnable()
    {
        manager = MissionManager.Instance;
        if (manager == null) manager = FindFirstObjectByType<MissionManager>();
        if (manager != null) manager.OnMissionStarted += HandleStarted;
        EarthLandingDetector.OnHardImpactDetected += HandleCrash;
    }

    void OnDisable()
    {
        if (manager != null) manager.OnMissionStarted -= HandleStarted;
        EarthLandingDetector.OnHardImpactDetected -= HandleCrash;
    }

    void HandleStarted(OrbitMissionData m)
    {
        emptyTimer = 0f;
        FindFuel();
        startFuel = fuel != null ? fuel.CurrentFuel : 0f;
    }

    void HandleCrash()
    {
        if (manager != null && manager.IsActive) manager.FailMission("Crashed (hard impact)");
    }

    void FindFuel()
    {
        if (fuel == null) fuel = FindFirstObjectByType<RocketFuelSystem>();
    }

    void Update()
    {
        if (manager == null || !manager.IsActive) return;
        var m = manager.ActiveMission;

        FindFuel();
        if (fuel == null) return;
        if (orbitObjective == null) orbitObjective = FindFirstObjectByType<ReachOrbitObjective>();
        if (escapeMonitor == null) escapeMonitor = FindFirstObjectByType<EscapeStateMonitor>();

        // Fuel limit: total fuel used this mission. The Fuel upgrade raises the limit by the same
        // amount it raises the tank, so the upgrade is useful on limited missions too.
        // (Missions with fuelLimit 0 have no limit and are unaffected.)
        if (m.fuelLimit > 0f)
        {
            float effectiveLimit = m.fuelLimit + (ShipUpgrades.Instance != null ? ShipUpgrades.Instance.FuelCapacityBonus : 0f);
            if (startFuel - fuel.CurrentFuel > effectiveLimit)
            {
                manager.FailMission("Fuel limit exceeded");
                return;
            }
        }

        // Out of fuel only fails a mission when the ship can no longer make progress:
        //  - ReachOrbit: not currently in a valid orbit.
        //  - Other types: has not escaped Earth yet (once escaped it can still coast to the target).
        bool canStillSucceed;
        if (m.type == OrbitMissionType.ReachOrbit)
            canStillSucceed = orbitObjective != null && orbitObjective.OrbitConditionMet;
        else
            canStillSucceed = escapeMonitor != null && escapeMonitor.HasEscapedEarth;

        if (!fuel.HasFuel && !canStillSucceed)
        {
            emptyTimer += Time.deltaTime;
            if (emptyTimer >= outOfFuelGraceSeconds) manager.FailMission("Out of fuel");
        }
        else
        {
            emptyTimer = 0f;
        }
    }
}
