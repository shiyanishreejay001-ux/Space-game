using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Cinematic version of the PLAY lift-off for the Orbit Menu.
/// OrbitLiftoff hands over to this component when it is present and enabled (disable or remove it to get the
/// old lift-off back). Nothing here is parented to the camera: the rocket is a real world-space object and the
/// camera is directed through a few "shots":
///   1. Hero shot   - low angle, slow orbit around the parked rocket while the 3-2-1 countdown runs.
///   2. Ignition    - hard cut + flash to a low tripod camera, the rocket holds on the pad, then climbs and the camera tilts up with it.
///   3. Chase shot  - the camera swings in behind and below as the rocket pitches over and pulls away from Earth.
///   4. White flash - then the supplied callback runs (it loads the next scene).
/// Letterbox bars, a launch HUD, camera rumble and a launch-pad blast are added on top. Press Space / Enter / click to skip.
/// Everything is driven by one deterministic timeline, so a frame can be previewed with Preview().
/// </summary>
[DefaultExecutionOrder(500)]
[DisallowMultipleComponent]
public partial class OrbitCinematicLaunch : MonoBehaviour
{
    [Header("Timing (seconds)")]
    [SerializeField] private float menuFadeTime = 0.45f;
    [SerializeField] private float leadIn = 0.9f;
    [SerializeField] private float countStep = 0.85f;
    [SerializeField] private float holdAfterIgnition = 0.8f;
    [SerializeField] private float flightTime = 3.8f;
    [SerializeField] private float flashTime = 0.7f;
    [Tooltip("1 = normal speed. Lower it (e.g. 0.3) to study the shot in slow motion.")]
    [SerializeField] private float playbackSpeed = 1f;
    [SerializeField] private bool allowSkip = true;

    [Header("Rocket")]
    [SerializeField] private float rocketHeight = 7f;
    [SerializeField] private Vector3 rocketBase = new Vector3(0f, -2.2f, 0f);
    [SerializeField] private float acceleration = 1.6f;
    [SerializeField] private float jerk = 2.4f;
    [Tooltip("Direction the rocket pitches over towards after the vertical climb.")]
    [SerializeField] private Vector3 flightDirection = new Vector3(0.75f, 0.3f, 0.55f);
    [SerializeField] private float pitchStart = 1.0f;
    [SerializeField] private float pitchEnd = 3.2f;
    [SerializeField] private float turntableRate = 18f;

    [Header("Camera")]
    [SerializeField] private Vector3 tripodOffset = new Vector3(4.2f, -0.6f, -9.5f);
    [SerializeField] private float chaseBack = 8f;
    [SerializeField] private float orbitRadius = 6.5f;
    [SerializeField] private float orbitStart = -150f;
    [SerializeField] private float orbitEnd = 80f;
    [SerializeField] private float starSpeedBoost = 10f;

    [Header("Look")]
    [SerializeField, Range(0f, 0.2f)] private float letterbox = 0.11f;
    [SerializeField] private Color accent = new Color(0.36f, 0.78f, 1f, 1f);

    private class Flame
    {
        public ParticleSystem ps;
        public float rate, speedLo, speedHi, sizeLo, sizeHi;
        public bool smoke;
    }

    public bool IsPlaying { get; private set; }
    public float CurrentTime { get; private set; }
    public float TotalLength => tEnd;

    private const float PathDt = 1f / 120f;

    // rig
    private Camera cam;
    private OrbitAmbient amb;
    private GameObject rigRoot;
    private Transform spin, engine;
    private Renderer[] bodyRenderers;
    private Light thrustLight;
    private ParticleSystem blast, sparks;
    private readonly List<Flame> flames = new List<Flame>();
    private float height;
    private TrailRenderer trail;
    private Transform earthT;
    private float earthRadius = 7.5f;
    private bool rigBuilt;
    private Vector3[] pathPos, pathDir;
    private float[] pathSpd;

    // timeline
    private float tIgnite, tCut, tLift, tFlash, tEnd;
    private bool ignited;
    private float power, targetPower, flare, blastRate;

    // camera output (applied in LateUpdate, after OrbitAmbient)
    private bool drive;
    private Vector3 camPos, startPos;
    private Quaternion camRot, startRot;
    private float camFov, startFov;

    // ui
    private bool uiBuilt;
    private Transform uiRoot;
    private RectTransform uiRootRt;
    private Image barTop, barBottom, flash;
    private TextMeshProUGUI countText, hudLeft, hudRight, hudTitle;
    private readonly List<CanvasGroup> menuGroups = new List<CanvasGroup>();
    private float[] menuStartAlpha;
    private float baseStarSpeed = 1f;
    private bool starsCaptured;

    // ------------------------------------------------------------------ public api

