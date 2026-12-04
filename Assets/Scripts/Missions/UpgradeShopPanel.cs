using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Phase 5, step 4: upgrade shop panel. Pure UI over the existing ShipUpgrades / PlayerWallet
// (TryBuy, GetLevel, GetNextCost, IsMaxed). It never changes ship values itself.
// The open button is disabled while a mission is active.
public class UpgradeShopPanel : MonoBehaviour
{
    [Serializable]
    public class Row
    {
        public ShipUpgradeType type;
        public TMP_Text nameText;
        public TMP_Text levelText;
        public TMP_Text effectText;
        public TMP_Text costText;
        public Button buyButton;
        public TMP_Text buyLabel;
    }

    [Header("UI references")]
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private TMP_Text creditsText;
    [SerializeField] private Button openButton;
    [SerializeField] private Button closeButton;
    [SerializeField] private Row[] rows;

    private PlayerWallet wallet;
    private ShipUpgrades upgrades;
    private MissionManager manager;
    private UITheme theme;
    private bool subscribed;

    public bool IsOpen => panelRoot != null && panelRoot.activeSelf;

    void Awake()
    {
        theme = UITheme.Current;
        if (panelRoot != null) panelRoot.SetActive(false);
        if (openButton != null) openButton.onClick.AddListener(Show);
        if (closeButton != null) closeButton.onClick.AddListener(Hide);
        if (rows != null)
            foreach (var r in rows)
            {
                var row = r;
                if (row.buyButton != null) row.buyButton.onClick.AddListener(() => Buy(row));
            }
    }

    void OnEnable() { Subscribe(); }

    void OnDisable() { Unsubscribe(); }

    void Subscribe()
    {
        if (subscribed) return;
        wallet = PlayerWallet.Instance;
        upgrades = ShipUpgrades.Instance;
        manager = MissionManager.Instance != null ? MissionManager.Instance : FindFirstObjectByType<MissionManager>();
        if (wallet != null) wallet.OnCreditsChanged += HandleCredits;
        if (upgrades != null) upgrades.OnUpgradePurchased += HandlePurchased;
        if (manager != null)
        {
            manager.OnMissionStarted += HandleStarted;
            manager.OnMissionCompleted += HandleCompleted;
            manager.OnMissionFailed += HandleFailed;
            if (openButton != null) openButton.interactable = !manager.IsActive;
        }
        subscribed = wallet != null || upgrades != null || manager != null;
    }

    void Unsubscribe()
    {
        if (!subscribed) return;
        if (wallet != null) wallet.OnCreditsChanged -= HandleCredits;
        if (upgrades != null) upgrades.OnUpgradePurchased -= HandlePurchased;
        if (manager != null)
        {
            manager.OnMissionStarted -= HandleStarted;
            manager.OnMissionCompleted -= HandleCompleted;
            manager.OnMissionFailed -= HandleFailed;
        }
        subscribed = false;
    }

    void HandleCredits(int c) { if (IsOpen) Refresh(); }
    void HandlePurchased(ShipUpgradeType t, int level) { if (IsOpen) Refresh(); }
    void HandleStarted(OrbitMissionData m) { Hide(); if (openButton != null) openButton.interactable = false; }
    void HandleCompleted(OrbitMissionData m) { if (openButton != null) openButton.interactable = true; }
    void HandleFailed(OrbitMissionData m, string r) { if (openButton != null) openButton.interactable = true; }

    public void Show()
    {
        if (panelRoot == null) return;
        Subscribe();
        if (wallet == null) wallet = PlayerWallet.Instance;
        if (upgrades == null) upgrades = ShipUpgrades.Instance;
        Refresh();
        panelRoot.SetActive(true);
    }

    public void Hide()
    {
        if (panelRoot != null) panelRoot.SetActive(false);
    }

    void Buy(Row row)
    {
        if (upgrades == null) upgrades = ShipUpgrades.Instance;
        if (upgrades == null) return;
        upgrades.TryBuy(row.type);
        Refresh();
    }

    void Refresh()
    {
        int credits = wallet != null ? wallet.Credits : 0;
        if (creditsText != null) creditsText.text = $"CREDITS: {credits}";
        if (rows == null) return;

        foreach (var r in rows)
        {
            if (upgrades == null)
            {
                if (r.costText != null) r.costText.text = "Unavailable";
                if (r.buyButton != null) r.buyButton.interactable = false;
                continue;
            }

            int level = upgrades.GetLevel(r.type);
            bool maxed = upgrades.IsMaxed(r.type);
            int cost = upgrades.GetNextCost(r.type);
            bool canAfford = !maxed && wallet != null && wallet.CanAfford(cost);

            if (r.nameText != null) r.nameText.text = TypeName(r.type);
            if (r.levelText != null) r.levelText.text = $"LEVEL {level} / {upgrades.MaxLevel}";
            if (r.effectText != null) r.effectText.text = EffectLine(r.type);
            if (r.costText != null)
            {
                r.costText.text = maxed ? "MAX LEVEL" : $"{cost} credits";
                if (theme != null) r.costText.color = maxed ? theme.success : canAfford ? theme.accent : theme.danger;
            }
            if (r.buyButton != null) r.buyButton.interactable = canAfford;
            if (r.buyLabel != null) r.buyLabel.text = maxed ? "MAXED" : "BUY";
        }
    }

    string EffectLine(ShipUpgradeType t)
    {
        switch (t)
        {
            case ShipUpgradeType.Fuel: return $"Fuel capacity +{upgrades.FuelCapacityBonus:F0}";
            case ShipUpgradeType.Thrust: return $"Launch thrust x{ShipUpgrades.LaunchThrustMultiplier:F2}";
            default: return $"Boost thrust x{ShipUpgrades.BoostThrustMultiplier:F2}";
        }
    }

    static string TypeName(ShipUpgradeType t)
    {
        switch (t)
        {
            case ShipUpgradeType.Fuel: return "FUEL TANK";
            case ShipUpgradeType.Thrust: return "ENGINES";
            default: return "BOOSTERS";
        }
    }
}
