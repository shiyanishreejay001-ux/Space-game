using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Phase 5, step 1: one mission card (icon, title, type, difficulty, description,
// reward, Start button). Pure view: it shows an OrbitMissionData and reports clicks.
public class MissionCardView : MonoBehaviour
{
    [SerializeField] private Image icon;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text typeText;
    [SerializeField] private TMP_Text difficultyText;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private TMP_Text rewardText;
    [SerializeField] private Button startButton;

    public OrbitMissionData Mission { get; private set; }
    public event Action<OrbitMissionData> OnStartClicked;

    void Awake()
    {
        if (startButton != null) startButton.onClick.AddListener(() => { if (Mission != null) OnStartClicked?.Invoke(Mission); });
    }

    public void Bind(OrbitMissionData m, bool canStart)
    {
        Mission = m;
        if (titleText != null) titleText.text = m.title.ToUpperInvariant();
        if (typeText != null) typeText.text = TypeLabel(m.type);
        if (difficultyText != null) difficultyText.text = $"Difficulty {m.difficulty}/5";
        if (descriptionText != null) descriptionText.text = m.description;
        if (rewardText != null) rewardText.text = $"+{m.creditReward} credits   +{m.xpReward} XP";

        if (icon != null)
        {
            icon.sprite = m.icon;
            icon.gameObject.SetActive(m.icon != null);
        }
        if (startButton != null) startButton.interactable = canStart;
    }

    static string TypeLabel(OrbitMissionType t)
    {
        switch (t)
        {
            case OrbitMissionType.ReachOrbit: return "ORBIT";
            case OrbitMissionType.FlyToBody: return "TRAVEL";
            default: return "SCAN";
        }
    }
}
