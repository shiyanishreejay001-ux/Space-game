using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// ORBIT MENU - the main navigation lives on a glowing ring that circles Earth.
/// The five main buttons (PLAY, MISSIONS, SPACE ACADEMY, TUTORIAL, SETTINGS) become nodes on the ring:
/// the one at the front is the selected one. Rotate with A/D, arrow keys, mouse wheel or by dragging;
/// click a side node to bring it to the front, click (or press Enter) on the front node to use it.
/// PLAY triggers the lift-off sequence (OrbitLiftoff) before the normal PlayFirstMission() flow.
///
/// It re-uses the existing Buttons, their sprites, fonts and onClick wiring, so nothing in the
/// existing menu logic is rewritten. Attach to the MainNavigation object.
/// </summary>
[DisallowMultipleComponent]
public class OrbitMenuController : MonoBehaviour
{
    [Header("Ring layout (canvas units from canvas centre)")]
    [SerializeField] private Vector2 ringCenter = new Vector2(0f, -145f);
    [SerializeField] private float radiusX = 680f;
    [SerializeField] private float radiusY = 165f;
    [SerializeField] private float frontScale = 1.12f;
    [SerializeField] private float backScale = 0.5f;
    [SerializeField, Range(0f, 1f)] private float backAlpha = 0.3f;
    [SerializeField] private float floatAmplitude = 4f;

    [Header("Motion")]
    [SerializeField] private float smoothTime = 0.28f;
    [SerializeField] private float dragDegreesPerPixel = 0.18f;
    [SerializeField] private float satellitePeriod = 16f;

    [Header("Style (same blue family as the existing UI)")]
    [SerializeField] private Color accent = new Color(0.36f, 0.78f, 1f, 1f);
    [SerializeField] private Color dimTint = new Color(0.62f, 0.76f, 1f, 1f);

    [Header("Wiring (auto-filled when empty)")]
    [SerializeField] private List<Button> nodeButtons = new List<Button>();
    [SerializeField] private Button playButton;
    [SerializeField] private OrbitLiftoff liftoff;
    [SerializeField] private MainMenuNavigation navigation;

    private class Node
    {
        public Button button;
        public RectTransform rt;
        public CanvasGroup group;
        public Image image;
        public OrbitNode pointer;
        public float hover;
        public float depth;
    }

    private readonly List<Node> nodes = new List<Node>();
    private int[] lastOrder;
    private int[] order;

    private MenuPanel[] panels = new MenuPanel[0];

    private RectTransform ringRt;
    private Image satelliteA;
    private Image satelliteB;
    private TextMeshProUGUI caption;
    private TextMeshProUGUI hint;
    private int leadingChildren;

    private OrbitFx fx;
    private Sprite ringSprite;

    private int k;                 // unbounded selection counter
    private float step;            // degrees between nodes
    private float angle;           // current ring rotation (degrees)
    private float targetAngle;
    private float angleVel;
    private bool dragging;
    private float captionAlpha;
    private float nextScrollTime;

    public int Selected => nodes.Count == 0 ? 0 : ((k % nodes.Count) + nodes.Count) % nodes.Count;

    // ------------------------------------------------------------------ setup

    private void Awake()
    {
        if (nodeButtons.Count == 0)
        {
            foreach (Transform child in transform)
            {
                var b = child.GetComponent<Button>();
                if (b != null) nodeButtons.Add(b);
            }
        }

        if (playButton == null) playButton = nodeButtons.Find(b => b.name.Contains("Play"));
        if (liftoff == null) liftoff = GetComponent<OrbitLiftoff>();
        if (navigation == null) navigation = GetComponent<MainMenuNavigation>();

        var v = GetComponent<VerticalLayoutGroup>();
        if (v != null) v.enabled = false;
        var f = GetComponent<ContentSizeFitter>();
        if (f != null) f.enabled = false;

        for (int i = 0; i < nodeButtons.Count; i++)
        {
            var b = nodeButtons[i];
            var n = new Node
            {
                button = b,
                rt = b.GetComponent<RectTransform>(),
                image = b.GetComponent<Image>()
            };

            n.group = b.GetComponent<CanvasGroup>();
            if (n.group == null) n.group = b.gameObject.AddComponent<CanvasGroup>();

            n.rt.anchorMin = n.rt.anchorMax = n.rt.pivot = new Vector2(0.5f, 0.5f);

            // The ring owns position/scale now, so the old hover-scale helper and the Button's own click
            // path are switched off. Clicks come through OrbitNode and invoke the same onClick events.
            var polish = b.GetComponent<MainMenuButtonPolish>();
            if (polish != null) polish.enabled = false;
            b.enabled = false;

            n.pointer = b.GetComponent<OrbitNode>();
            if (n.pointer == null) n.pointer = b.gameObject.AddComponent<OrbitNode>();
            n.pointer.owner = this;
            n.pointer.index = i;

            nodes.Add(n);
        }

        step = nodes.Count > 0 ? 360f / nodes.Count : 360f;
        order = new int[nodes.Count];
        lastOrder = new int[nodes.Count];
        for (int i = 0; i < lastOrder.Length; i++) lastOrder[i] = -1;
    }

