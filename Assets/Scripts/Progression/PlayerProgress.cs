using System;
using UnityEngine;

// Phase 4, step 1: in-memory XP and rank. Singleton that survives scene loads
// (not saved to disk yet). Rank thresholds and names are editable in the Inspector.
public class PlayerProgress : MonoBehaviour
{
    public static PlayerProgress Instance { get; private set; }

    [Tooltip("Total XP needed to reach each rank. Index 0 must be 0.")]
    [SerializeField] private int[] rankThresholds = { 0, 100, 250, 500, 1000 };
    [SerializeField] private string[] rankNames = { "Cadet", "Pilot", "Navigator", "Commander", "Captain" };

    public int XP { get; private set; }
    /// <summary>0-based rank index.</summary>
    public int RankIndex { get; private set; }
    public string RankName => rankNames != null && RankIndex < rankNames.Length ? rankNames[RankIndex] : "Rank " + (RankIndex + 1);
    public bool IsMaxRank => RankIndex >= rankThresholds.Length - 1;
    /// <summary>XP still needed for the next rank, or 0 at max rank.</summary>
    public int XPToNextRank => IsMaxRank ? 0 : rankThresholds[RankIndex + 1] - XP;
    /// <summary>0..1 progress through the current rank (1 at max rank). For the Phase 5 progress bar.</summary>
    public float RankProgress01
    {
        get
        {
            if (IsMaxRank) return 1f;
            int lo = rankThresholds[RankIndex];
            int hi = rankThresholds[RankIndex + 1];
            return Mathf.Clamp01((XP - lo) / (float)Mathf.Max(1, hi - lo));
        }
    }

    public event Action<int> OnXPChanged;
    public event Action<int, string> OnRankUp;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
        if (transform.parent == null) DontDestroyOnLoad(gameObject);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void AddXP(int amount)
    {
        if (amount <= 0) return;
        XP += amount;
        Debug.Log($"[Progress] +{amount} XP -> {XP}");
        OnXPChanged?.Invoke(XP);

        while (!IsMaxRank && XP >= rankThresholds[RankIndex + 1])
        {
            RankIndex++;
            Debug.Log($"[Progress] RANK UP -> {RankName}");
            OnRankUp?.Invoke(RankIndex, RankName);
        }
    }
}
