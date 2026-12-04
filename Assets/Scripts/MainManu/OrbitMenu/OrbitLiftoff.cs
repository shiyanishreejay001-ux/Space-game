using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// "Launch Pad" moment for the Orbit Menu. Pressing PLAY fades the menu away, runs a 3-2-1 countdown
/// with a rumbling camera, lifts the rocket off, pulls the camera toward Earth with star streaks,
/// flashes to white, then calls the supplied callback (which loads the next scene).
/// Everything is optional/auto-found, so a missing piece just skips that part of the show.
/// </summary>
public class OrbitLiftoff : MonoBehaviour
{
    [Header("Timing")]
    [SerializeField] private float fadeOutTime = 0.4f;
    [SerializeField] private float countStep = 0.8f;
    [SerializeField] private float ascentTime = 2.0f;

    [Header("Camera")]
    [SerializeField] private float dollyDistance = 7f;
    [SerializeField] private float fovPull = -22f;
    [SerializeField] private float maxShake = 0.09f;
    [SerializeField] private float starSpeedBoost = 12f;

    [Header("Rocket (optional - leave empty to skip)")]
    [SerializeField] private Image rocket;
    [Tooltip("Z rotation so the sprite's nose points up. Env_Rocket_A is drawn nose-right, tilted slightly up.")]
    [SerializeField] private float rocketRotation = 70f;
    [Tooltip("Height of the rocket image before rotation.")]
    [SerializeField] private float rocketRestHeight = 250f;
    [SerializeField] private Vector2 rocketRestPosition = new Vector2(0f, -250f);
    [Tooltip("Local direction of the engine on the sprite (Env_Rocket_A: engine on the left).")]
    [SerializeField] private Vector2 engineDirection = Vector2.left;

    [Header("Space Academy rocket (used instead of the image above when assigned)")]
    [Tooltip("Prefab built from the Space Academy rocket pieces (body, nose, two fins), nose up.")]
    [SerializeField] private GameObject academyRocketPrefab;
    [SerializeField] private Sprite[] flameSmall;
    [SerializeField] private Sprite[] flameBig;
    [Tooltip("On-screen height of the rocket at rest, in canvas units.")]
    [SerializeField] private float academyRocketHeight = 300f;

    [Header("3D rocket + thrust VFX (used instead of the 2D rockets when assigned)")]
    [Tooltip("3D rocket model prefab (nose up, any scale; it is auto-sized).")]
    [SerializeField] private GameObject rocket3DPrefab;
    [Tooltip("Additive particle material for the flame core / plume / sparks.")]
    [SerializeField] private Material thrustFlameMaterial;
    [Tooltip("Alpha-blended particle material for the exhaust smoke (optional).")]
    [SerializeField] private Material thrustSmokeMaterial;
    [Tooltip("Rocket height as a fraction of the screen height.")]
    [SerializeField] private float rocket3DScreenHeight = 0.38f;
    [Tooltip("Where the rocket's base sits on screen at rest (viewport 0-1).")]
    [SerializeField] private Vector2 rocket3DRestViewport = new Vector2(0.5f, 0.24f);

    [Header("Style")]
    [SerializeField] private Color accent = new Color(0.36f, 0.78f, 1f, 1f);

    private class Puff
    {
        public Image img;
        public float age = 99f;
    }

    public bool IsRunning { get; private set; }

    private const float AcademyNativeHeight = 334f;   // size of the Academy rocket root before scaling
    private static readonly Color warmPuff = new Color(1f, 0.62f, 0.25f, 1f);
    private bool academyMode;
    private OrbitRocket3D rocket3D;
    private float academyFlameReach;
    private CanvasGroup rocketGroup;
    private Image flameImg;
    private RectTransform flameRt;

    private const int PuffCount = 28;
    private const float PuffLife = 0.55f;

