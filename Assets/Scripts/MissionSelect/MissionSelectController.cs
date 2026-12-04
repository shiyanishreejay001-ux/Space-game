using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

// Orbital Star Map mission select. Sits on the full-screen "MapSurface" so drags that start on a node
// bubble up here. Reads OrbitMissionData, drives MissionNode / StarfieldParallax / HoldToLaunchButton,
// and launches through MissionLoopController.SelectMission + SceneTransition (same path as OrbitMissionCardUI).
// All animation is code (coroutines / per-frame lerps). UI Image + TextMeshPro only.
public class MissionSelectController : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
{
    [Header("Data (ordered easiest first)")]
    public OrbitMissionData[] missions;
    public string gameScene = "RocketLauncher";
    public string mainMenuScene = "main menu";

    [Header("Map")]
    public Canvas canvas;
    public RectTransform mapRoot;
    public MissionNode[] nodes;
    public Image[] orbitRings;                 // one per node, same order
    public Sprite ringSolid;
    public Sprite ringDashed;
    public StarfieldParallax starfield;
    public Vector2 panLimit = new Vector2(520f, 300f);
    public float zoomMax = 1.7f;
    public Vector2 focusPoint = new Vector2(-380f, 0f);   // where the selected node settles (card is on the right)
    public Image dimOverlay;
    public float dimAlpha = 0.55f;
    public RectTransform driftRocket;

    [Header("Card")]
    public RectTransform card;
    public CanvasGroup cardGroup;
    public TMP_Text cardTitle;
    public TMP_Text cardObjective;
    public TMP_Text cardReward;
    public TMP_Text cardStatus;
    public Image[] difficultyIcons;
    public Image[] bestStarIcons;
    public Sprite difficultyOn, difficultyOff, starOn, starOff;   // optional sprite swaps
    public float cardShownX = -80f;
    public float cardHiddenX = 700f;

    [Header("Launch")]
    public HoldToLaunchButton holdButton;

    [Header("Dock")]
    public Image[] dockSlots;
    public Button dockLeft;
    public Button dockRight;
    public Sprite dockNormal, dockSelected, dockLocked;           // optional sprite swaps

    [Header("Warp")]
    public CanvasGroup warpGroup;
    public RectTransform warpStreakRoot;
    public Image warpStreakTemplate;
    public Image warpFlash;

    [Header("Back")]
    public Button backButton;

    [Header("Audio (optional overrides; synthesized placeholders are used when empty)")]
    public AudioSource sfxSource;
    public AudioSource loopSource;
    public AudioClip selectWhoosh;
    public AudioClip cardSlideClip;
    public AudioClip chargeLoop;
    public AudioClip warpClip;

    private static readonly Color Accent = new Color(0.36f, 0.78f, 1f, 1f);
    private static readonly Color DimBlue = new Color(0.60f, 0.68f, 0.80f, 1f);
    private static readonly Color Gold = new Color(1f, 0.82f, 0.30f, 1f);

    private Vector2 pan;
    private Vector2 panVelocity;
    private bool dragging;
    private float focusT;
    private MissionNode focusNode;
    private int selected = -1;
    private int recommended = -1;
    private bool cardOpen;
    private bool launching;
    private Coroutine focusRoutine;
    private Coroutine cardRoutine;
    private CanvasGroup[] nodeGroups;
    private Color[] ringBase;

    // ---------- lifecycle ----------

