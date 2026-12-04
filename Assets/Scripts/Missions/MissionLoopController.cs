using System.Collections;
using UnityEngine;

// Phase 6: wires the mission loop together.
//
//   Select mission -> launch -> fly -> complete/fail -> result screen -> shop -> next mission
//
// Additive: this component only drives the EXISTING pieces (MissionSelectPanel, MissionManager,
// MissionResultPanel, UpgradeShopPanel, RocketFuelSystem, SceneTransition). Nothing is duplicated.
//
// How the "clean slate" between missions works
//  - Starting a mission from the select panel reloads SpaceScene (with the existing fade) and
//    then starts the mission. A fresh scene load is the project's own reset path: it recreates
//    EscapeStateMonitor / EarthOrbitalGravity / trajectory state, puts the planets back at their
//    start, hides every panel, and SpaceRocketManager re-places the persistent ship on
//    SpaceSpawnPoint (position, velocity, rotation, cancels any running block sequence).
//  - The things a scene reload does NOT reset are handled here: fuel (RocketFuelSystem.ResetFuel,
//    which already includes the Fuel upgrade capacity) and Time.timeScale.
//  - Credits, XP/rank and upgrades live on PlayerProfile (DontDestroyOnLoad), so they carry over.
//
// While no mission is running and a menu (select / result / shop) is open, the world is frozen
// (Time.timeScale = 0) so the ship cannot drift into Earth or trigger the landing flow behind
// the UI. Every UI in these panels already runs on unscaled time. The freeze is released as soon
// as a mission starts or the menus close.
public class MissionLoopController : MonoBehaviour
{
    public enum LoopState
    {
        FreeFlight,   // no mission, no menu
        Select,       // mission select open
        Flying,       // mission active
        Result,       // waiting for / showing the complete-failed screen
        Shop,         // shop opened by the loop (closing it returns to Select)
        ShopBrowse    // shop opened by the player's own button (closing it returns to FreeFlight)
    }

    public static MissionLoopController Instance { get; private set; }

    // Survives the scene reload that every launch performs.
    private static OrbitMissionData pendingMission;

    /// <summary>
    /// Called by the MissionSelect scene's orbit-mission cards. The chosen mission is kept until
    /// SpaceScene loads, where it starts automatically (the select panel is skipped).
    /// </summary>
    public static void SelectMission(OrbitMissionData mission) { pendingMission = mission; }

    [Header("Panels (auto-found if empty)")]
    [SerializeField] private MissionSelectPanel selectPanel;
    [SerializeField] private MissionResultPanel resultPanel;
    [SerializeField] private UpgradeShopPanel shopPanel;

    [Header("Flow")]
    [Tooltip("Open the mission select panel when SpaceScene is entered normally (no mission pending).")]
    [SerializeField] private bool openSelectOnEntry = true;
    [Tooltip("Freeze the world (Time.timeScale = 0) while a menu is open and no mission is running.")]
    [SerializeField] private bool freezeWorldInMenus = true;
    [Tooltip("Refill the tank at the start of every mission (includes the Fuel upgrade capacity).")]
    [SerializeField] private bool resetFuelOnLaunch = true;
    [Tooltip("Real-time seconds to wait for the result screen before moving on, in case it never opens.")]
    [SerializeField] private float resultScreenTimeout = 5f;

    [Header("Hub (MissionSelect scene)")]
    [Tooltip("After the shop (or a failed mission) go back to the MissionSelect scene instead of opening the in-scene select panel.")]
    [SerializeField] private bool returnToHubScene = false;
    [SerializeField] private string hubSceneName = "MissionSelect";

    private MissionManager manager;
    private LoopState state = LoopState.FreeFlight;
    private bool lastSuccess;
    private bool resultSeenOpen;
    private float stateEnteredAt;
    private bool launching;
    private bool frozeTime;
    private float savedTimeScale = 1f;