    /// <summary>Starts the cinematic. Returns false (and does nothing) if it cannot run, so the caller can fall back.</summary>
    public bool TryPlay(GameObject rocketPrefab, Material flameMat, Material smokeMat, Action onComplete)
    {
        if (IsPlaying) return false;
        if (!Prepare(rocketPrefab, flameMat, smokeMat)) return false;
        StartCoroutine(Run(onComplete));
        return true;
    }

    /// <summary>Shows one frame of the timeline (for tuning / screenshots). Pass t &lt; 0 to stop previewing.</summary>
    public bool Preview(GameObject rocketPrefab, Material flameMat, Material smokeMat, float t)
    {
        if (t < 0f)
        {
            drive = false;
            return true;
        }
        if (!Prepare(rocketPrefab, flameMat, smokeMat)) return false;
        drive = true;
        Evaluate(t);
        return true;
    }

    // ------------------------------------------------------------------ setup

    private bool Prepare(GameObject rocketPrefab, Material flameMat, Material smokeMat)
    {
        if (rocketPrefab == null) return false;

        amb = FindFirstObjectByType<OrbitAmbient>();
        cam = (amb != null && amb.cam != null) ? amb.cam : Camera.main;
        if (cam == null) return false;

        ApplyShortMode();
        tIgnite = leadIn + 3f * countStep;
        tCut = tIgnite - 0.12f;
        tLift = tIgnite + holdAfterIgnition;
        tFlash = tLift + flightTime;
        tEnd = tFlash + flashTime;

        if (!rigBuilt)
        {
            startPos = cam.transform.position;
            startRot = cam.transform.rotation;
            startFov = cam.fieldOfView;
            BuildRig(rocketPrefab, flameMat, smokeMat);
            BuildPath();
            rigBuilt = true;
        }

        EnsureUi();
        return true;
    }

    private void BuildRig(GameObject prefab, Material flameMat, Material smokeMat)
    {
        rigRoot = new GameObject("CinematicLaunchRig");

        spin = new GameObject("Rocket").transform;
        spin.SetParent(rigRoot.transform, false);

        var inst = Instantiate(prefab, spin, false);
        inst.SetActive(true);
        foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Destroy(c);
        foreach (var rb in inst.GetComponentsInChildren<Rigidbody>(true)) Destroy(rb);

        var all = inst.GetComponentsInChildren<Renderer>(true);
        var list = new List<Renderer>();
        foreach (var r in all)
        {
            if (r is MeshRenderer || r is SkinnedMeshRenderer) list.Add(r);
        }
        bodyRenderers = list.ToArray();

        Transform model = inst.transform;
        Bounds b = Measure();
        height = Mathf.Max(0.5f, rocketHeight);
        float s = b.size.y > 0.0001f ? height / b.size.y : 1f;
        model.localScale *= s;
        b = Measure();
        model.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);   // pivot = bottom centre

        engine = new GameObject("Engine").transform;
        engine.SetParent(spin, false);
        engine.localPosition = new Vector3(0f, height * 0.03f, 0f);
        engine.localRotation = Quaternion.Euler(90f, 0f, 0f);

        BuildThrust(flameMat, smokeMat);
        BuildBlast(smokeMat != null ? smokeMat : flameMat);
        BuildTrail(flameMat);
        BuildExtras(flameMat, smokeMat);

        var eg = GameObject.Find("Earth");
        if (eg != null)
        {
            earthT = eg.transform;
            var er = eg.GetComponent<Renderer>();
            if (er != null) earthRadius = er.bounds.extents.x * 1.15f;
        }

