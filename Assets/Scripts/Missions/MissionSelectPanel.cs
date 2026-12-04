using UnityEngine;
using UnityEngine.UI;

// Phase 5, step 1: mission select panel. Shows one MissionCardView per mission;
// clicking a card's Start button calls MissionManager.StartMission and closes the panel.
// An "open" button (optional) toggles the panel so it can be used with the mouse only.
public class MissionSelectPanel : MonoBehaviour
{
    [Header("Content")]
    [SerializeField] private OrbitMissionData[] missions;

    [Header("UI references")]
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private Transform cardContainer;
    [SerializeField] private MissionCardView cardPrefab;
    [SerializeField] private Button openButton;
    [SerializeField] private Button closeButton;

    private MissionManager manager;

    public bool IsOpen => panelRoot != null && panelRoot.activeSelf;

    void Awake()
    {
        if (panelRoot != null) panelRoot.SetActive(false);
        if (openButton != null) openButton.onClick.AddListener(Show);
        if (closeButton != null) closeButton.onClick.AddListener(Hide);
    }

    void OnEnable()
    {
        manager = MissionManager.Instance;
        if (manager == null) manager = FindFirstObjectByType<MissionManager>();
        if (manager != null) manager.OnMissionStarted += HandleMissionChanged;
        if (manager != null) manager.OnMissionCompleted += HandleMissionEnded;
        if (manager != null) manager.OnMissionFailed += HandleMissionFailed;
    }

    void OnDisable()
    {
        if (manager == null) return;
        manager.OnMissionStarted -= HandleMissionChanged;
        manager.OnMissionCompleted -= HandleMissionEnded;
        manager.OnMissionFailed -= HandleMissionFailed;
    }

    void HandleMissionChanged(OrbitMissionData m) { if (openButton != null) openButton.interactable = false; }
    void HandleMissionEnded(OrbitMissionData m) { if (openButton != null) openButton.interactable = true; }
    void HandleMissionFailed(OrbitMissionData m, string reason) { if (openButton != null) openButton.interactable = true; }

    public void Show()
    {
        if (panelRoot == null) return;
        Rebuild();
        panelRoot.SetActive(true);
    }

    public void Hide()
    {
        if (panelRoot != null) panelRoot.SetActive(false);
    }

    void Rebuild()
    {
        foreach (Transform child in cardContainer) Destroy(child.gameObject);

        bool canStart = manager != null && !manager.IsActive;
        foreach (var m in missions)
        {
            if (m == null) continue;
            var card = Instantiate(cardPrefab, cardContainer);
            card.Bind(m, canStart);
            card.OnStartClicked += HandleStartClicked;
        }
    }

    void HandleStartClicked(OrbitMissionData m)
    {
        // Phase 6: when a MissionLoopController exists it launches the mission on a freshly reset
        // scene (ship, fuel, orbit state). Without one, the original behaviour is unchanged.
        var loop = MissionLoopController.Instance;
        if (loop != null && loop.RequestLaunch(m))
        {
            Hide();
            return;
        }

        if (manager != null && manager.StartMission(m)) Hide();
    }
}
