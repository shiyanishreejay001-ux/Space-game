using TMPro;
using UnityEngine;

// A mission card for the MissionSelect scene that starts one of the new ORBIT missions
// (Reach Orbit, Scan Checkpoints, Fly to Mars). It sits next to the existing landing-mission
// cards (MissionCardUI + MissionSelectManager) and does not touch them.
//
// Flow: card Start button -> remember the orbit mission (MissionLoopController.SelectMission)
//       -> load RocketLauncher (build / launch the rocket as usual)
//       -> SpaceScene loads, and the loop starts the chosen mission automatically.
// The old landing-mission selection is cleared, so the landing-speed rules fall back to their
// defaults (every script that reads MissionSelectManager.SelectedMission already handles null).
public class OrbitMissionCardUI : MonoBehaviour
{
    [Header("Mission")]
    [SerializeField] private OrbitMissionData mission;

    [Header("UI References (all optional)")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private TMP_Text rewardText;
    [SerializeField] private TMP_Text limitText;
    [SerializeField] private TMP_Text difficultyText;

    [Header("Scene")]
    [SerializeField] private string gameplayScene = "RocketLauncher";

    private static readonly Color Easy = new Color(0.55f, 0.85f, 0.55f, 1f);
    private static readonly Color Medium = new Color(0.95f, 0.78f, 0.35f, 1f);
    private static readonly Color Hard = new Color(0.95f, 0.45f, 0.40f, 1f);

    void Start() { Display(); }

    public void Display()
    {
        if (mission == null)
        {
            Debug.LogWarning("[OrbitMissionCard] No mission assigned.", this);
            return;
        }

        if (titleText != null) titleText.text = mission.title;
        if (descriptionText != null) descriptionText.text = mission.description;
        if (rewardText != null) rewardText.text = $"+{mission.creditReward} credits   +{mission.xpReward} XP";
        if (limitText != null) limitText.text = mission.fuelLimit > 0f ? $"Fuel limit {mission.fuelLimit:F0}" : "No fuel limit";
        if (difficultyText != null)
        {
            int d = Mathf.Max(1, Mathf.RoundToInt(mission.difficulty));
            difficultyText.text = d <= 1 ? "Beginner" : d == 2 ? "Intermediate" : "Advanced";
            difficultyText.color = d <= 1 ? Easy : d == 2 ? Medium : Hard;
        }
    }

    /// <summary>Hook this to the card's Start button.</summary>
    public void StartMission()
    {
        if (mission == null)
        {
            Debug.LogWarning("[OrbitMissionCard] Start pressed but no mission is assigned.", this);
            return;
        }

        MissionLoopController.SelectMission(mission);
        MissionSelectManager.SelectedMission = null; // this is an orbit mission, not a landing mission
        Debug.Log($"[OrbitMissionCard] Selected '{mission.title}'. Loading {gameplayScene}.");
        SceneTransition.Load(gameplayScene);
    }
}