    public void Play(Action onComplete)
    {
        if (IsRunning) return;
        var cine = GetComponent<OrbitCinematicLaunch>();
        if (cine != null && cine.isActiveAndEnabled && cine.TryPlay(rocket3DPrefab, thrustFlameMaterial, thrustSmokeMaterial, onComplete))
        {
            IsRunning = true;
            return;
        }
        StartCoroutine(Run(onComplete));
    }

    private IEnumerator Run(Action onComplete)
    {
        IsRunning = true;

        var amb = FindFirstObjectByType<OrbitAmbient>();
        var canvas = GetComponentInParent<Canvas>();
        Transform root = canvas != null ? canvas.rootCanvas.transform : transform;

        var anyText = GetComponentInChildren<TMP_Text>(true);
        TMP_FontAsset font = anyText != null ? anyText.font : null;

        // ---- Fade the menu away ----
        var groups = new List<CanvasGroup>();
        AddGroup(groups, root, "Branding");
        AddGroup(groups, root, "ProgressPanel");
        AddGroup(groups, root, "SecondaryNavigation");
        var own = GetComponent<CanvasGroup>();
        if (own != null) groups.Add(own);

        var startAlpha = new float[groups.Count];
        for (int i = 0; i < groups.Count; i++)
        {
            groups[i].interactable = false;
            groups[i].blocksRaycasts = false;
            startAlpha[i] = groups[i].alpha;
        }

        // ---- Flash overlay (also blocks clicks while launching) ----
        var flash = MakeImage("LaunchFlash", root, Color.white);
        flash.rectTransform.anchorMin = Vector2.zero;
        flash.rectTransform.anchorMax = Vector2.one;
        flash.rectTransform.offsetMin = Vector2.zero;
        flash.rectTransform.offsetMax = Vector2.zero;
        flash.color = new Color(1f, 1f, 1f, 0f);
        flash.raycastTarget = true;

        // ---- Countdown text ----
        var count = MakeText("LaunchCountdown", root, font);
        count.alignment = TextAlignmentOptions.Center;
        count.color = Color.white;
        count.rectTransform.anchorMin = count.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        count.rectTransform.sizeDelta = new Vector2(1200f, 400f);
        count.rectTransform.anchoredPosition = new Vector2(0f, 150f);
        count.text = "";

        // ---- Rocket + exhaust ----
        RectTransform rocketRt = null;
        var puffs = new List<Puff>();
        Sprite glow = OrbitSprites.Glow(64);
        academyMode = false;
        rocketGroup = null;
        flameImg = null;
        flameRt = null;
        rocket3D = null;
        if (rocket3DPrefab != null)
        {
            var cam3 = (amb != null && amb.cam != null) ? amb.cam : Camera.main;
            rocket3D = OrbitRocket3D.Create(rocket3DPrefab, cam3, thrustFlameMaterial, thrustSmokeMaterial, rocket3DScreenHeight, rocket3DRestViewport);
        }

        if (rocket3D != null)
        {
            // 3D rocket handles its own model + thrust VFX, nothing to build on the canvas
        }
        else if (academyRocketPrefab != null)
        {
            academyMode = true;
            float k = academyRocketHeight / AcademyNativeHeight;
            academyFlameReach = 336f * 0.42f * k * 0.35f;

            var holderGo = new GameObject("LaunchRocket", typeof(RectTransform), typeof(CanvasGroup));
            rocketRt = holderGo.GetComponent<RectTransform>();
            rocketRt.SetParent(root, false);
            rocketRt.anchorMin = rocketRt.anchorMax = rocketRt.pivot = new Vector2(0.5f, 0.5f);
            rocketRt.sizeDelta = new Vector2(100f * k, AcademyNativeHeight * k);
            rocketRt.anchoredPosition = rocketRestPosition;
            rocketRt.localScale = Vector3.one;
            rocketGroup = holderGo.GetComponent<CanvasGroup>();
            rocketGroup.alpha = 0f;
            rocketGroup.blocksRaycasts = false;
            rocketGroup.interactable = false;

            var inst = Instantiate(academyRocketPrefab, rocketRt, false);
            inst.SetActive(true);
            var instRt = (RectTransform)inst.transform;
            instRt.anchorMin = instRt.anchorMax = new Vector2(0.5f, 0.5f);
            instRt.pivot = new Vector2(0.5f, 0f);
            instRt.sizeDelta = new Vector2(100f, AcademyNativeHeight);
            instRt.localScale = Vector3.one * k;
            instRt.localRotation = Quaternion.identity;
            instRt.anchoredPosition = new Vector2(0f, -AcademyNativeHeight * k * 0.5f);
            foreach (var g in inst.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;

            var flameGo = new GameObject("Flame", typeof(RectTransform));
            flameRt = flameGo.GetComponent<RectTransform>();
            flameRt.SetParent(instRt, false);
            flameRt.anchorMin = flameRt.anchorMax = new Vector2(0.5f, 0f);
            flameRt.pivot = new Vector2(0.5f, 1f);
            flameImg = flameGo.AddComponent<Image>();
            flameImg.raycastTarget = false;
            flameRt.SetAsFirstSibling();
            AnimateFlame(false, 0f);

            MakePuffs(puffs, root, glow);
        }
        else if (rocket != null)
        {
            rocket.gameObject.SetActive(true);
            rocketRt = rocket.rectTransform;
            rocketRt.SetParent(root, false);
            rocketRt.anchorMin = rocketRt.anchorMax = rocketRt.pivot = new Vector2(0.5f, 0.5f);
            float aspect = rocket.sprite != null ? rocket.sprite.rect.width / rocket.sprite.rect.height : 1f;
            rocketRt.sizeDelta = new Vector2(rocketRestHeight * aspect, rocketRestHeight);
            rocketRt.anchoredPosition = rocketRestPosition;
            rocketRt.localRotation = Quaternion.Euler(0f, 0f, rocketRotation);
            rocketRt.localScale = Vector3.one;
            rocket.raycastTarget = false;
            rocket.color = new Color(1f, 1f, 1f, 0f);

            for (int i = 0; i < PuffCount; i++)
            {
                var p = new Puff { img = MakeImage("Exhaust" + i, root, accent) };
                p.img.sprite = glow;
                p.img.raycastTarget = false;
                p.img.rectTransform.sizeDelta = new Vector2(150f, 150f);
                p.img.enabled = false;
                puffs.Add(p);
            }
        }

        // draw order: exhaust, rocket, countdown, flash on top
        foreach (var p in puffs) p.img.rectTransform.SetAsLastSibling();
        if (rocketRt != null) rocketRt.SetAsLastSibling();
        count.rectTransform.SetAsLastSibling();
        flash.rectTransform.SetAsLastSibling();

        float puffTimer = 0f;
        int puffIndex = 0;

        // ---- 1) fade menu out ----
        float t = 0f;
        while (t < fadeOutTime)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / fadeOutTime);
            for (int i = 0; i < groups.Count; i++) groups[i].alpha = Mathf.Lerp(startAlpha[i], 0f, u);
            yield return null;
        }
        for (int i = 0; i < groups.Count; i++) groups[i].alpha = 0f;