    private void Start()
    {
        panels = FindObjectsByType<MenuPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        BuildVisuals();
        AttachDragSurface();

        fx = GetComponent<OrbitFx>();
        if (fx == null) fx = gameObject.AddComponent<OrbitFx>();
        fx.Init(this);

        // Start with PLAY at the front.
        int playIndex = playButton != null ? nodeButtons.IndexOf(playButton) : 0;
        k = Mathf.Max(0, playIndex);
        targetAngle = angle = -k * step;
        OnSelectionChanged(true);
        Layout(0f);
    }

    private void BuildVisuals()
    {
        TMP_FontAsset font = null;
        foreach (var n in nodes)
        {
            var label = n.button.GetComponentInChildren<TMP_Text>(true);
            if (label != null && label.font != null) { font = label.font; break; }
        }

        var glow = OrbitSprites.Glow(64);

        // Orbit line
        var ringGo = new GameObject("OrbitRing", typeof(RectTransform));
        ringGo.transform.SetParent(transform, false);
        ringRt = ringGo.GetComponent<RectTransform>();
        ringRt.anchorMin = ringRt.anchorMax = ringRt.pivot = new Vector2(0.5f, 0.5f);
        ringRt.anchoredPosition = ringCenter;
        var ringImg = ringGo.AddComponent<Image>();
        ringImg.sprite = OrbitSprites.Ring(radiusX, radiusY);
        ringSprite = ringImg.sprite;
        ringImg.color = new Color(accent.r, accent.g, accent.b, 0.55f);
        ringImg.raycastTarget = false;
        ringRt.sizeDelta = new Vector2(ringImg.sprite.rect.width, ringImg.sprite.rect.height);
        ringRt.SetAsFirstSibling();

        // Two satellites gliding along the ring
        satelliteA = MakeGlow("SatelliteA", glow, 70f);
        satelliteB = MakeGlow("SatelliteB", glow, 44f);
        leadingChildren = 3;

        // Caption + hint
        caption = MakeText("OrbitCaption", font, 28f, 8f);
        caption.rectTransform.sizeDelta = new Vector2(1000f, 50f);
        caption.rectTransform.anchoredPosition = new Vector2(0f, ringCenter.y - 30f);

        hint = MakeText("OrbitHint", font, 18f, 5f);
        hint.rectTransform.sizeDelta = new Vector2(1400f, 40f);
        hint.rectTransform.anchoredPosition = new Vector2(0f, -488f);
        hint.color = new Color(0.8f, 0.9f, 1f, 0.55f);
        hint.text = "A / D  OR  DRAG  TO  ORBIT        ENTER  TO  SELECT";
    }