    void Awake()
    {
        if (selectWhoosh == null) selectWhoosh = MissionSelectSfx.Whoosh();
        if (cardSlideClip == null) cardSlideClip = MissionSelectSfx.CardSlide();
        if (chargeLoop == null) chargeLoop = MissionSelectSfx.ChargeLoop();
        if (warpClip == null) warpClip = MissionSelectSfx.Warp();

        if (missions == null || missions.Length == 0 || nodes == null)
        {
            Debug.LogError("[MissionSelect] No missions/nodes assigned.");
            return;
        }

        recommended = RecommendedIndex();
        int n = Mathf.Min(missions.Length, nodes.Length);
        nodeGroups = new CanvasGroup[n];
        ringBase = new Color[n];
        for (int i = 0; i < n; i++)
        {
            var node = nodes[i];
            MissionNodeState state = !IsUnlocked(i) ? MissionNodeState.Locked
                : MissionProgressStore.IsCompleted(missions[i]) ? MissionNodeState.Completed
                : MissionNodeState.Available;
            node.Setup(missions[i], i, state, i == recommended, node.orbitRadius, node.angleDeg, node.degreesPerSecond, null);
            node.Clicked += OnNodeClicked;

            nodeGroups[i] = node.GetComponent<CanvasGroup>();
            if (nodeGroups[i] == null) nodeGroups[i] = node.gameObject.AddComponent<CanvasGroup>();

            if (orbitRings != null && i < orbitRings.Length && orbitRings[i] != null)
            {
                var ring = orbitRings[i];
                if (state == MissionNodeState.Locked)
                {
                    if (ringDashed != null) ring.sprite = ringDashed;
                    ringBase[i] = new Color(0.55f, 0.65f, 0.85f, 0.30f);
                }
                else
                {
                    if (ringSolid != null) ring.sprite = ringSolid;
                    ringBase[i] = state == MissionNodeState.Completed
                        ? new Color(Accent.r, Accent.g, Accent.b, 0.95f)
                        : new Color(Accent.r, Accent.g, Accent.b, 0.50f);
                }
                ring.color = ringBase[i];
            }
        }

        if (backButton != null) backButton.onClick.AddListener(OnBack);
        if (dockLeft != null) dockLeft.onClick.AddListener(delegate { SelectRelative(-1); });
        if (dockRight != null) dockRight.onClick.AddListener(delegate { SelectRelative(1); });
        if (dockSlots != null)
        {
            for (int i = 0; i < dockSlots.Length; i++)
            {
                int idx = i;
                var b = dockSlots[i] != null ? dockSlots[i].GetComponent<Button>() : null;
                if (b != null) b.onClick.AddListener(delegate { Select(idx); });
            }
        }
        if (holdButton != null)
        {
            holdButton.HoldStarted += OnHoldStarted;
            holdButton.HoldProgress += OnHoldProgress;
            holdButton.HoldCancelled += OnHoldCancelled;
            holdButton.HoldCompleted += OnHoldCompleted;
        }

        if (dimOverlay != null) SetAlpha(dimOverlay, 0f);
        if (warpGroup != null) { warpGroup.alpha = 0f; warpGroup.blocksRaycasts = false; warpGroup.interactable = false; }
        if (warpFlash != null) SetAlpha(warpFlash, 0f);
        if (warpStreakTemplate != null) warpStreakTemplate.gameObject.SetActive(false);
        SetCardX(cardHiddenX);
        if (cardGroup != null) { cardGroup.alpha = 0f; cardGroup.blocksRaycasts = false; }
    }

    void Start()
    {
        RefreshDock();
        StartCoroutine(DriftRocketRoutine());
    }

    void Update()
    {
        // Inertia pan (only while the map is not zoomed on a node).
        if (!dragging && focusT < 0.01f)
        {
            pan += panVelocity * Time.unscaledDeltaTime;
            panVelocity *= Mathf.Exp(-4f * Time.unscaledDeltaTime);
            ClampPan();
        }

#if ENABLE_LEGACY_INPUT_MANAGER
        if (!launching && Input.GetKeyDown(KeyCode.Escape))
        {
            if (cardOpen) Deselect(); else OnBack();
        }
#endif
    }