        // ---- 2) countdown ----
        string[] words = { "3", "2", "1" };
        for (int step = 0; step < words.Length; step++)
        {
            count.text = words[step];
            count.fontSize = 240f;
            UISound.PlayHover();

            t = 0f;
            while (t < countStep)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / countStep);
                float overall = (step + u) / words.Length;

                float punch = u < 0.25f ? Mathf.Lerp(1.7f, 1f, EaseOutBack(u / 0.25f)) : 1f;
                count.rectTransform.localScale = Vector3.one * punch;
                float a = u > 0.8f ? Mathf.Lerp(1f, 0.15f, (u - 0.8f) / 0.2f) : 1f;
                count.color = new Color(1f, 1f, 1f, a);

                if (amb != null)
                {
                    float amp = Mathf.Lerp(0.008f, maxShake * 0.6f, overall);
                    amb.shakeOffset = UnityEngine.Random.insideUnitSphere * amp;
                }

                if (rocket3D != null)
                {
                    float arrive = Mathf.Clamp01((step + u) / 0.7f);
                    rocket3D.SetState(arrive, 0f, Mathf.Lerp(0.1f, 0.6f, overall), Mathf.Lerp(0.0015f, 0.011f, overall));
                }

                if (rocketRt != null)
                {
                    float fade = Mathf.Clamp01((step + u) / 0.7f);
                    SetRocketAlpha(fade);
                    float jitter = Mathf.Lerp(0.5f, 4f, overall);
                    rocketRt.anchoredPosition = rocketRestPosition + UnityEngine.Random.insideUnitCircle * jitter;
                    EmitPuffs(puffs, rocketRt, ref puffTimer, ref puffIndex, 0.06f, 0.5f);
                    AnimateFlame(false, Mathf.Clamp01(overall * 1.4f));
                }