        spin.SetPositionAndRotation(rocketBase, Quaternion.identity);
    }

    private Bounds Measure()
    {
        Bounds b = new Bounds();
        bool first = true;
        foreach (var r in bodyRenderers)
        {
            if (r == null) continue;
            if (first) { b = r.bounds; first = false; }
            else b.Encapsulate(r.bounds);
        }
        return first ? new Bounds(Vector3.zero, Vector3.one) : b;
    }

    private void BuildPath()
    {
        int n = Mathf.CeilToInt((Mathf.Max(flightTime, oFlight) + 1.5f) / PathDt) + 2;
        pathPos = new Vector3[n];
        pathDir = new Vector3[n];
        pathSpd = new float[n];

        Vector3 away = flightDirection.sqrMagnitude > 0.0001f ? flightDirection.normalized : Vector3.up;
        Vector3 p = rocketBase;
        for (int i = 0; i < n; i++)
        {
            float tau = i * PathDt;
            float w = Smooth01((tau - pitchStart) / Mathf.Max(0.01f, pitchEnd - pitchStart));
            Vector3 d = Vector3.Slerp(Vector3.up, away, w).normalized;
            float spd = acceleration * tau + 0.5f * jerk * tau * tau;
            pathPos[i] = p;
            pathDir[i] = d;
            pathSpd[i] = spd;
            p += d * spd * PathDt;
        }
    }

    private void Sample(float tau, out Vector3 pos, out Vector3 dir, out float spd)
    {
        if (tau <= 0f || pathPos == null)
        {
            pos = rocketBase;
            dir = Vector3.up;
            spd = 0f;
            return;
        }

        float f = tau / PathDt;
        int i = Mathf.Min((int)f, pathPos.Length - 2);
        float k = Mathf.Clamp01(f - i);
        pos = Vector3.Lerp(pathPos[i], pathPos[i + 1], k);
        dir = Vector3.Slerp(pathDir[i], pathDir[i + 1], k).normalized;
        spd = Mathf.Lerp(pathSpd[i], pathSpd[i + 1], k);
    }

    // ------------------------------------------------------------------ thrust VFX

    private void BuildThrust(Material flameMat, Material smokeMat)
    {
        float H = height;

        var lightGo = new GameObject("ThrustLight");
        lightGo.transform.SetParent(spin, false);
        lightGo.transform.localPosition = new Vector3(0f, -H * 0.3f, H * 0.15f);
        thrustLight = lightGo.AddComponent<Light>();
        thrustLight.type = LightType.Point;
        thrustLight.color = new Color(1f, 0.55f, 0.2f);
        thrustLight.range = H * 4.5f;
        thrustLight.intensity = 0f;
        thrustLight.shadows = LightShadows.None;

        if (flameMat == null)
        {
            Debug.LogWarning("OrbitCinematicLaunch: no thrust flame material assigned, rocket will have no flame.");
            return;
        }

        AddFlame("ThrustCore", flameMat, 120f, 0.24f, 0.36f, 2.6f * H, 3.5f * H, 0.30f * H, 0.42f * H, 2.5f, 0.07f * H,
                 Grad(new Color(1f, 1f, 0.88f, 1f), new Color(1f, 0.82f, 0.38f, 0.9f), new Color(1f, 0.42f, 0.08f, 0.5f), new Color(0.6f, 0.1f, 0f, 0f)),
                 Curve(1f, 0.85f, 0.45f, 0.1f), false, 300, 0f);

        AddFlame("ThrustPlume", flameMat, 46f, 0.40f, 0.66f, 1.8f * H, 2.6f * H, 0.50f * H, 0.74f * H, 6f, 0.10f * H,
                 Grad(new Color(1f, 0.58f, 0.16f, 0.36f), new Color(1f, 0.36f, 0.06f, 0.26f), new Color(0.55f, 0.12f, 0.02f, 0.1f), new Color(0.2f, 0.05f, 0f, 0f)),
                 Curve(0.6f, 0.9f, 0.7f, 0.2f), false, 200, 0f);

        var sp = AddFlame("ThrustSparks", flameMat, 32f, 0.35f, 0.8f, 3f * H, 6.5f * H, 0.025f * H, 0.05f * H, 14f, 0.10f * H,
                          Grad(new Color(1f, 0.95f, 0.6f, 1f), new Color(1f, 0.62f, 0.2f, 0.9f), new Color(1f, 0.35f, 0.05f, 0.5f), new Color(0.5f, 0.1f, 0f, 0f)),
                          Curve(1f, 1f, 0.7f, 0.2f), true, 200, 0f);
        sparks = sp.ps;

        if (smokeMat != null)
        {
            var sm = AddFlame("ThrustSmoke", smokeMat, 16f, 1.2f, 1.9f, 0.5f * H, 1.0f * H, 0.5f * H, 0.8f * H, 20f, 0.12f * H,
                              Grad(new Color(0.8f, 0.8f, 0.85f, 0f), new Color(0.72f, 0.72f, 0.78f, 0.22f), new Color(0.45f, 0.45f, 0.5f, 0.12f), new Color(0.3f, 0.3f, 0.35f, 0f)),
                              Curve(0.5f, 0.9f, 1.3f, 1.7f), false, 150, 4f);
            sm.smoke = true;
        }
    }

    private Flame AddFlame(string name, Material mat, float rate, float lifeLo, float lifeHi, float speedLo, float speedHi,
                           float sizeLo, float sizeHi, float coneAngle, float radius, Gradient colors, AnimationCurve sizeCurve,
                           bool stretch, int maxParticles, float sortFudge)
    {
        var go = new GameObject(name);
        go.SetActive(false);
        go.transform.SetParent(engine, false);

        var ps = go.AddComponent<ParticleSystem>();
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = mat;
        rend.sortingFudge = sortFudge;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        if (stretch)
        {
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.lengthScale = 2.2f;
            rend.velocityScale = 0.06f;
        }

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.useUnscaledTime = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = maxParticles;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifeLo, lifeHi);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedLo, speedHi);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeLo, sizeHi);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        var em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 0f;

        var sh = ps.shape;
        sh.enabled = true;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = coneAngle;
        sh.radius = radius;
        sh.radiusThickness = 1f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(colors);

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        go.SetActive(true);

        var f = new Flame { ps = ps, rate = rate, speedLo = speedLo, speedHi = speedHi, sizeLo = sizeLo, sizeHi = sizeHi };
        flames.Add(f);
        return f;
    }

    // Billowing backwash that rolls out sideways along the pad when the engines light.
    private void BuildBlast(Material mat)
    {
        if (mat == null) return;
        float H = height;

        var go = new GameObject("PadBlast");
        go.SetActive(false);
        go.transform.SetParent(rigRoot.transform, false);
        go.transform.SetPositionAndRotation(rocketBase + Vector3.up * 0.2f, Quaternion.Euler(90f, 0f, 0f));

        blast = go.AddComponent<ParticleSystem>();
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = mat;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        rend.sortingFudge = 6f;

        var main = blast.main;
        main.loop = true;
        main.playOnAwake = true;
        main.useUnscaledTime = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 400;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.18f * H, 0.55f * H);
        main.startSize = new ParticleSystem.MinMaxCurve(0.30f * H, 0.60f * H);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        var em = blast.emission;
        em.enabled = true;
        em.rateOverTime = 0f;

        var sh = blast.shape;
        sh.enabled = true;
        sh.shapeType = ParticleSystemShapeType.Circle;
        sh.radius = 0.12f * H;
        sh.radiusThickness = 1f;
        sh.arc = 360f;

        var col = blast.colorOverLifetime;
        col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(
            Grad(new Color(1f, 0.85f, 0.65f, 0f), new Color(0.95f, 0.8f, 0.7f, 0.45f), new Color(0.6f, 0.58f, 0.6f, 0.22f), new Color(0.35f, 0.35f, 0.4f, 0f)));

        var sol = blast.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, Curve(0.4f, 0.9f, 1.4f, 1.9f));

        go.SetActive(true);
    }

    // Glowing flight trail that draws the curved path the rocket flies.
    private void BuildTrail(Material mat)
    {
        if (mat == null) return;
        var go = new GameObject("FlightTrail");
        go.transform.SetParent(engine, false);
        trail = go.AddComponent<TrailRenderer>();
        trail.sharedMaterial = mat;
        trail.time = 1.3f;
        trail.minVertexDistance = 0.12f;
        trail.widthMultiplier = height * 0.30f;
        trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.3f, 0.7f), new Keyframe(1f, 0f));
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.95f, 0.75f), 0f), new GradientColorKey(new Color(1f, 0.55f, 0.15f), 0.35f), new GradientColorKey(new Color(0.5f, 0.12f, 0.02f), 1f) },
            new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.45f, 0.4f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = g;
        trail.alignment = LineAlignment.View;
        trail.textureMode = LineTextureMode.Stretch;
        trail.numCapVertices = 4;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trail.receiveShadows = false;
        trail.emitting = false;
    }

    private Vector3 AvoidEarth(Vector3 p)
    {
        if (earthT == null) return p;
        Vector3 ec = earthT.position;
        Vector3 v = p - ec;
        float minD = earthRadius + 1.5f;
        return v.magnitude < minD ? ec + v.normalized * minD : p;
    }

    private static Gradient Grad(Color c0, Color c1, Color c2, Color c3)
    {
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(c0, 0f), new GradientColorKey(c1, 0.25f), new GradientColorKey(c2, 0.6f), new GradientColorKey(c3, 1f) },
            new[] { new GradientAlphaKey(c0.a, 0f), new GradientAlphaKey(c1.a, 0.25f), new GradientAlphaKey(c2.a, 0.6f), new GradientAlphaKey(c3.a, 1f) });
        return g;
    }

    private static AnimationCurve Curve(float a, float b, float c, float d)
    {
        return new AnimationCurve(new Keyframe(0f, a), new Keyframe(0.35f, b), new Keyframe(0.7f, c), new Keyframe(1f, d));
    }

    // ------------------------------------------------------------------ ui

    private void EnsureUi()
    {
        if (uiBuilt) return;
        uiBuilt = true;

        var canvas = GetComponentInParent<Canvas>();
        uiRoot = canvas != null ? canvas.rootCanvas.transform : transform;
        uiRootRt = uiRoot as RectTransform;

        var anyText = GetComponentInChildren<TMP_Text>(true);
        TMP_FontAsset font = anyText != null ? anyText.font : null;

        AddGroup("Branding");
        AddGroup("ProgressPanel");
        AddGroup("SecondaryNavigation");
        var own = GetComponent<CanvasGroup>();
        if (own != null) menuGroups.Add(own);
        menuStartAlpha = new float[menuGroups.Count];

        barTop = MakeBar("CineBarTop", true);
        barBottom = MakeBar("CineBarBottom", false);

        hudTitle = MakeText("CineTitle", font, 24f, 10f, TextAlignmentOptions.Left);
        hudTitle.rectTransform.anchorMin = hudTitle.rectTransform.anchorMax = new Vector2(0f, 1f);
        hudTitle.rectTransform.pivot = new Vector2(0f, 0.5f);
        hudTitle.rectTransform.sizeDelta = new Vector2(900f, 40f);
        hudTitle.text = "LAUNCH  SEQUENCE";

        hudLeft = MakeText("CineHudLeft", font, 26f, 6f, TextAlignmentOptions.Left);
        hudLeft.rectTransform.anchorMin = hudLeft.rectTransform.anchorMax = new Vector2(0f, 0f);
        hudLeft.rectTransform.pivot = new Vector2(0f, 0.5f);
        hudLeft.rectTransform.sizeDelta = new Vector2(700f, 40f);

        hudRight = MakeText("CineHudRight", font, 26f, 6f, TextAlignmentOptions.Right);
        hudRight.rectTransform.anchorMin = hudRight.rectTransform.anchorMax = new Vector2(1f, 0f);
        hudRight.rectTransform.pivot = new Vector2(1f, 0.5f);
        hudRight.rectTransform.sizeDelta = new Vector2(900f, 40f);

        countText = MakeText("CineCountdown", font, 200f, 0f, TextAlignmentOptions.Center);
        countText.fontStyle = FontStyles.Bold;
        countText.color = Color.white;
        countText.rectTransform.anchorMin = countText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        countText.rectTransform.sizeDelta = new Vector2(1200f, 400f);
        countText.rectTransform.anchoredPosition = new Vector2(0f, 250f);
        countText.text = "";

        var fgo = new GameObject("CineFlash", typeof(RectTransform));
        fgo.transform.SetParent(uiRoot, false);
        flash = fgo.AddComponent<Image>();
        flash.color = new Color(1f, 1f, 1f, 0f);
        flash.raycastTarget = true;
        flash.rectTransform.anchorMin = Vector2.zero;
        flash.rectTransform.anchorMax = Vector2.one;
        flash.rectTransform.offsetMin = Vector2.zero;
        flash.rectTransform.offsetMax = Vector2.zero;
        flash.rectTransform.SetAsLastSibling();
    }

    private void AddGroup(string childName)
    {
        var t = uiRoot.Find(childName);
        if (t == null) return;
        var g = t.GetComponent<CanvasGroup>();
        if (g != null) menuGroups.Add(g);
    }

    private Image MakeBar(string objName, bool top)
    {
        var go = new GameObject(objName, typeof(RectTransform));
        go.transform.SetParent(uiRoot, false);
        var img = go.AddComponent<Image>();
        img.color = Color.black;
        img.raycastTarget = false;
        var rt = img.rectTransform;
        rt.anchorMin = new Vector2(0f, top ? 1f : 0f);
        rt.anchorMax = new Vector2(1f, top ? 1f : 0f);
        rt.pivot = new Vector2(0.5f, top ? 1f : 0f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = Vector2.zero;
        return img;
    }

    private TextMeshProUGUI MakeText(string objName, TMP_FontAsset font, float size, float spacing, TextAlignmentOptions align)
    {
        var go = new GameObject(objName, typeof(RectTransform));
        go.transform.SetParent(uiRoot, false);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.fontSize = size;
        tmp.characterSpacing = spacing;
        tmp.alignment = align;
        tmp.color = new Color(0.8f, 0.92f, 1f, 0f);
        tmp.raycastTarget = false;
        return tmp;
    }

    // ------------------------------------------------------------------ playback

    private IEnumerator Run(Action onComplete)
    {
        IsPlaying = true;
        MarkSeen();
        drive = true;
        ignited = false;
        if (amb != null) amb.parallaxEnabled = false;

        for (int i = 0; i < menuGroups.Count; i++)
        {
            menuGroups[i].interactable = false;
            menuGroups[i].blocksRaycasts = false;
            menuStartAlpha[i] = menuGroups[i].alpha;
        }

        float t = 0f;
        while (t < tEnd)
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            t += dt * Mathf.Max(0.01f, playbackSpeed);

            if (allowSkip && t > 1.2f && t < tFlash && SkipPressed()) t = tFlash;

            Evaluate(t);
            yield return null;
        }

        Evaluate(tEnd);
        flash.color = Color.white;
        yield return null;

        if (onComplete != null) onComplete();
    }

    private static bool SkipPressed()
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)
               || Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(0);