    private Image MakeGlow(string objName, Sprite sprite, float size)
    {
        var go = new GameObject(objName, typeof(RectTransform));
        go.transform.SetParent(transform, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(size, size);
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.color = accent;
        img.raycastTarget = false;
        rt.SetSiblingIndex(1);
        return img;
    }

    private TextMeshProUGUI MakeText(string objName, TMP_FontAsset font, float size, float spacing)
    {
        var go = new GameObject(objName, typeof(RectTransform));
        go.transform.SetParent(transform, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        var t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size;
        t.characterSpacing = spacing;
        t.alignment = TextAlignmentOptions.Center;
        t.color = new Color(accent.r, accent.g, accent.b, 0f);
        t.raycastTarget = false;
        return t;
    }

    private void AttachDragSurface()
    {
        var canvas = GetComponentInParent<Canvas>();
        if (canvas == null) return;
        var bg = canvas.rootCanvas.transform.Find("background");
        if (bg == null) return;
        var surface = bg.GetComponent<OrbitNode>();
        if (surface == null) surface = bg.gameObject.AddComponent<OrbitNode>();
        surface.owner = this;
        surface.index = -1;
    }

    // ------------------------------------------------------------------ read-only info for OrbitFx

    public int NodeCount => nodes.Count;
    public Vector2 RingCenter => ringCenter;
    public Color Accent => accent;
    public Sprite RingSprite => ringSprite;
    public bool InteractionLocked => Locked();
    public void AddLeadingChild() { leadingChildren++; }

    public Vector2 NodePosition(int i) => nodes[i].rt.anchoredPosition;
    public Vector2 NodeSize(int i) => Vector2.Scale(nodes[i].rt.rect.size, nodes[i].rt.localScale);
    public float NodeHover(int i) => nodes[i].hover;
    public float NodeDepth(int i) => nodes[i].depth;
    public float NodeAlpha(int i) => nodes[i].group != null ? nodes[i].group.alpha : 1f;

    // ------------------------------------------------------------------ input from OrbitNode

    public void NodeHovered(int index)
    {
        if (Locked()) return;
        UISound.PlayHover();
        if (fx != null) fx.OnHover(index);
    }

    public void NodeClicked(int index)
    {
        if (Locked() || index < 0 || index >= nodes.Count) return;

        if (index != Selected) SelectNode(index);
        else Activate(index);
    }

    public void BeginDrag()
    {
        if (Locked()) return;
        dragging = true;
    }

    public void Drag(float deltaX)
    {
        if (!dragging) return;
        targetAngle += deltaX * dragDegreesPerPixel;
    }

    public void EndDrag()
    {
        if (!dragging) return;
        dragging = false;
        k = Mathf.RoundToInt(-targetAngle / step);
        targetAngle = -k * step;
        if (fx != null) fx.OnRotate();
        OnSelectionChanged(false);
    }

    // ------------------------------------------------------------------ logic

    private bool Locked()
    {
        if (liftoff != null && liftoff.IsRunning) return true;
        for (int i = 0; i < panels.Length; i++)
        {
            if (panels[i] != null && panels[i].IsOpen) return true;
        }
        return false;
    }

    private void SelectNode(int index)
    {
        int diff = index - Selected;
        if (diff > nodes.Count / 2) diff -= nodes.Count;
        else if (diff < -nodes.Count / 2) diff += nodes.Count;
        MoveBy(diff);
    }

    private void MoveBy(int delta)
    {
        if (delta == 0) return;
        k += delta;
        targetAngle = -k * step;
        UISound.PlayHover();
        if (fx != null) fx.OnRotate();
        OnSelectionChanged(false);
    }

    private void Activate(int index)
    {
        UISound.PlayClick();
        if (fx != null) fx.OnActivate(index);
        var b = nodeButtons[index];

        if (b == playButton && liftoff != null)
        {
            liftoff.Play(OnLaunchComplete);
            return;
        }

        b.onClick.Invoke();
    }

    private void OnLaunchComplete()
    {
        if (navigation != null) navigation.PlayFirstMission();
        else if (playButton != null) playButton.onClick.Invoke();
    }

    private void OnSelectionChanged(bool instant)
    {
        if (caption == null || nodes.Count == 0) return;
        caption.text = DescriptionFor(nodeButtons[Selected].name);
        if (instant) captionAlpha = 1f;
        else captionAlpha = 0f;
    }

    private static string DescriptionFor(string objectName)
    {
        string n = objectName.ToLowerInvariant();
        if (n.Contains("play")) return "LAUNCH INTO YOUR NEXT FLIGHT";
        if (n.Contains("mission")) return "CHOOSE YOUR FLIGHT PLAN";
        if (n.Contains("academy")) return "LEARN HOW ORBITS REALLY WORK";
        if (n.Contains("tutorial")) return "YOUR FIRST STEPS IN SPACE";
        if (n.Contains("setting")) return "SOUND  AND  GRAPHICS";
        return objectName.ToUpperInvariant();
    }

    // ------------------------------------------------------------------ per-frame

    private void Update()
    {
        if (nodes.Count == 0) return;
        float dt = Time.unscaledDeltaTime;

        if (!Locked()) HandleKeys();

        float st = dragging ? 0.06f : smoothTime;
        angle = Mathf.SmoothDamp(angle, targetAngle, ref angleVel, st, Mathf.Infinity, dt);

        Layout(dt);
        UpdateSatellites();

        if (caption != null)
        {
            captionAlpha = Mathf.MoveTowards(captionAlpha, 1f, dt * 4f);
            var c = caption.color;
            c.a = captionAlpha;
            caption.color = c;
        }
    }

    private void HandleKeys()
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) MoveBy(1);
        else if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) MoveBy(-1);