                TickPuffs(puffs);
                yield return null;
            }
        }

        // ---- 3) lift off ----
        count.text = "LIFT OFF";
        if (rocket3D != null) rocket3D.Ignite();
        count.fontSize = 120f;
        UISound.PlayClick();

        float baseStarSpeed = 1f;
        ParticleSystem stars = amb != null ? amb.stars : null;
        if (stars != null) baseStarSpeed = stars.main.simulationSpeed;
        if (amb != null) amb.parallaxEnabled = false;

        t = 0f;
        while (t < ascentTime)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / ascentTime);
            float e = u * u * u;

            if (amb != null)
            {
                amb.dolly = dollyDistance * e;
                amb.fovOffset = fovPull * e;
                amb.shakeOffset = UnityEngine.Random.insideUnitSphere * Mathf.Lerp(maxShake * 0.6f, maxShake * 1.6f, u);
            }

            if (stars != null)
            {
                var main = stars.main;
                main.simulationSpeed = Mathf.Lerp(baseStarSpeed, baseStarSpeed * starSpeedBoost, e);
            }

            if (rocket3D != null)
                rocket3D.SetState(1f, u * u, Mathf.Lerp(0.9f, 1f, u), 0.006f);

            if (rocketRt != null)
            {
                float y = Mathf.Lerp(rocketRestPosition.y, 1250f, u * u);
                rocketRt.anchoredPosition = new Vector2(rocketRestPosition.x + UnityEngine.Random.Range(-3f, 3f), y);
                rocketRt.localScale = Vector3.one * Mathf.Lerp(1f, 1.3f, u);
                EmitPuffs(puffs, rocketRt, ref puffTimer, ref puffIndex, 0.025f, 1f + u);
                AnimateFlame(true, 1f);
            }

            float ca = u < 0.35f ? 1f : Mathf.Lerp(1f, 0f, (u - 0.35f) / 0.25f);
            count.color = new Color(1f, 1f, 1f, Mathf.Clamp01(ca));
            count.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.4f, 1f, Mathf.Clamp01(u / 0.2f));

            float fa = u > 0.72f ? (u - 0.72f) / 0.28f : 0f;
            flash.color = new Color(1f, 1f, 1f, Mathf.Clamp01(fa));

            TickPuffs(puffs);
            yield return null;
        }

        flash.color = Color.white;
        yield return null;

        if (onComplete != null) onComplete();
    }

    // ---------- helpers ----------

    private void MakePuffs(List<Puff> puffs, Transform root, Sprite glow)
    {
        for (int i = 0; i < PuffCount; i++)
        {
            var p = new Puff { img = MakeImage("Exhaust" + i, root, accent) };
            p.img.sprite = glow;
            p.img.raycastTarget = false;
            p.img.rectTransform.sizeDelta = new Vector2(150f, 150f);
            p.img.enabled = false;
            puffs.Add(p);
        }
    }

    private void SetRocketAlpha(float a)
    {
        if (academyMode)
        {
            if (rocketGroup != null) rocketGroup.alpha = a;
        }
        else if (rocket != null)
        {
            rocket.color = new Color(1f, 1f, 1f, a);
        }
    }

    // Same flame frames and attach rule as the Space Academy launch stage.
    private void AnimateFlame(bool big, float power)
    {
        if (!academyMode || flameImg == null) return;
        var set = (big && flameBig != null && flameBig.Length > 0) ? flameBig : flameSmall;
        if (set == null || set.Length == 0) return;

        var sp = set[(int)(Time.unscaledTime * 20f) % set.Length];
        if (sp == null) return;
        float s = big ? 0.42f : Mathf.Lerp(0.26f, 0.34f, power);
        flameImg.sprite = sp;
        flameRt.sizeDelta = sp.rect.size * s;
        flameRt.anchoredPosition = new Vector2(3.5f, 6f + 45f * s);
    }

    private static void AddGroup(List<CanvasGroup> list, Transform root, string childName)
    {
        var t = root.Find(childName);
        if (t == null) return;
        var g = t.GetComponent<CanvasGroup>();
        if (g != null) list.Add(g);
    }

    private static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float p = x - 1f;
        return 1f + c3 * p * p * p + c1 * p * p;
    }

    private Image MakeImage(string objName, Transform parent, Color color)
    {
        var go = new GameObject(objName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = color;
        return img;
    }

    private TextMeshProUGUI MakeText(string objName, Transform parent, TMP_FontAsset font)
    {
        var go = new GameObject(objName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.raycastTarget = false;
        tmp.fontStyle = FontStyles.Bold;
        return tmp;
    }

    private void EmitPuffs(List<Puff> puffs, RectTransform rocketRt, ref float timer, ref int index, float interval, float sizeMul)
    {
        timer += Time.unscaledDeltaTime;
        while (timer >= interval)
        {
            timer -= interval;
            var p = puffs[index];
            index = (index + 1) % puffs.Count;

            Vector2 back;
            float half;
            if (academyMode)
            {
                // Upright Academy rocket: the engine is straight down, with the flame reaching a bit below the base.
                back = Vector2.down;
                half = (rocketRt.sizeDelta.y * 0.5f + academyFlameReach) * rocketRt.localScale.x;
            }
            else
            {
                // The engine sits on the sprite's "engineDirection" side; rotate that into canvas space.
                back = Quaternion.Euler(0f, 0f, rocketRotation) * engineDirection.normalized;
                half = Mathf.Abs(Vector2.Dot(engineDirection.normalized, Vector2.right)) > 0.5f
                    ? rocketRt.sizeDelta.x * 0.5f
                    : rocketRt.sizeDelta.y * 0.5f;
                half *= rocketRt.localScale.x;
            }

            p.img.rectTransform.anchorMin = p.img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            p.img.rectTransform.anchoredPosition = rocketRt.anchoredPosition + back * half * 0.9f
                                                   + UnityEngine.Random.insideUnitCircle * 8f;
            p.img.rectTransform.sizeDelta = Vector2.one * (130f * sizeMul);
            p.img.enabled = true;
            p.age = 0f;
        }
    }

    private void TickPuffs(List<Puff> puffs)
    {
        float dt = Time.unscaledDeltaTime;
        foreach (var p in puffs)
        {
            if (p.age > PuffLife)
            {
                if (p.img.enabled) p.img.enabled = false;
                continue;
            }

            p.age += dt;
            float u = Mathf.Clamp01(p.age / PuffLife);
            p.img.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.1f, 0.25f, u);
            var c = Color.Lerp(Color.white, academyMode ? warmPuff : accent, u);
            c.a = Mathf.Lerp(0.9f, 0f, u);
            p.img.color = c;
        }
    }
}