    void LateUpdate()
    {
        if (mapRoot == null) return;

        float scale = Mathf.Lerp(1f, zoomMax, focusT);
        Vector2 target = pan;
        if (focusNode != null)
        {
            Vector2 p = ((RectTransform)focusNode.transform).anchoredPosition;
            Vector2 focused = focusPoint - p * scale;
            target = Vector2.Lerp(pan, focused, focusT);
        }
        mapRoot.localScale = new Vector3(scale, scale, 1f);
        mapRoot.anchoredPosition = target;
        if (starfield != null) starfield.Pan = target;

        // "Blur" substitute (UI Image only, no blur shader): dim the starfield and fade every other node/ring.
        if (dimOverlay != null) SetAlpha(dimOverlay, dimAlpha * focusT);
        if (nodeGroups != null)
        {
            for (int i = 0; i < nodeGroups.Length; i++)
            {
                bool isFocus = nodes[i] == focusNode;
                float d = isFocus ? 0f : focusT;
                nodeGroups[i].alpha = Mathf.Lerp(1f, 0.25f, d);
                if (orbitRings != null && i < orbitRings.Length && orbitRings[i] != null)
                {
                    var c = ringBase[i];
                    c.a *= Mathf.Lerp(1f, isFocus ? 1f : 0.3f, focusT);
                    orbitRings[i].color = c;
                }
            }
        }
    }

    // ---------- progress helpers ----------

    // First mission is always open; the rest open when the previous one is completed.
    private bool IsUnlocked(int index)
    {
        if (index <= 0) return true;
        return MissionProgressStore.IsCompleted(missions[index - 1]);
    }

    private int RecommendedIndex()
    {
        for (int i = 0; i < missions.Length; i++)
            if (IsUnlocked(i) && !MissionProgressStore.IsCompleted(missions[i])) return i;
        return -1;
    }

    // ---------- pan ----------

    public void OnBeginDrag(PointerEventData e)
    {
        dragging = focusT < 0.05f && !launching;
        panVelocity = Vector2.zero;
    }

    public void OnDrag(PointerEventData e)
    {
        if (!dragging) return;
        float s = canvas != null ? canvas.scaleFactor : 1f;
        Vector2 d = e.delta / Mathf.Max(0.01f, s);
        pan += d;
        ClampPan();
        float dt = Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
        panVelocity = Vector2.Lerp(panVelocity, d / dt, 0.35f);
    }

    public void OnEndDrag(PointerEventData e) { dragging = false; }

    // Tap on empty map while a card is open closes it.
    public void OnPointerClick(PointerEventData e)
    {
        if (cardOpen && !launching) Deselect();
    }

    private void ClampPan()
    {
        pan.x = Mathf.Clamp(pan.x, -panLimit.x, panLimit.x);
        pan.y = Mathf.Clamp(pan.y, -panLimit.y, panLimit.y);
    }

    // ---------- selection ----------

    private void OnNodeClicked(MissionNode node)
    {
        if (launching) return;
        Select(node.Index);
    }

    public void SelectRelative(int dir)
    {
        if (launching) return;
        int start = selected >= 0 ? selected : (recommended >= 0 ? recommended : 0);
        int next = selected < 0 && dir != 0 ? start : start + dir;
        Select(Mathf.Clamp(next, 0, missions.Length - 1));
    }

    public void Select(int index)
    {
        if (launching || index < 0 || index >= missions.Length || index >= nodes.Length) return;
        if (index == selected && cardOpen) return;

        bool wasOpen = cardOpen;
        selected = index;
        focusNode = nodes[index];
        panVelocity = Vector2.zero;
        MissionProgressStore.SetLastSelectedIndex(index);
        for (int i = 0; i < nodes.Length; i++) nodes[i].SetSelected(i == index);

        PlaySfx(selectWhoosh, 0.8f);
        FillCard(index);
        RefreshDock();
        if (holdButton != null) holdButton.ResetState();

        if (focusRoutine != null) StopCoroutine(focusRoutine);
        focusRoutine = StartCoroutine(AnimateFocus(1f, 0.55f));

        if (cardRoutine != null) StopCoroutine(cardRoutine);
        cardRoutine = StartCoroutine(wasOpen ? CardRefresh() : CardSlide(true));
        cardOpen = true;
    }

