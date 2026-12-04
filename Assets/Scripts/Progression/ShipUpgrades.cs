using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum ShipUpgradeType
{
    Fuel,
    Thrust,
    Boost
}

// Phase 4, step 3: in-memory ship upgrade levels, bought with credits.
//  Fuel   -> adds fuel capacity (applied to RocketFuelSystem via SetCapacityBonus)
//  Thrust -> multiplies LaunchBlock thrust   (read by LaunchBlock)
//  Boost  -> multiplies BoostBlock thrust    (read by BoostBlock)
// Not saved to disk yet. Re-applies the fuel bonus whenever a scene loads.
public class ShipUpgrades : MonoBehaviour
{
    public static ShipUpgrades Instance { get; private set; }

    [Header("Levels")]
    [SerializeField] private int maxLevel = 5;

    [Header("Credit cost of the NEXT level (index 0 = level 0 -> 1)")]
    [SerializeField] private int[] fuelCosts   = { 100, 200, 350, 550, 800 };
    [SerializeField] private int[] thrustCosts = { 100, 200, 350, 550, 800 };
    [SerializeField] private int[] boostCosts  = { 100, 200, 350, 550, 800 };

    [Header("Effect per level")]
    [Tooltip("Extra fuel capacity per Fuel level.")]
    [SerializeField] private float fuelPerLevel = 20f;
    [Tooltip("Extra Launch thrust per Thrust level (0.1 = +10%).")]
    [SerializeField] private float thrustBonusPerLevel = 0.10f;
    [Tooltip("Extra Boost thrust per Boost level (0.1 = +10%).")]
    [SerializeField] private float boostBonusPerLevel = 0.10f;

    public int FuelLevel { get; private set; }
    public int ThrustLevel { get; private set; }
    public int BoostLevel { get; private set; }

    public event Action<ShipUpgradeType, int> OnUpgradePurchased;

    // Read by LaunchBlock / BoostBlock. Return 1 when no ShipUpgrades exists, so
    // scenes without upgrades behave exactly as before.
    public static float LaunchThrustMultiplier => Instance != null ? 1f + Instance.ThrustLevel * Instance.thrustBonusPerLevel : 1f;
    public static float BoostThrustMultiplier  => Instance != null ? 1f + Instance.BoostLevel * Instance.boostBonusPerLevel : 1f;
    public float FuelCapacityBonus => FuelLevel * fuelPerLevel;
    public int MaxLevel => maxLevel;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
        if (transform.parent == null) DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    void Start()
    {
        ApplyFuelToShip();
    }

    void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            Instance = null;
        }
    }

    void HandleSceneLoaded(Scene scene, LoadSceneMode mode) => ApplyFuelToShip();

    public int GetLevel(ShipUpgradeType t)
    {
        switch (t)
        {
            case ShipUpgradeType.Fuel: return FuelLevel;
            case ShipUpgradeType.Thrust: return ThrustLevel;
            default: return BoostLevel;
        }
    }

    public bool IsMaxed(ShipUpgradeType t) => GetLevel(t) >= maxLevel;

    /// <summary>Cost of the next level, or -1 if maxed.</summary>
    public int GetNextCost(ShipUpgradeType t)
    {
        int level = GetLevel(t);
        if (level >= maxLevel) return -1;
        int[] costs = t == ShipUpgradeType.Fuel ? fuelCosts : t == ShipUpgradeType.Thrust ? thrustCosts : boostCosts;
        return costs[Mathf.Min(level, costs.Length - 1)];
    }

    public bool TryBuy(ShipUpgradeType t)
    {
        int cost = GetNextCost(t);
        if (cost < 0)
        {
            Debug.Log($"[Upgrades] {t} is already max level.");
            return false;
        }
        var wallet = PlayerWallet.Instance;
        if (wallet == null)
        {
            Debug.LogWarning("[Upgrades] No PlayerWallet; cannot buy.");
            return false;
        }
        if (!wallet.TrySpend(cost)) return false;

        switch (t)
        {
            case ShipUpgradeType.Fuel: FuelLevel++; break;
            case ShipUpgradeType.Thrust: ThrustLevel++; break;
            default: BoostLevel++; break;
        }

        Debug.Log($"[Upgrades] Bought {t} level {GetLevel(t)} for {cost} credits. " +
                  $"Launch thrust x{LaunchThrustMultiplier:F2}, Boost thrust x{BoostThrustMultiplier:F2}, fuel bonus +{FuelCapacityBonus:F0}");
        if (t == ShipUpgradeType.Fuel) ApplyFuelToShip();
        OnUpgradePurchased?.Invoke(t, GetLevel(t));
        return true;
    }

    void ApplyFuelToShip()
    {
        var fuel = FindFirstObjectByType<RocketFuelSystem>();
        if (fuel != null) fuel.SetCapacityBonus(FuelCapacityBonus);
    }
}