        float wheel = Input.mouseScrollDelta.y;
        if (Mathf.Abs(wheel) > 0.5f && Time.unscaledTime >= nextScrollTime)
        {
            MoveBy(wheel > 0f ? -1 : 1);
            nextScrollTime = Time.unscaledTime + 0.18f;
        }

        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
        {
            Activate(Selected);
        }
#endif
    }

    private void Layout(float dt)
    {
        for (int i = 0; i < nodes.Count; i++)
        {
            var n = nodes[i];
            float a = (i * step + angle) * Mathf.Deg2Rad;
            float c = Mathf.Cos(a);
            float s = Mathf.Sin(a);
            float d = (c + 1f) * 0.5f;       // 1 = front, 0 = back
            n.depth = d;

            n.hover = Mathf.MoveTowards(n.hover, (n.pointer != null && n.pointer.Hovered) ? 1f : 0f, dt * 8f);

            float scale = Mathf.Lerp(backScale, frontScale, Mathf.SmoothStep(0f, 1f, d)) * (1f + 0.05f * n.hover) * (fx != null ? fx.Punch(i) : 1f);
            float bob = Mathf.Sin(Time.unscaledTime * 1.3f + i * 1.7f) * floatAmplitude * d;

            n.rt.anchoredPosition = ringCenter + new Vector2(s * radiusX, -c * radiusY + bob);
            n.rt.localScale = Vector3.one * scale;
            n.group.alpha = Mathf.Max(Mathf.Lerp(backAlpha, 1f, Mathf.Pow(d, 0.8f)), n.hover * 0.85f);
            if (n.image != null) n.image.color = Color.Lerp(dimTint, Color.white, Mathf.Max(d * d, n.hover * 0.8f));
        }

        // draw order: far nodes first
        for (int i = 0; i < order.Length; i++) order[i] = i;
        System.Array.Sort(order, (x, y) => nodes[x].depth.CompareTo(nodes[y].depth));

        bool changed = false;
        for (int i = 0; i < order.Length; i++)
        {
            if (order[i] != lastOrder[i]) { changed = true; break; }
        }

        if (changed)
        {
            for (int i = 0; i < order.Length; i++)
            {
                nodes[order[i]].rt.SetSiblingIndex(leadingChildren + i);
                lastOrder[i] = order[i];
            }
        }
    }

    private void UpdateSatellites()
    {
        float t = Time.unscaledTime / Mathf.Max(1f, satellitePeriod) * Mathf.PI * 2f;
        PlaceSatellite(satelliteA, t, 1f);
        PlaceSatellite(satelliteB, t * 0.62f + Mathf.PI, 0.7f);
    }

    private void PlaceSatellite(Image img, float a, float size)
    {
        if (img == null) return;
        float c = Mathf.Cos(a);
        float s = Mathf.Sin(a);
        float d = (c + 1f) * 0.5f;
        var rt = img.rectTransform;
        rt.anchoredPosition = ringCenter + new Vector2(s * radiusX, -c * radiusY);
        rt.localScale = Vector3.one * Mathf.Lerp(0.45f, 1f, d) * size;
        var col = accent;
        col.a = Mathf.Lerp(0.25f, 1f, d);
        img.color = col;
    }
}
