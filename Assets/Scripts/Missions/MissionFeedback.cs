using System.Collections;
using SpaceGame.Prototype.UI;
using UnityEngine;
using UnityEngine.UI;

// Phase 7, sub-task 3: small visual feedback for the mission loop. Purely additive and read-only:
// it listens to MissionManager / ShipUpgrades events and watches the existing panels' IsOpen.
//  - Full-screen colour flash: success green on complete, danger red on fail, soft flash on purchase.
//  - Pop-in tween (scale + fade) when the select, result or shop panel opens.
// Everything runs on unscaled time because the world is frozen (timeScale 0) while menus are open.
// Audio is intentionally not included yet (no clips assigned).
public class MissionFeedback : MonoBehaviour
{
    [Header("Flash")]
    [SerializeField] private float flashPeakAlpha = 0.35f;
    [SerializeField] private float flashDuration = 0.6f;
    [SerializeField] private float purchaseFlashAlpha = 0.18f;

    [Header("Pop-in")]
    [SerializeField] private float popDuration = 0.25f;
    [SerializeField] private float popStartScale = 0.92f;

    private MissionManager manager;
    private ShipUpgrades upgrades;
    private UITheme theme;
    private Image flashImage;
    private GameObject flashCanvas;
    private Coroutine flashRoutine;

    private struct Watched
    {
        public System.Func<bool> isOpen;
        public RectTransform root;
        public CanvasGroup group;
        public bool wasOpen;
    }
    private Watched[] watched;

    void Awake()
    {
        theme = UITheme.Current;
        BuildFlashOverlay();
    }

    void OnEnable()
    {
        manager = MissionManager.Instance != null ? MissionManager.Instance : FindFirstObjectByType<MissionManager>();
        if (manager != null)
        {
            manager.OnMissionCompleted += HandleCompleted;
            manager.OnMissionFailed += HandleFailed;
        }
        SubscribeUpgrades();
    }

    void OnDisable()
    {
        if (manager != null)
        {
            manager.OnMissionCompleted -= HandleCompleted;
            manager.OnMissionFailed -= HandleFailed;
        }
        if (upgrades != null) upgrades.OnUpgradePurchased -= HandlePurchased;
        upgrades = null;
    }

    void OnDestroy()
    {
        if (flashCanvas != null) Destroy(flashCanvas);
    }

    // ShipUpgrades may not exist yet when this component enables on the first scene entry.
    void SubscribeUpgrades()
    {
        if (upgrades != null || ShipUpgrades.Instance == null) return;
        upgrades = ShipUpgrades.Instance;
        upgrades.OnUpgradePurchased += HandlePurchased;
    }

    void Start()
    {
        var list = new System.Collections.Generic.List<Watched>();

        var sel = FindFirstObjectByType<MissionSelectPanel>(FindObjectsInactive.Include);
        if (sel != null) list.Add(Make(() => sel.IsOpen, sel.transform, "MissionSelectRoot"));

        var res = FindFirstObjectByType<MissionResultPanel>(FindObjectsInactive.Include);
        if (res != null) list.Add(Make(() => res.IsOpen, res.transform, "ResultRoot"));

        var shop = FindFirstObjectByType<UpgradeShopPanel>(FindObjectsInactive.Include);
        if (shop != null) list.Add(Make(() => shop.IsOpen, shop.transform, "ShopRoot"));

        watched = list.ToArray();
        SubscribeUpgrades();
    }

    static Watched Make(System.Func<bool> isOpen, Transform owner, string rootName)
    {
        var w = new Watched { isOpen = isOpen };
        var t = owner.Find(rootName);
        if (t != null)
        {
            w.root = t as RectTransform;
            w.group = t.GetComponent<CanvasGroup>();
            if (w.group == null) w.group = t.gameObject.AddComponent<CanvasGroup>();
        }
        return w;
    }

    void Update()
    {
        if (watched == null) return;
        for (int i = 0; i < watched.Length; i++)
        {
            bool open = watched[i].isOpen();
            if (open && !watched[i].wasOpen && watched[i].root != null)
                StartCoroutine(PopIn(watched[i].root, watched[i].group));
            watched[i].wasOpen = open;
        }
    }

    // ------------------------------------------------------------------ flash

    void HandleCompleted(OrbitMissionData m) { Flash(theme != null ? theme.success : Color.green, flashPeakAlpha); }
    void HandleFailed(OrbitMissionData m, string reason) { Flash(theme != null ? theme.danger : Color.red, flashPeakAlpha); }
    void HandlePurchased(ShipUpgradeType t, int level) { Flash(theme != null ? theme.success : Color.green, purchaseFlashAlpha); }

    void Flash(Color color, float peak)
    {
        if (flashImage == null) return;
        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(FlashRoutine(color, peak));
    }

    IEnumerator FlashRoutine(Color color, float peak)
    {
        float t = 0f;
        while (t < flashDuration)
        {
            t += Time.unscaledDeltaTime;
            float k = 1f - Mathf.Clamp01(t / flashDuration);
            flashImage.color = new Color(color.r, color.g, color.b, peak * k * k);
            yield return null;
        }
        flashImage.color = new Color(color.r, color.g, color.b, 0f);
        flashRoutine = null;
    }

    void BuildFlashOverlay()
    {
        flashCanvas = new GameObject("[MissionFeedbackCanvas]", typeof(RectTransform));
        var canvas = flashCanvas.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 440; // above the HUD, below PauseMenu (450) and SceneTransition

        var go = new GameObject("Flash", typeof(RectTransform));
        go.transform.SetParent(flashCanvas.transform, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        flashImage = go.AddComponent<Image>();
        flashImage.color = new Color(1f, 1f, 1f, 0f);
        flashImage.raycastTarget = false; // never blocks clicks
    }

    // ------------------------------------------------------------------ pop-in

    IEnumerator PopIn(RectTransform root, CanvasGroup group)
    {
        float t = 0f;
        while (t < popDuration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / popDuration);
            float e = 1f - (1f - k) * (1f - k) * (1f - k); // ease out cubic
            root.localScale = Vector3.one * Mathf.Lerp(popStartScale, 1f, e);
            if (group != null) group.alpha = e;
            yield return null;
        }
        root.localScale = Vector3.one;
        if (group != null) group.alpha = 1f;
    }
}
