using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Phase C - Solar System Explorer scene.
// Builds a compressed (NOT to scale) solar system plus the learning UI at runtime:
//   C1 planet data (PlanetDatabase), C2 info cards, C3 explorer log,
//   C4 light-time panel, C5 true-size compare circles.
// All numbers shown are real values from PlanetData / UnitConverter.
public class SolarExplorerController : MonoBehaviour
{
    [Header("Assets (assigned by the scene builder)")]
    public Material[] bodyMaterials;     // index = PlanetData.order
    public Material starMaterial;
    public Material lineMaterial;
    public string menuScene = "main menu";

    [Header("Motion")]
    public float orbitSpeed = 1f;
    public float spinSpeed = 15f;

    class Body
    {
        public PlanetData data;
        public Transform t;
        public Body parent;
        public float orbitR, angle, speed, size;
        public Button btn; public Image btnImg;
        public TMP_Text label;
    }

    const string VisitedKey = "SolarExplorer_Visited";
    const float VoyagerKmPerS = 17f;

    readonly List<Body> bodies = new List<Body>();
    readonly HashSet<int> visited = new HashSet<int>();
    Body selected;
    bool paused;
    Camera cam;
    Light headLight;
    UITheme th;
    TMP_FontAsset font;
    Canvas canvas;
    Sprite circleSprite;
    Vector3 smoothLook = Vector3.zero;

    // UI
    TMP_Text cardTitle, cardType, cardStats, cardFact, circleCaption, lightLines, signalText, logTitle, logText, hintText, pauseLabel;
    RectTransform circleSel, circleEarth, logFill, signalDot;
    Image circleSelImg;
    Button signalBtn;
    float signalT = -1f, signalDur = 1f;
    double signalLightSeconds;

    static readonly Vector3 OverviewPos = new Vector3(0f, 125f, -140f);

    void Start()
    {
        th = UITheme.Current;
        font = th != null ? th.font : null;
        LoadVisited();
        BuildWorld();
        BuildUI();
        ShowOverview();
        smoothLook = Vector3.zero;
        cam.transform.position = OverviewPos;
        cam.transform.LookAt(smoothLook);
    }

    // ------------------------------------------------------------------ world
    void BuildWorld()
    {
        cam = Camera.main;
        if (cam == null)
        {
            var go = new GameObject("Main Camera"); go.tag = "MainCamera";
            cam = go.AddComponent<Camera>(); go.AddComponent<AudioListener>();
        }
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.015f, 0.02f, 0.06f);
        cam.farClipPlane = 1500f;
        cam.fieldOfView = 50f;