    public void Deselect()
    {
        if (selected < 0 || launching) return;
        selected = -1;
        for (int i = 0; i < nodes.Length; i++) nodes[i].SetSelected(false);
        if (holdButton != null) holdButton.CancelHold();
        RefreshDock();

        if (focusRoutine != null) StopCoroutine(focusRoutine);
        focusRoutine = StartCoroutine(AnimateFocus(0f, 0.45f));
        if (cardRoutine != null) StopCoroutine(cardRoutine);
        cardRoutine = StartCoroutine(CardSlide(false));
        cardOpen = false;
    }

    private IEnumerator AnimateFocus(float target, float duration)
    {
        float start = focusT;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            focusT = Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t / duration));
            yield return null;
        }
        focusT = target;
        if (target <= 0f) focusNode = null;
        focusRoutine = null;
    }

    // ---------- card ----------

    private void FillCard(int i)
    {
        var m = missions[i];
        bool locked = !IsUnlocked(i);
        bool done = MissionProgressStore.IsCompleted(m);

        if (cardTitle != null) cardTitle.text = m.title.ToUpper();
        if (cardObjective != null)
        {
            string text = m.description;
            if (m.fuelLimit > 0) text += "\n\nFuel limit: " + m.fuelLimit;
            if (m.timeLimit > 0) text += "\nTime limit: " + m.timeLimit + "s";
            cardObjective.text = text;
        }
        if (cardReward != null) cardReward.text = m.creditReward + " CREDITS   +" + m.xpReward + " XP";

        int diff = Mathf.Clamp(m.difficulty, 1, 3);
        if (difficultyIcons != null)
            for (int k = 0; k < difficultyIcons.Length; k++) SetIcon(difficultyIcons[k], k < diff, difficultyOn, difficultyOff, Accent);

        int stars = MissionProgressStore.GetBestStars(m);
        if (bestStarIcons != null)
            for (int k = 0; k < bestStarIcons.Length; k++) SetIcon(bestStarIcons[k], k < stars, starOn, starOff, Gold);

        if (cardStatus != null)
        {
            if (locked)
            {
                cardStatus.text = "LOCKED  -  COMPLETE " + missions[i - 1].title.ToUpper() + " FIRST";
                cardStatus.color = new Color(1f, 0.55f, 0.45f, 1f);
            }
            else if (done) { cardStatus.text = "COMPLETED"; cardStatus.color = new Color(0.29f, 0.87f, 0.5f, 1f); }
            else { cardStatus.text = i == recommended ? "RECOMMENDED NEXT MISSION" : "READY"; cardStatus.color = DimBlue; }
        }
        if (holdButton != null) holdButton.SetInteractable(!locked, locked ? "LOCKED" : "HOLD TO LAUNCH");
    }

    private static void SetIcon(Image img, bool on, Sprite onSprite, Sprite offSprite, Color onColor)
    {
        if (img == null) return;
        Sprite s = on ? onSprite : offSprite;
        if (s != null) img.sprite = s;
        img.color = on ? onColor : new Color(onColor.r, onColor.g, onColor.b, 0.2f);
    }

    private IEnumerator CardSlide(bool show)
    {
        if (card == null) yield break;
        if (show) { PlaySfx(cardSlideClip, 0.7f); if (cardGroup != null) cardGroup.blocksRaycasts = true; }
        else if (cardGroup != null) cardGroup.blocksRaycasts = false;

        float from = card.anchoredPosition.x;
        float to = show ? cardShownX : cardHiddenX;
        float fromA = cardGroup != null ? cardGroup.alpha : 1f;
        float toA = show ? 1f : 0f;
        float dur = show ? 0.4f : 0.3f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / dur);
            float e = show ? 1f - Mathf.Pow(1f - k, 3f) : k * k;
            SetCardX(Mathf.Lerp(from, to, e));
            if (cardGroup != null) cardGroup.alpha = Mathf.Lerp(fromA, toA, Mathf.Clamp01(k * 1.6f));
            yield return null;
        }
        SetCardX(to);
        if (cardGroup != null) cardGroup.alpha = toA;
        cardRoutine = null;
    }

    private IEnumerator CardRefresh()
    {
        if (cardGroup == null) yield break;
        float t = 0f;
        while (t < 0.25f)
        {
            t += Time.unscaledDeltaTime;
            cardGroup.alpha = Mathf.Lerp(0.35f, 1f, t / 0.25f);
            yield return null;
        }
        cardGroup.alpha = 1f;
        cardRoutine = null;
    }

    private void SetCardX(float x)
    {
        if (card == null) return;
        var p = card.anchoredPosition; p.x = x; card.anchoredPosition = p;
    }

    // ---------- dock ----------

    private void RefreshDock()
    {
        if (dockSlots != null)
        {
            for (int i = 0; i < dockSlots.Length; i++)
            {
                var slot = dockSlots[i];
                if (slot == null) continue;
                bool locked = i >= missions.Length || !IsUnlocked(i);
                bool sel = i == selected;
                Sprite s = locked ? dockLocked : sel ? dockSelected : dockNormal;
                if (s != null) slot.sprite = s;
                slot.color = locked ? new Color(0.35f, 0.4f, 0.55f, 0.8f) : sel ? Accent : new Color(0.75f, 0.85f, 1f, 1f);
                slot.rectTransform.localScale = Vector3.one * (sel ? 1.18f : 1f);
                var lockT = slot.transform.Find("Lock");
                if (lockT != null) lockT.gameObject.SetActive(locked);
                var numT = slot.transform.Find("Num");
                if (numT != null) numT.gameObject.SetActive(!locked);
            }
        }
        int cur = selected >= 0 ? selected : (recommended >= 0 ? recommended : 0);
        if (dockLeft != null) dockLeft.interactable = selected >= 0 && cur > 0;
        if (dockRight != null) dockRight.interactable = cur < missions.Length - 1;
    }

    // ---------- hold to launch ----------

    private void OnHoldStarted()
    {
        if (loopSource == null || chargeLoop == null) return;
        loopSource.clip = chargeLoop;
        loopSource.loop = true;
        loopSource.volume = 0.6f;
        loopSource.pitch = 0.8f;
        loopSource.Play();
    }

    private void OnHoldProgress(float p, int count)
    {
        if (loopSource != null) loopSource.pitch = Mathf.Lerp(0.8f, 1.7f, p);
    }

    private void OnHoldCancelled()
    {
        if (loopSource != null) loopSource.Stop();
    }

    private void OnHoldCompleted()
    {
        if (loopSource != null) loopSource.Stop();
        if (selected >= 0 && !launching) StartCoroutine(LaunchRoutine(selected));
    }

    private IEnumerator LaunchRoutine(int index)
    {
        launching = true;
        var m = missions[index];
        if (dockLeft != null) dockLeft.interactable = false;
        if (dockRight != null) dockRight.interactable = false;
        if (backButton != null) backButton.interactable = false;

        PlaySfx(warpClip, 1f);
        if (warpGroup != null) warpGroup.blocksRaycasts = true;

        const int n = 64;
        var rts = new RectTransform[n];
        var imgs = new Image[n];
        var dirs = new Vector2[n];
        var speed = new float[n];
        var start = new float[n];
        if (warpStreakTemplate != null && warpStreakRoot != null)
        {
            for (int i = 0; i < n; i++)
            {
                var img = Instantiate(warpStreakTemplate, warpStreakRoot);
                img.gameObject.SetActive(true);
                float ang = Random.Range(0f, 360f);
                dirs[i] = new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad));
                speed[i] = Random.Range(0.7f, 1.4f);
                start[i] = Random.Range(40f, 220f);
                rts[i] = img.rectTransform;
                rts[i].localRotation = Quaternion.Euler(0f, 0f, ang);
                imgs[i] = img;
            }
        }

        const float dur = 1.5f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / dur);
            float e = k * k;
            if (warpGroup != null) warpGroup.alpha = Mathf.Clamp01(k * 5f);
            for (int i = 0; i < n; i++)
            {
                if (rts[i] == null) continue;
                float d = Mathf.Lerp(start[i], 1500f * speed[i], e);
                float len = Mathf.Lerp(30f, 620f * speed[i], e);
                rts[i].anchoredPosition = dirs[i] * d;
                rts[i].sizeDelta = new Vector2(len, 9f);
                var c = imgs[i].color; c.a = Mathf.Clamp01(k * 3f) * Mathf.Clamp01(0.35f + 0.5f * speed[i]);
                imgs[i].color = c;
            }
            if (warpFlash != null && k > 0.72f) SetAlpha(warpFlash, (k - 0.72f) / 0.28f);
            yield return null;
        }
        if (warpFlash != null) SetAlpha(warpFlash, 1f);

        // Same hand-off as OrbitMissionCardUI.StartMission().
        MissionLoopController.SelectMission(m);
        MissionSelectManager.SelectedMission = null;
        SceneTransition.Load(gameScene);
    }

    // ---------- misc ----------

    private void OnBack()
    {
        if (launching) return;
        UISound.PlayBack();
        SceneTransition.Load(mainMenuScene);
    }

    private void PlaySfx(AudioClip clip, float volume)
    {
        if (sfxSource != null && clip != null) sfxSource.PlayOneShot(clip, volume);
    }

    private static void SetAlpha(Image img, float a)
    {
        var c = img.color; c.a = a; img.color = c;
    }

    // Faint rocket silhouette that drifts from one orbit to another.
    private IEnumerator DriftRocketRoutine()
    {
        if (driftRocket == null || nodes == null || nodes.Length < 2) yield break;
        var img = driftRocket.GetComponent<Image>();
        if (img == null) yield break;
        Color baseC = new Color(0.7f, 0.82f, 1f, 1f);
        img.color = new Color(baseC.r, baseC.g, baseC.b, 0f);

        while (true)
        {
            yield return new WaitForSecondsRealtime(Random.Range(2f, 5f));
            int a = Random.Range(0, nodes.Length);
            int b = (a + Random.Range(1, nodes.Length)) % nodes.Length;
            float r0 = nodes[a].orbitRadius, r1 = nodes[b].orbitRadius;
            float squash = nodes[a].verticalSquash;
            float a0 = Random.Range(0f, 360f);
            float sweep = Random.Range(50f, 100f) * (Random.value < 0.5f ? 1f : -1f);
            float dur = Random.Range(12f, 18f);
            float t = 0f;
            Vector2 prev = Polar(r0, a0, squash);
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / dur);
                float s = Mathf.SmoothStep(0f, 1f, k);
                Vector2 p = Polar(Mathf.Lerp(r0, r1, s), a0 + sweep * s, squash);
                driftRocket.anchoredPosition = p;
                Vector2 d = p - prev;
                if (d.sqrMagnitude > 0.0001f)
                    driftRocket.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
                prev = p;
                img.color = new Color(baseC.r, baseC.g, baseC.b, 0.4f * Mathf.Sin(Mathf.PI * k));
                yield return null;
            }
            img.color = new Color(baseC.r, baseC.g, baseC.b, 0f);
        }
    }

    private static Vector2 Polar(float r, float deg, float squash)
    {
        float rad = deg * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(rad) * r, Mathf.Sin(rad) * r * squash);
    }
}
