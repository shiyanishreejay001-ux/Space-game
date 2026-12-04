using System;
using UnityEngine;

// Phase 4, step 1: in-memory credits. Singleton that survives scene loads
// (not saved to disk yet). Spend/add go through here so UI can listen to OnCreditsChanged.
public class PlayerWallet : MonoBehaviour
{
    public static PlayerWallet Instance { get; private set; }

    [SerializeField] private int startingCredits = 0;

    public int Credits { get; private set; }
    public event Action<int> OnCreditsChanged;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
        Credits = Mathf.Max(0, startingCredits);
        if (transform.parent == null) DontDestroyOnLoad(gameObject);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void AddCredits(int amount)
    {
        if (amount <= 0) return;
        Credits += amount;
        Debug.Log($"[Wallet] +{amount} credits -> {Credits}");
        OnCreditsChanged?.Invoke(Credits);
    }

    public bool CanAfford(int cost) => cost <= Credits;

    public bool TrySpend(int cost)
    {
        if (cost < 0) return false;
        if (cost > Credits)
        {
            Debug.Log($"[Wallet] Cannot afford {cost} (have {Credits}).");
            return false;
        }
        Credits -= cost;
        Debug.Log($"[Wallet] -{cost} credits -> {Credits}");
        OnCreditsChanged?.Invoke(Credits);
        return true;
    }
}