        headLight = FindFirstObjectByType<Light>();
        if (headLight == null) { var lg = new GameObject("Light"); headLight = lg.AddComponent<Light>(); }
        headLight.type = LightType.Directional; headLight.intensity = 1.4f; headLight.shadows = LightShadows.None;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.16f, 0.17f, 0.24f);

        BuildStars();

        foreach (var d in PlanetDatabase.All)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = d.displayName;
            var b = new Body { data = d, t = go.transform };
            bool isSun = d.order == 0, isMoon = d.bodyType == "Natural satellite";
            b.size = isSun ? 8f : (isMoon ? 0.9f : 0.5f + 1.5f * Mathf.Pow((float)d.DiameterVsEarth, 0.45f));
            go.transform.localScale = Vector3.one * b.size;

            var r = go.GetComponent<Renderer>();
            if (bodyMaterials != null && d.order < bodyMaterials.Length && bodyMaterials[d.order] != null) r.sharedMaterial = bodyMaterials[d.order];
            else r.material.color = d.accentColor;

            if (isMoon)
            {
                b.parent = bodies.Find(x => x.data.displayName == "Earth");
                b.orbitR = (b.parent != null ? b.parent.size : 2f) * 1.6f + 1.2f;
                b.speed = 60f;
            }
            else if (!isSun)
            {
                b.orbitR = 12f + 14f * Mathf.Sqrt((float)d.distanceFromSunAu);
                b.speed = 12f / Mathf.Pow((float)d.distanceFromSunAu, 0.75f);
                MakeOrbitLine(go.name, b.orbitR, d.accentColor);
            }
            b.angle = Random.Range(0f, 360f);
            bodies.Add(b);
        }
        UpdatePositions(0f);
    }

    void BuildStars()
    {
        var go = new GameObject("Stars");
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false; main.duration = 1f; main.startLifetime = 100000f; main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.4f, 1.4f);
        main.startColor = new Color(1f, 1f, 1f, 0.9f);
        main.maxParticles = 900;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission; em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 900) });
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 420f; sh.radiusThickness = 0f;
        var pr = go.GetComponent<ParticleSystemRenderer>();
        if (starMaterial != null) pr.sharedMaterial = starMaterial;
        ps.Play();
    }

    void MakeOrbitLine(string n, float radius, Color c)
    {
        var go = new GameObject("Orbit_" + n);
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = false; lr.loop = true; lr.positionCount = 128;
        lr.widthMultiplier = 0.18f; lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        for (int i = 0; i < 128; i++)
        {
            float a = i / 128f * Mathf.PI * 2f;
            lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
        }
        if (lineMaterial != null) lr.sharedMaterial = lineMaterial;
        c.a = 0.35f; lr.startColor = c; lr.endColor = c;
    }

    void UpdatePositions(float dt)
    {
        foreach (var b in bodies)
        {
            if (b.data.order == 0) continue;
            b.angle += b.speed * orbitSpeed * dt;
            float a = b.angle * Mathf.Deg2Rad;
            Vector3 centre = b.parent != null ? b.parent.t.position : Vector3.zero;
            b.t.position = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * b.orbitR;
        }
    }

    // --------------------------------------------------------------- UI build
    RectTransform NewRect(string n, Transform parent)
    {
        var go = new GameObject(n, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>(); rt.SetParent(parent, false); return rt;
    }

    static void Anchor(RectTransform rt, float x0, float y0, float x1, float y1)
    {
        rt.anchorMin = new Vector2(x0, y0); rt.anchorMax = new Vector2(x1, y1);
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }

    Image Panel(Transform parent, string n)
    {
        var rt = NewRect(n, parent);
        var img = rt.gameObject.AddComponent<Image>();
        if (th != null && th.panelSprite != null) { img.sprite = th.panelSprite; img.type = Image.Type.Sliced; img.color = Color.white; }
        else img.color = th != null ? th.panel : new Color(0.1f, 0.14f, 0.28f, 0.85f);
        return img;
    }

    TMP_Text Txt(Transform parent, string n, string s, float size, Color col, TextAlignmentOptions al)
    {
        var rt = NewRect(n, parent);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = s; t.fontSize = size; t.color = col; t.alignment = al;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Ellipsis;
        t.margin = new Vector4(14f, 4f, 14f, 4f);
        t.raycastTarget = false;
        return t;
    }

    Button Btn(Transform parent, string n, string label, float fontSize, UnityEngine.Events.UnityAction onClick, out TMP_Text txt, out Image img)
    {
        var rt = NewRect(n, parent);
        img = rt.gameObject.AddComponent<Image>();
        if (th != null && th.buttonSprite != null) { img.sprite = th.buttonSprite; img.type = Image.Type.Sliced; }
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        var cb = b.colors;
        cb.normalColor = th != null ? th.buttonNormal : new Color(0.14f, 0.19f, 0.37f);
        cb.highlightedColor = th != null ? th.buttonHover : new Color(0.18f, 0.27f, 0.5f);
        cb.pressedColor = th != null ? th.buttonPressed : new Color(0.1f, 0.56f, 0.7f);
        cb.disabledColor = th != null ? th.buttonDisabled : new Color(0.1f, 0.12f, 0.22f);
        cb.fadeDuration = 0.08f; b.colors = cb;
        b.onClick.AddListener(onClick);
        txt = Txt(rt, "Label", label, fontSize, th != null ? th.textPrimary : Color.white, TextAlignmentOptions.Center);
        Anchor(txt.rectTransform, 0, 0, 1, 1);
        return b;
    }

    void BuildUI()
    {
        Color cText = th != null ? th.textPrimary : Color.white;
        Color cSub = th != null ? th.textSecondary : new Color(0.6f, 0.65f, 0.78f);
        Color cAcc = th != null ? th.accent : new Color(1f, 0.62f, 0.11f);
        Color cPri = th != null ? th.primary : new Color(0.18f, 0.77f, 0.95f);

        var cgo = new GameObject("ExplorerCanvas");
        canvas = cgo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var sc = cgo.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
        cgo.AddComponent<GraphicRaycaster>();
        if (FindFirstObjectByType<EventSystem>() == null) { var es = new GameObject("EventSystem"); es.AddComponent<EventSystem>(); es.AddComponent<StandaloneInputModule>(); }

        // world labels layer (behind panels)
        var labels = NewRect("Labels", cgo.transform); Anchor(labels, 0, 0, 1, 1);
        foreach (var b in bodies)
        {
            var l = Txt(labels, "Label_" + b.data.displayName, b.data.displayName.ToUpperInvariant(), 18, cText, TextAlignmentOptions.Center);
            var rt = l.rectTransform; rt.anchorMin = rt.anchorMax = Vector2.zero; rt.sizeDelta = new Vector2(220, 30);
            l.margin = Vector4.zero; l.overflowMode = TextOverflowModes.Overflow; b.label = l;
        }

        // top bar
        var top = Panel(cgo.transform, "TopBar"); Anchor(top.rectTransform, 0, 0, 1, 1);
        top.rectTransform.anchorMin = new Vector2(0, 1); top.rectTransform.anchorMax = new Vector2(1, 1);
        top.rectTransform.offsetMin = new Vector2(20, -90); top.rectTransform.offsetMax = new Vector2(-20, -16);
        var title = Txt(top.transform, "Title", "SOLAR SYSTEM EXPLORER", 36, cPri, TextAlignmentOptions.Left); Anchor(title.rectTransform, 0.02f, 0, 0.5f, 1);
        TMP_Text t1; Image i1;
        var back = Btn(top.transform, "Back", "BACK", 22, () => SceneManager.LoadScene(menuScene), out t1, out i1); Anchor(back.GetComponent<RectTransform>(), 0.88f, 0.12f, 0.985f, 0.88f);
        var ov = Btn(top.transform, "Overview", "OVERVIEW", 20, ShowOverview, out t1, out i1); Anchor(ov.GetComponent<RectTransform>(), 0.64f, 0.12f, 0.78f, 0.88f);
        var ps = Btn(top.transform, "Pause", "PAUSE", 20, TogglePause, out pauseLabel, out i1); Anchor(ps.GetComponent<RectTransform>(), 0.79f, 0.12f, 0.87f, 0.88f);

        // left: body list + explorer log
        var left = Panel(cgo.transform, "ListPanel");
        left.rectTransform.anchorMin = new Vector2(0, 0); left.rectTransform.anchorMax = new Vector2(0, 1);
        left.rectTransform.offsetMin = new Vector2(20, 330); left.rectTransform.offsetMax = new Vector2(330, -106);
        var lt = Txt(left.transform, "Heading", "BODIES", 20, cSub, TextAlignmentOptions.Left); Anchor(lt.rectTransform, 0, 0.93f, 1, 1);
        int n = bodies.Count; float rowH = 0.93f / n;
        for (int i = 0; i < n; i++)
        {
            var body = bodies[i];
            TMP_Text lab; Image bi;
            var btn = Btn(left.transform, "Btn_" + body.data.displayName, body.data.displayName.ToUpperInvariant(), 22, () => Select(body), out lab, out bi);
            Anchor(btn.GetComponent<RectTransform>(), 0.04f, 0.93f - (i + 1) * rowH + 0.006f, 0.96f, 0.93f - i * rowH - 0.006f);
            body.btn = btn; body.btnImg = bi;
        }

        var log = Panel(cgo.transform, "LogPanel");
        log.rectTransform.anchorMin = new Vector2(0, 0); log.rectTransform.anchorMax = new Vector2(0, 0);
        log.rectTransform.offsetMin = new Vector2(20, 20); log.rectTransform.offsetMax = new Vector2(330, 318);
        logTitle = Txt(log.transform, "LogTitle", "EXPLORER LOG", 22, cAcc, TextAlignmentOptions.Left); Anchor(logTitle.rectTransform, 0, 0.82f, 1, 1);
        var track = NewRect("BarTrack", log.transform); Anchor(track, 0.05f, 0.72f, 0.95f, 0.80f);
        var tImg = track.gameObject.AddComponent<Image>(); tImg.color = th != null ? th.buttonDisabled : new Color(0.1f, 0.12f, 0.22f);
        logFill = NewRect("BarFill", track); Anchor(logFill, 0, 0, 0, 1);
        var fImg = logFill.gameObject.AddComponent<Image>(); fImg.color = th != null ? th.success : new Color(0.29f, 0.87f, 0.5f);
        logText = Txt(log.transform, "LogText", "", 17, cText, TextAlignmentOptions.TopLeft); Anchor(logText.rectTransform, 0, 0.22f, 1, 0.70f);
        var rs = Btn(log.transform, "ResetLog", "RESET LOG", 16, ResetLog, out t1, out i1); Anchor(rs.GetComponent<RectTransform>(), 0.25f, 0.04f, 0.75f, 0.18f);

        // right: info card with compare circles
        var card = Panel(cgo.transform, "InfoCard");
        card.rectTransform.anchorMin = new Vector2(1, 0); card.rectTransform.anchorMax = new Vector2(1, 1);
        card.rectTransform.offsetMin = new Vector2(-600, 360); card.rectTransform.offsetMax = new Vector2(-20, -106);
        cardTitle = Txt(card.transform, "Name", "", 40, cPri, TextAlignmentOptions.Left); Anchor(cardTitle.rectTransform, 0, 0.91f, 1, 1);
        cardType = Txt(card.transform, "Type", "", 20, cSub, TextAlignmentOptions.Left); Anchor(cardType.rectTransform, 0, 0.86f, 1, 0.92f);
        cardStats = Txt(card.transform, "Stats", "", 20, cText, TextAlignmentOptions.TopLeft); Anchor(cardStats.rectTransform, 0, 0.45f, 1, 0.86f);
        cardStats.lineSpacing = 12f;
        cardFact = Txt(card.transform, "Fact", "", 17, cAcc, TextAlignmentOptions.TopLeft); Anchor(cardFact.rectTransform, 0, 0.27f, 1, 0.45f);
        var cbox = NewRect("Compare", card.transform); Anchor(cbox, 0, 0.0f, 1, 0.27f);
        circleEarth = MakeCircle(cbox, "EarthCircle", Color.white); circleSel = MakeCircle(cbox, "SelCircle", cAcc); circleSelImg = circleSel.GetComponent<Image>();
        circleCaption = Txt(cbox, "Caption", "", 14, cSub, TextAlignmentOptions.Bottom); Anchor(circleCaption.rectTransform, 0, 0, 1, 0.22f);

        // right lower: light-time panel
        var lp = Panel(cgo.transform, "LightPanel");
        lp.rectTransform.anchorMin = new Vector2(1, 0); lp.rectTransform.anchorMax = new Vector2(1, 0);
        lp.rectTransform.offsetMin = new Vector2(-600, 20); lp.rectTransform.offsetMax = new Vector2(-20, 348);
        var lh = Txt(lp.transform, "LightTitle", "LIGHT-TIME FROM EARTH", 22, cAcc, TextAlignmentOptions.Left); Anchor(lh.rectTransform, 0, 0.84f, 1, 1);
        lightLines = Txt(lp.transform, "LightLines", "", 18, cText, TextAlignmentOptions.TopLeft); Anchor(lightLines.rectTransform, 0, 0.36f, 1, 0.84f);
        lightLines.lineSpacing = 8f;
        var bar = NewRect("SignalBar", lp.transform); Anchor(bar, 0.05f, 0.28f, 0.95f, 0.33f);
        var barImg = bar.gameObject.AddComponent<Image>(); barImg.color = th != null ? th.buttonDisabled : new Color(0.1f, 0.12f, 0.22f);
        signalDot = NewRect("Dot", bar); signalDot.anchorMin = signalDot.anchorMax = new Vector2(0, 0.5f); signalDot.sizeDelta = new Vector2(26, 26);
        var dImg = signalDot.gameObject.AddComponent<Image>(); dImg.sprite = Circle(); dImg.color = cAcc;
        signalBtn = Btn(lp.transform, "Send", "SEND SIGNAL", 20, StartSignal, out t1, out i1); Anchor(signalBtn.GetComponent<RectTransform>(), 0.04f, 0.04f, 0.46f, 0.22f);
        signalText = Txt(lp.transform, "SignalText", "", 18, cText, TextAlignmentOptions.Left); Anchor(signalText.rectTransform, 0.48f, 0.02f, 1f, 0.24f);

        // bottom hint
        hintText = Txt(cgo.transform, "Hint", "Click a planet in the scene or pick one from the list.", 22, cSub, TextAlignmentOptions.Center);
        hintText.rectTransform.anchorMin = new Vector2(0.5f, 0); hintText.rectTransform.anchorMax = new Vector2(0.5f, 0);
        hintText.rectTransform.offsetMin = new Vector2(-480, 24); hintText.rectTransform.offsetMax = new Vector2(480, 70);

        RefreshLog();
    }

    Sprite Circle()
    {
        if (circleSprite != null) return circleSprite;
        const int S = 128;
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(S / 2f, S / 2f));
                float a = Mathf.Clamp01((S / 2f - 1f - d) / 1.5f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        circleSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
        return circleSprite;
    }

    RectTransform MakeCircle(Transform parent, string n, Color c)
    {
        var rt = NewRect(n, parent);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.6f);
        var img = rt.gameObject.AddComponent<Image>(); img.sprite = Circle(); img.color = c; img.raycastTarget = false;
        return rt;
    }

    // ------------------------------------------------------------ interaction
    void TogglePause()
    {
        paused = !paused;
        if (pauseLabel != null) pauseLabel.text = paused ? "PLAY" : "PAUSE";
    }

    void ShowOverview()
    {
        selected = null;
        foreach (var b in bodies) if (b.btnImg != null) b.btnImg.color = Color.white;
        cardTitle.text = "SOLAR SYSTEM";
        cardType.text = "Distances and sizes here are compressed to fit the screen";
        cardStats.text = "Pick a body to see its real size, gravity, day, year, temperature and distance.\n\nEach new body you open is added to your Explorer Log.";
        cardFact.text = "";
        circleEarth.gameObject.SetActive(false); circleSel.gameObject.SetActive(false);
        circleCaption.text = "";
        lightLines.text = "Select a body to see how long light and radio signals take to reach it from Earth.";
        signalBtn.interactable = false; signalT = -1f; signalText.text = ""; signalDot.anchoredPosition = Vector2.zero;
    }

    void Select(Body b)
    {
        selected = b;
        var d = b.data;
        if (hintText != null) hintText.gameObject.SetActive(false);
        foreach (var o in bodies) if (o.btnImg != null) o.btnImg.color = o == b ? new Color(1f, 0.8f, 0.45f) : Color.white;

        cardTitle.text = d.displayName.ToUpperInvariant();
        cardTitle.color = d.accentColor.maxColorComponent < 0.2f ? Color.white : Color.Lerp(d.accentColor, Color.white, 0.25f);
        cardType.text = d.bodyType;
        var inv = CultureInfo.InvariantCulture;
        string vsEarth = d.order == 3 ? "this is our home" : d.DiameterVsEarth.ToString(d.DiameterVsEarth >= 10 ? "0" : "0.00", inv) + " x Earth's width";
        string distSun = d.order == 0 ? "-" : d.distanceFromSunAu.ToString("0.###", inv) + " AU (" + (d.distanceFromSunAu * UnitConverter.AstronomicalUnitKm / 1e6).ToString("N0", inv) + " million km)";
        if (d.bodyType == "Natural satellite") distSun = "same as Earth (orbits Earth)";
        var sb = new StringBuilder();
        sb.Append("Diameter: ").Append(d.diameterKm.ToString("N0", inv)).Append(" km\n");
        sb.Append("Size: ").Append(vsEarth).Append('\n');
        sb.Append("Gravity: ").Append(d.surfaceGravity.ToString("0.00", inv)).Append(" m/s^2 (").Append(d.GravityVsEarth.ToString("0.00", inv)).Append(" x Earth)\n");
        sb.Append("Day: ").Append(d.dayLength).Append('\n');
        sb.Append("Year: ").Append(d.yearLength).Append('\n');
        sb.Append("From Sun: ").Append(distSun).Append('\n');
        sb.Append("Moons: ").Append(d.moons).Append('\n');
        sb.Append("Temperature: ").Append(d.averageTemperature);
        cardStats.text = sb.ToString();
        cardFact.text = "Did you know? " + d.funFact;

        // C5 compare circles (true ratio, not game scale)
        circleEarth.gameObject.SetActive(true); circleSel.gameObject.SetActive(true);
        float ratio = (float)d.DiameterVsEarth; const float Box = 120f;
        float earthPx = ratio >= 1f ? Box / ratio : Box;
        float selPx = ratio >= 1f ? Box : Box * ratio;
        earthPx = Mathf.Max(earthPx, 4f); selPx = Mathf.Max(selPx, 4f);
        circleEarth.sizeDelta = new Vector2(earthPx, earthPx); circleSel.sizeDelta = new Vector2(selPx, selPx);
        circleEarth.anchoredPosition = new Vector2(-140f, 0f); circleSel.anchoredPosition = new Vector2(140f, 0f);
        circleSelImg.color = d.accentColor;
        circleCaption.text = d.order == 3 ? "Earth (white) - the reference size" : "Earth (white) vs " + d.displayName + " - real size ratio, not the game scale";

        UpdateLightPanel(d);
        MarkVisited(d.order);
    }

    // C4 light-time panel
    void UpdateLightPanel(PlanetData d)
    {
        var inv = CultureInfo.InvariantCulture;
        signalT = -1f; signalText.text = ""; signalDot.anchoredPosition = Vector2.zero;
        if (d.order == 3)
        {
            lightLines.text = "You are here! Signals from Earth to Earth take no time.\n\nTry the Moon, Mars or Neptune to see how far light has to travel.";
            signalBtn.interactable = false; signalLightSeconds = 0; return;
        }
        double km = d.distanceFromEarthKm;
        signalLightSeconds = UnitConverter.LightTimeSeconds(km);
        double trip = UnitConverter.TravelTimeSeconds(km, VoyagerKmPerS);
        var sb = new StringBuilder();
        sb.Append("From Earth (").Append(d.distanceFromEarthNote).Append("): ").Append(km.ToString("N0", inv)).Append(" km\n");
        sb.Append("Light takes: ").Append(UnitConverter.FormatDuration(signalLightSeconds)).Append('\n');
        sb.Append("Radio call and reply: ").Append(UnitConverter.FormatDuration(signalLightSeconds * 2.0)).Append('\n');
        sb.Append("A spacecraft at ").Append(VoyagerKmPerS.ToString("0", inv)).Append(" km/s (Voyager speed): ").Append(UnitConverter.FormatDuration(trip));
        lightLines.text = sb.ToString();
        signalBtn.interactable = true;
    }

    void StartSignal()
    {
        if (selected == null || signalLightSeconds <= 0) return;
        signalDur = Mathf.Clamp(Mathf.Log10(1f + (float)signalLightSeconds) * 1.6f, 0.8f, 8f);
        signalT = 0f;
    }

    void TickSignal()
    {
        if (signalT < 0f) return;
        signalT += Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(signalT / signalDur);
        var barRt = (RectTransform)signalDot.parent;
        signalDot.anchoredPosition = new Vector2(k * barRt.rect.width, 0f);
        signalText.text = "Signal in flight: " + UnitConverter.FormatDuration(signalLightSeconds * k);
        if (k >= 1f)
        {
            signalText.text = "Arrived after " + UnitConverter.FormatDuration(signalLightSeconds) + " (animation is sped up)";
            signalT = -1f;
        }
    }

    // C3 explorer log
    void LoadVisited()
    {
        visited.Clear();
        foreach (var s in PlayerPrefs.GetString(VisitedKey, "").Split(','))
            if (int.TryParse(s, out int v)) visited.Add(v);
    }

    void SaveVisited()
    {
        PlayerPrefs.SetString(VisitedKey, string.Join(",", visited));
        PlayerPrefs.Save();
    }

    void MarkVisited(int order)
    {
        if (visited.Add(order)) SaveVisited();
        RefreshLog();
    }

    void ResetLog()
    {
        visited.Clear(); SaveVisited(); RefreshLog();
    }

    void RefreshLog()
    {
        int total = PlanetDatabase.All.Count;
        logTitle.text = "EXPLORER LOG  " + visited.Count + " / " + total;
        logFill.anchorMax = new Vector2(total > 0 ? (float)visited.Count / total : 0f, 1f);
        logFill.offsetMin = Vector2.zero; logFill.offsetMax = Vector2.zero;
        var sb = new StringBuilder();
        if (visited.Count >= total && total > 0) sb.Append("MISSION COMPLETE! You have explored every body.\n\n");
        else if (visited.Count == 0) sb.Append("Nothing explored yet.\n\n");
        var names = new List<string>();
        foreach (var d in PlanetDatabase.All) if (visited.Contains(d.order)) names.Add(d.displayName);
        if (names.Count > 0) sb.Append("Explored: ").Append(string.Join(", ", names));
        logText.text = sb.ToString();
        if (th != null) logText.color = visited.Count >= total ? th.success : th.textPrimary;
    }

    // ------------------------------------------------------------- per frame
    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (!paused) UpdatePositions(dt);
        foreach (var b in bodies) if (!paused) b.t.Rotate(0f, spinSpeed * dt, 0f, Space.Self);

        if (Input.GetMouseButtonDown(0) && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
        {
            if (Physics.Raycast(cam.ScreenPointToRay(Input.mousePosition), out var hit, 2000f))
            {
                var b = bodies.Find(x => x.t == hit.transform);
                if (b != null) Select(b);
            }
        }

        // camera
        Vector3 desired, look;
        if (selected != null)
        {
            look = selected.t.position;
            float dist = selected.size * 3.2f + 4f;
            desired = look + new Vector3(0.35f, 0.45f, -1f).normalized * dist;
        }
        else { desired = OverviewPos; look = Vector3.zero; }
        float f = 1f - Mathf.Exp(-4f * dt);
        cam.transform.position = Vector3.Lerp(cam.transform.position, desired, f);
        smoothLook = Vector3.Lerp(smoothLook, look, 1f - Mathf.Exp(-6f * dt));
        cam.transform.LookAt(smoothLook);
        headLight.transform.rotation = cam.transform.rotation * Quaternion.Euler(25f, 25f, 0f);

        // labels
        float sf = canvas != null ? canvas.scaleFactor : 1f;
        foreach (var b in bodies)
        {
            if (b.label == null) continue;
            Vector3 sp = cam.WorldToScreenPoint(b.t.position + Vector3.up * (b.size * 0.6f + 0.8f));
            bool vis = sp.z > 0f;
            b.label.gameObject.SetActive(vis);
            if (vis) b.label.rectTransform.anchoredPosition = new Vector2(sp.x, sp.y) / sf;
            b.label.color = b == selected ? (th != null ? th.accent : Color.yellow) : (th != null ? th.textPrimary : Color.white);
        }

        TickSignal();
    }
}