#else
        return false;
#endif
    }

    private void LateUpdate()
    {
        if (!drive || cam == null) return;
        cam.transform.SetPositionAndRotation(camPos, camRot);
        cam.fieldOfView = camFov;
    }

    private void Update()
    {
        if (!rigBuilt) return;

        float dt = Time.unscaledDeltaTime;
        power = Mathf.Lerp(power, targetPower, 1f - Mathf.Exp(-9f * dt));
        flare = Mathf.MoveTowards(flare, 0f, dt * 1.4f);

        float p = Mathf.Clamp01(power + flare * 0.6f);
        float strength = Mathf.Lerp(0.3f, 1f, p);
        float gate = flames.Count > 0 && drive ? 1f : 0f;
        foreach (var f in flames)
        {
            var em = f.ps.emission;
            em.rateOverTime = f.rate * (f.smoke ? Mathf.Lerp(0.2f, 1f, p) : strength) * gate * (p > 0.02f ? 1f : 0f) * (1f + flare);
            float sf = f.smoke ? Mathf.Lerp(0.8f, 1.2f, p) : Mathf.Lerp(0.55f, 1.15f, p) + flare * 0.25f;
            float zf = f.smoke ? 1f : Mathf.Lerp(0.6f, 1.1f, p) + flare * 0.3f;
            var main = f.ps.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(f.speedLo * sf, f.speedHi * sf);
            main.startSize = new ParticleSystem.MinMaxCurve(f.sizeLo * zf, f.sizeHi * zf);
        }

        if (blast != null)
        {
            var em = blast.emission;
            em.rateOverTime = drive ? blastRate : 0f;
        }

        if (thrustLight != null)
        {
            float flicker = 0.85f + 0.3f * Mathf.PerlinNoise(Time.unscaledTime * 22f, 3.7f);
            thrustLight.intensity = Mathf.Lerp(0f, 4f, p) * flicker * (1f + flare * 0.8f);
        }
    }

    // ------------------------------------------------------------------ the timeline

    private void Evaluate(float t)
    {
        CurrentTime = t;
        float tau = t - tLift;

        // ---- rocket ----
        Sample(tau, out Vector3 rp, out Vector3 rd, out float spd);
        float arrive = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / introTime), 3f);
        rp += Vector3.down * ((1f - arrive) * height * 1.1f);

        // turntable spin: whips in on arrival, settles to a slow turn, then spools up into a roll program after ignition
        float s0 = Mathf.Max(0f, t - tIgnite);
        float roll = turntableRate * t + 80f * (1f - Mathf.Exp(-2.5f * t)) + (t > tIgnite ? 40f * s0 + 25f * s0 * s0 : 0f);
        float sway = t < tLift ? 1f : Mathf.Max(0f, 1f - tau);
        float shiver = t > tIgnite && t < tLift + 1f ? 0.35f : 0f;
        Quaternion q = Quaternion.FromToRotation(Vector3.up, rd)
                       * Quaternion.Euler(Mathf.Sin(t * 1.9f) * 0.5f * sway + Mathf.Sin(t * 47f) * shiver,
                                          roll,
                                          Mathf.Sin(t * 1.3f + 1f) * 0.6f * sway + Mathf.Sin(t * 53f) * shiver);
        // finale: the rocket stretches and streaks away just before the white-out
        float warp = Smooth01((t - (tFlash - 0.55f)) / 0.55f);
        rp += rd * (25f * warp * warp + 40f * Mathf.Max(0f, t - tFlash));
        spin.SetPositionAndRotation(rp, q);
        spin.localScale = new Vector3(1f - 0.35f * warp, 1f + 1.6f * warp, 1f - 0.35f * warp);

        if (trail != null)
        {
            bool wantTrail = t >= tLift - 0.1f;
            if (wantTrail != trail.emitting)
            {
                if (!wantTrail) trail.Clear();
                trail.emitting = wantTrail;
            }
        }

        // ---- engine state ----
        if (t < leadIn + countStep) targetPower = 0f;
        else if (t < leadIn + 2f * countStep) targetPower = 0.10f;
        else if (t < tIgnite) targetPower = 0.22f;
        else if (t < tLift) targetPower = 0.75f;
        else targetPower = Mathf.Lerp(0.9f, 1f, Smooth01(tau / 1.5f));

        if (!ignited && t >= tIgnite)
        {
            ignited = true;
            flare = 1f;
            if (sparks != null) sparks.Emit(80);
            if (blast != null) blast.Emit(90);
        }
        if (t < tIgnite) ignited = false;

        blastRate = (t >= tIgnite - 0.9f && tau < 1.3f) ? Mathf.Lerp(10f, 55f, Mathf.Clamp01(power)) : 0f;

        // ---- camera ----
        EvaluateCamera(t, tau);
        EvaluateExtras(t, tau, spd);

        // ---- stars rush past as we speed up ----
        if (amb != null && amb.stars != null)
        {
            if (!starsCaptured) { baseStarSpeed = amb.stars.main.simulationSpeed; starsCaptured = true; }
            var m = amb.stars.main;
            m.simulationSpeed = Mathf.Lerp(baseStarSpeed, baseStarSpeed * starSpeedBoost, Smooth01(spd / 20f));
        }

        // ---- ui ----
        EvaluateUi(t, tau, rp, spd);
    }

    private void EvaluateCamera(float t, float tau)
    {
        Vector3 pos, lookAt;
        float fov, roll;

        if (t < tCut)
        {
            // Shot 1: hero orbit, low angle looking up the rocket
            float u = Mathf.Clamp01(t / Mathf.Max(0.01f, tCut));
            float e = Mathf.SmoothStep(0f, 1f, u);
            float az = Mathf.Lerp(-34f, 14f, e) * Mathf.Deg2Rad;
            float radius = Mathf.Lerp(15.5f, 12.5f, e);
            Vector3 center = rocketBase + Vector3.up * (height * 0.45f);
            pos = center + new Vector3(Mathf.Sin(az) * radius, Mathf.Lerp(-3.4f, -0.4f, e), -Mathf.Cos(az) * radius);
            lookAt = center + Vector3.up * Mathf.Lerp(1.4f, 0.4f, e);
            fov = Mathf.Lerp(40f, 44f, e);
            roll = Mathf.Lerp(-2.5f, 0f, e);

            // glide in from wherever the menu camera was
            float wb = Smooth01(t / introTime);
            Quaternion heroRot = Quaternion.LookRotation(lookAt - pos, Vector3.up) * Quaternion.Euler(0f, 0f, roll);
            pos = Vector3.Lerp(startPos, pos, wb);
            fov = Mathf.Lerp(startFov, fov, wb);
            camRot = Quaternion.Slerp(startRot, heroRot, wb);
            roll = 0f;
            lookAt = Vector3.zero;
            camPos = pos;
            camFov = fov;
            ApplyShake(t, tau, 0f);
            return;
        }

        // Shot 2: low tripod that tilts up with the rocket, blending into
        // Shot 3: the chase camera
        Vector3 tripod = rocketBase + tripodOffset;
        Sample(tau - 0.22f, out Vector3 pl, out Vector3 dl, out _);
        Vector3 tripodLook = pl + dl * (height * 0.5f);
        float fovT = Mathf.Lerp(62f, 48f, Smooth01(tau / 2.6f));

        float wch = Smooth01((tau - 1.2f) / 1.4f);
        Sample(tau - 0.30f, out Vector3 pc, out Vector3 dc, out _);
        Sample(tau - 0.05f, out Vector3 pn, out Vector3 dn, out _);

        // orbit the camera around the rocket's flight axis so nose, hull and flame all swing past the lens
        Vector3 sideV = Vector3.Cross(Vector3.up, dc);
        if (sideV.sqrMagnitude < 0.01f) sideV = Vector3.right;
        sideV.Normalize();
        Vector3 upV = Vector3.Cross(dc, sideV).normalized;
        float orbitU = Smooth01((tau - 1.2f) / 3.2f);
        float ph = Mathf.Lerp(orbitStart, orbitEnd, orbitU) * Mathf.Deg2Rad;
        float rad = Mathf.Lerp(orbitRadius * 1.3f, orbitRadius, Smooth01((tau - 1.2f) / 2f));
        Vector3 chase = AvoidEarth(pc - dc * chaseBack + (sideV * Mathf.Cos(ph) + upV * Mathf.Sin(ph)) * rad);
        Vector3 chaseLook = pn + dn * (height * 0.3f);
        float fovC = Mathf.Lerp(56f, 76f, Smooth01((tau - 1.8f) / 3f));

        pos = Vector3.Lerp(tripod, chase, wch);
        lookAt = Vector3.Lerp(tripodLook, chaseLook, wch);
        fov = Mathf.Lerp(fovT, fovC, wch);
        roll = wch * -7f;

        camPos = pos;
        camFov = fov;
        camRot = Quaternion.LookRotation(lookAt - pos, Vector3.up) * Quaternion.Euler(0f, 0f, roll);
        ApplyShake(t, tau, wch);
    }

    // Camera rumble: builds during the countdown, kicks on ignition, settles into a steady vibration.
    private void ApplyShake(float t, float tau, float chaseBlend)
    {
        float amp;
        if (t < tIgnite)
            amp = Mathf.Lerp(0.02f, 0.55f, Mathf.Pow(Mathf.Clamp01((t - leadIn) / (3f * countStep)), 2f));
        else
            amp = 0.35f + 1.9f * Mathf.Exp(-(t - tIgnite) * 0.7f) + 0.25f * chaseBlend + ExtraShake(t);

        float n1 = Mathf.PerlinNoise(t * 23f, 1.7f) - 0.5f;
        float n2 = Mathf.PerlinNoise(t * 23f, 8.3f) - 0.5f;
        float n3 = Mathf.PerlinNoise(t * 17f, 14.1f) - 0.5f;

        camRot *= Quaternion.Euler(n1 * amp * 2f, n2 * amp * 2f, n3 * amp * 1.5f);
        camPos += new Vector3(n1, n2, n3) * amp * 0.12f;
    }

    private void EvaluateUi(float t, float tau, Vector3 rocketPos, float speed)
    {
        // menu fades away
        float mf = Mathf.Clamp01(t / Mathf.Max(0.01f, menuFadeTime));
        for (int i = 0; i < menuGroups.Count; i++) menuGroups[i].alpha = Mathf.Lerp(menuStartAlpha[i], 0f, mf);

        // letterbox bars slide in
        float bp = Smooth01(t / introTime);
        float fullBar = uiRootRt != null ? uiRootRt.rect.height * letterbox : 100f;
        float barH = fullBar * bp;
        barTop.rectTransform.sizeDelta = new Vector2(0f, barH);
        barBottom.rectTransform.sizeDelta = new Vector2(0f, barH);

        float hudA = Smooth01((t - 0.5f) / 0.6f) * (1f - Smooth01((t - tFlash) / 0.4f));
        var hudCol = new Color(0.8f, 0.92f, 1f, 0.85f * hudA);
        hudLeft.color = hudCol;
        hudRight.color = hudCol;
        var titleCol = new Color(accent.r, accent.g, accent.b, 0.9f * hudA);
        hudTitle.color = titleCol;

        float mid = fullBar * 0.5f;
        hudTitle.rectTransform.anchoredPosition = new Vector2(70f, -mid);
        hudLeft.rectTransform.anchoredPosition = new Vector2(70f, mid);
        hudRight.rectTransform.anchoredPosition = new Vector2(-70f, mid);

        // telemetry
        float T = t - tIgnite;
        float aT = Mathf.Abs(T);
        hudLeft.text = "T" + (T < 0f ? "-" : "+") + "00:" + aT.ToString("00.0", CultureInfo.InvariantCulture);
        float alt = Mathf.Max(0f, rocketPos.y - rocketBase.y) * 85f;
        float vel = speed * 110f;
        hudRight.text = "ALT  " + alt.ToString("N0", CultureInfo.InvariantCulture) + " M        VEL  " + vel.ToString("N0", CultureInfo.InvariantCulture) + " M/S";

        // countdown / callouts
        string word = "";
        float size = 200f;
        float a = 0f;
        float scale = 1f;
        if (t >= leadIn && t < tIgnite)
        {
            float local = (t - leadIn) / countStep;
            int step = Mathf.Min(2, (int)local);
            float u = local - step;
            word = (3 - step).ToString();
            scale = u < 0.25f ? Mathf.Lerp(1.7f, 1f, EaseOutBack(u / 0.25f)) : 1f;
            a = u > 0.8f ? Mathf.Lerp(1f, 0.15f, (u - 0.8f) / 0.2f) : 1f;
        }
        else if (t >= tIgnite && t < tLift)
        {
            word = "IGNITION";
            size = 90f;
            a = 1f;
        }
        else if (t >= tLift && t < tLift + 1.3f)
        {
            float u = (t - tLift) / 1.3f;
            word = "LIFT OFF";
            size = 130f;
            a = u < 0.35f ? 1f : Mathf.Lerp(1f, 0f, (u - 0.35f) / 0.65f);
            scale = Mathf.Lerp(1.3f, 1f, Mathf.Clamp01(u / 0.2f));
        }

        if (countText.text != word) countText.text = word;
        countText.fontSize = size;
        countText.rectTransform.localScale = Vector3.one * scale;
        countText.color = new Color(1f, 1f, 1f, a);

        // flashes: a quick hit on the cut to the tripod, and the final white-out
        float cutFlash = (t >= tCut) ? Mathf.Clamp01(1f - (t - tCut) / 0.3f) * 0.65f : 0f;
        float endFlash = Smooth01((t - tFlash) / Mathf.Max(0.01f, flashTime));
        flash.color = new Color(1f, 1f, 1f, Mathf.Max(cutFlash, endFlash));
    }

    // ------------------------------------------------------------------ helpers

    private static float Smooth01(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * (3f - 2f * x);
    }

    private static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float p = x - 1f;
        return 1f + c3 * p * p * p + c1 * p * p;
    }

    private void OnDestroy()
    {
        if (rigRoot != null) Destroy(rigRoot);
    }
}