    public LoopState State => state;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
    }

    void OnEnable()
    {
        if (Instance != this) return;
        manager = MissionManager.Instance != null ? MissionManager.Instance : FindFirstObjectByType<MissionManager>();
        if (manager == null) return;
        manager.OnMissionStarted += HandleStarted;
        manager.OnMissionCompleted += HandleCompleted;
        manager.OnMissionFailed += HandleFailed;
    }

    void OnDisable()
    {
        if (manager == null) return;
        manager.OnMissionStarted -= HandleStarted;
        manager.OnMissionCompleted -= HandleCompleted;
        manager.OnMissionFailed -= HandleFailed;
    }

    void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
            // Never leave the next scene frozen because of this one.
            if (frozeTime) Time.timeScale = 1f;
        }
    }

    void Start()
    {
        if (Instance != this) return;
        ResolvePanels();

        if (pendingMission != null)
        {
            var m = pendingMission;
            pendingMission = null;
            StartCoroutine(BeginMission(m));
        }
        else if (openSelectOnEntry && selectPanel != null)
        {
            StartCoroutine(OpenSelectOnEntry());
        }
    }

    void ResolvePanels()
    {
        if (selectPanel == null) selectPanel = FindFirstObjectByType<MissionSelectPanel>(FindObjectsInactive.Include);
        if (resultPanel == null) resultPanel = FindFirstObjectByType<MissionResultPanel>(FindObjectsInactive.Include);
        if (shopPanel == null) shopPanel = FindFirstObjectByType<UpgradeShopPanel>(FindObjectsInactive.Include);
    }

    // ------------------------------------------------------------------ launch

    /// <summary>
    /// Called by MissionSelectPanel when a card's Start button is pressed. Returns true when the
    /// loop took over the launch (the panel should just close).
    /// </summary>
    public bool RequestLaunch(OrbitMissionData mission)
    {
        if (mission == null) return false;
        if (launching) return true; // swallow double clicks
        if (manager != null && manager.IsActive) return false;
        if (SceneTransition.IsTransitioning) return true;

        launching = true;
        pendingMission = mission;

        // Run the load at normal speed so the ship hand-off (which waits for a FixedUpdate) finishes.
        frozeTime = false;
        Time.timeScale = 1f;

        Debug.Log($"[MissionLoop] Launching '{mission.title}': reloading the scene for a clean start.");
        SceneTransition.Reload();
        return true;
    }

    IEnumerator BeginMission(OrbitMissionData mission)
    {
        launching = true;
        yield return null;                                        // every Start() has run
        while (SceneTransition.IsTransitioning) yield return null; // wait for the fade-in to finish
        yield return new WaitForFixedUpdate();                    // ship hand-off has completed

        Time.timeScale = 1f;
        if (resetFuelOnLaunch)
        {
            var fuel = FindFirstObjectByType<RocketFuelSystem>();
            if (fuel != null) fuel.ResetFuel();
            else Debug.LogWarning("[MissionLoop] No RocketFuelSystem found (ship not in the scene); fuel not reset.");
        }

        if (manager == null)
        {
            manager = MissionManager.Instance != null ? MissionManager.Instance : FindFirstObjectByType<MissionManager>();
        }
        if (manager == null || !manager.StartMission(mission))
        {
            Debug.LogWarning($"[MissionLoop] Could not start '{mission.title}'. Opening mission select instead.");
            launching = false;
            OpenSelect();
            yield break;
        }
        launching = false;
    }

    IEnumerator OpenSelectOnEntry()
    {
        yield return null;
        while (SceneTransition.IsTransitioning) yield return null;
        yield return new WaitForFixedUpdate();
        if (state != LoopState.FreeFlight || manager == null || manager.IsActive) yield break;
        OpenSelect();
    }

    // ------------------------------------------------------------------ mission events

    void HandleStarted(OrbitMissionData m)
    {
        SetState(LoopState.Flying);
        Unfreeze();
    }

    void HandleCompleted(OrbitMissionData m) { EnterResult(true); }
    void HandleFailed(OrbitMissionData m, string reason) { EnterResult(false); }

    void EnterResult(bool success)
    {
        lastSuccess = success;
        resultSeenOpen = false;
        SetState(LoopState.Result);
        Freeze();
    }

    // ------------------------------------------------------------------ menu flow

    void Update()
    {
        if (launching) return;

        switch (state)
        {
            case LoopState.FreeFlight:
                // The player opened a panel with its own button: treat it like the loop would.
                if (selectPanel != null && selectPanel.IsOpen) { SetState(LoopState.Select); Freeze(); }
                else if (shopPanel != null && shopPanel.IsOpen) { SetState(LoopState.ShopBrowse); Freeze(); }
                break;

            case LoopState.Select:
                if (selectPanel == null || !selectPanel.IsOpen) EnterFreeFlight();
                break;

            case LoopState.ShopBrowse:
                if (shopPanel == null || !shopPanel.IsOpen) EnterFreeFlight();
                break;

            case LoopState.Shop:
                // Closing the shop continues the loop: next mission.
                if (shopPanel == null || !shopPanel.IsOpen) OpenSelect();
                break;

            case LoopState.Result:
                UpdateResult();
                break;
        }
    }

    void UpdateResult()
    {
        if (resultPanel != null && resultPanel.IsOpen)
        {
            resultSeenOpen = true;
            return;
        }

        bool continued = resultPanel != null && resultSeenOpen;
        bool timedOut = resultPanel == null || Time.unscaledTime - stateEnteredAt > resultScreenTimeout;
        if (!continued && !timedOut) return;

        // Continue pressed: a completed mission goes to the shop, a failed one straight to select.
        if (lastSuccess && shopPanel != null)
        {
            shopPanel.Show();
            SetState(LoopState.Shop);
            Freeze();
        }
        else
        {
            OpenSelect();
        }
    }

    void GoToHub()
    {
        launching = true; // stop reacting to panels while the scene changes
        frozeTime = false;
        Time.timeScale = 1f;
        SetState(LoopState.FreeFlight);
        Debug.Log($"[MissionLoop] Returning to '{hubSceneName}'.");
        SceneTransition.Load(hubSceneName);
    }

    void OpenSelect()
    {
        if (returnToHubScene && !string.IsNullOrEmpty(hubSceneName) && !SceneTransition.IsTransitioning)
        {
            GoToHub();
            return;
        }
        if (selectPanel == null)
        {
            EnterFreeFlight();
            return;
        }
        selectPanel.Show();
        SetState(LoopState.Select);
        Freeze();
    }

    void EnterFreeFlight()
    {
        SetState(LoopState.FreeFlight);
        Unfreeze();
    }

    void SetState(LoopState s)
    {
        if (state == s) return;
        Debug.Log($"[MissionLoop] {state} -> {s}");
        state = s;
        stateEnteredAt = Time.unscaledTime;
    }

    // ------------------------------------------------------------------ world freeze

    void Freeze()
    {
        if (!freezeWorldInMenus || frozeTime) return;
        if (Time.timeScale <= 0f) return; // something else (pause menu / simulation controls) already froze it
        savedTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        frozeTime = true;
    }

    void Unfreeze()
    {
        if (!frozeTime) return;
        frozeTime = false;
        Time.timeScale = savedTimeScale > 0f ? savedTimeScale : 1f;
    }
}
