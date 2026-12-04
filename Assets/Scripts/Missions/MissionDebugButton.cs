using UnityEngine;

// Temporary test helper (IMGUI, no Canvas needed). Remove after Phase 5.
public class MissionDebugButton : MonoBehaviour
{
    public OrbitMissionData mission;
    [Tooltip("Extra missions to show a Start button for.")]
    public OrbitMissionData[] extraMissions;

    void OnGUI()
    {
        var mm = MissionManager.Instance;
        if (mm == null) return;

        var wallet = PlayerWallet.Instance;
        var prog = PlayerProgress.Instance;
        var up = ShipUpgrades.Instance;

        int rows = 12 + (extraMissions != null ? extraMissions.Length : 0);
        GUILayout.BeginArea(new Rect(10, 10, 280, 30 * rows));
        GUILayout.Label(mm.IsActive ? $"Active: {mm.ActiveMission.title}" : "No active mission");
        if (wallet != null || prog != null)
            GUILayout.Label($"Credits: {(wallet != null ? wallet.Credits : 0)}   XP: {(prog != null ? prog.XP : 0)}   Rank: {(prog != null ? prog.RankName : "-")}");
        if (mission != null && GUILayout.Button("Start: " + mission.title)) mm.StartMission(mission);
        if (extraMissions != null)
            foreach (var m in extraMissions)
                if (m != null && GUILayout.Button("Start: " + m.title)) mm.StartMission(m);
        if (GUILayout.Button("Complete Mission")) mm.CompleteMission();
        if (GUILayout.Button("Fail Mission")) mm.FailMission("Debug fail");
        if (wallet != null && GUILayout.Button("Debug: +100 credits")) wallet.AddCredits(100);
        if (prog != null && GUILayout.Button("Debug: +60 XP")) prog.AddXP(60);

        if (up != null)
        {
            GUILayout.Label($"Upgrades  Fuel {up.FuelLevel}  Thrust {up.ThrustLevel}  Boost {up.BoostLevel}");
            UpgradeButton(up, ShipUpgradeType.Fuel);
            UpgradeButton(up, ShipUpgradeType.Thrust);
            UpgradeButton(up, ShipUpgradeType.Boost);
        }
        GUILayout.EndArea();
    }

    static void UpgradeButton(ShipUpgrades up, ShipUpgradeType t)
    {
        int cost = up.GetNextCost(t);
        string label = cost < 0 ? $"{t}: MAX" : $"Buy {t} (L{up.GetLevel(t) + 1}) - {cost} cr";
        if (GUILayout.Button(label)) up.TryBuy(t);
    }
}
