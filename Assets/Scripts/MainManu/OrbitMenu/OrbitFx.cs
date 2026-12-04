using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Part 1 of the Orbit Menu interactivity pass: node halos that react to hover and selection,
/// spark bursts, an expanding ring pulse, a soft cursor trail, drifting sparks from the front node,
/// and two synthesized sounds (swoosh on rotate, chime on select). Everything is built at runtime and
/// added by OrbitMenuController, so no scene wiring is needed. All UI images ignore raycasts.
/// </summary>
[DisallowMultipleComponent]
public class OrbitFx : MonoBehaviour
{
    private class Spark
    {
        public Image img;
        public RectTransform rt;
        public Vector2 pos;
        public Vector2 vel;
        public float life;
        public float maxLife;
        public float size;
        public Color col;
    }

    private const int PoolSize = 72;

    private OrbitMenuController owner;
    private RectTransform root;
    private Canvas canvas;
    private Sprite glow;
    private Color accent;

    private Image[] halos;
    private RectTransform[] haloRts;
    private float[] punch;
    private float[] flash;

    private readonly List<Spark> pool = new List<Spark>();
    private Image pulse;
    private RectTransform pulseRt;
    private float pulseT = 1f;
    private float pulseStrength;

    private Vector2 lastMouse;
    private bool hasLastMouse;
    private float trailTimer;
    private float frontTimer;

    private AudioSource audioSrc;
    private AudioClip swoosh;
    private AudioClip chime;
    private bool ready;

    // ------------------------------------------------------------------ setup

    public void Init(OrbitMenuController menu)
    {
        if (ready) return;

        owner = menu;
        root = transform as RectTransform;
        canvas = GetComponentInParent<Canvas>();
        glow = OrbitSprites.Glow(64);
        accent = owner.Accent;

        int count = owner.NodeCount;
        halos = new Image[count];
        haloRts = new RectTransform[count];
        punch = new float[count];
        flash = new float[count];

        // Halos sit behind the nodes (right after the orbit line).
        var haloLayer = NewLayer("OrbitHalos");
        haloLayer.SetSiblingIndex(1);
        owner.AddLeadingChild();
        for (int i = 0; i < count; i++)
        {
            halos[i] = NewGlow("Halo" + i, haloLayer);
            haloRts[i] = halos[i].rectTransform;
            halos[i].color = new Color(accent.r, accent.g, accent.b, 0f);
        }

        // Sparks and the pulse ring sit on top.
        var sparkLayer = NewLayer("OrbitSparks");

        var pulseGo = new GameObject("OrbitPulse", typeof(RectTransform));
        pulseGo.transform.SetParent(sparkLayer, false);
        pulseRt = pulseGo.GetComponent<RectTransform>();
        pulseRt.anchorMin = pulseRt.anchorMax = pulseRt.pivot = new Vector2(0.5f, 0.5f);
        pulse = pulseGo.AddComponent<Image>();
        pulse.sprite = owner.RingSprite;
        pulse.raycastTarget = false;
        pulse.color = new Color(accent.r, accent.g, accent.b, 0f);
        if (pulse.sprite != null) pulseRt.sizeDelta = new Vector2(pulse.sprite.rect.width, pulse.sprite.rect.height);
        pulseRt.anchoredPosition = owner.RingCenter;

        for (int i = 0; i < PoolSize; i++)
        {
            var img = NewGlow("Spark" + i, sparkLayer);
            img.gameObject.SetActive(false);
            pool.Add(new Spark { img = img, rt = img.rectTransform });
        }

        var audioGo = new GameObject("OrbitFxAudio");
        audioGo.transform.SetParent(transform, false);
        audioSrc = audioGo.AddComponent<AudioSource>();
        audioSrc.playOnAwake = false;
        audioSrc.spatialBlend = 0f;
        audioSrc.ignoreListenerPause = true;
        swoosh = BuildSwoosh();
        chime = BuildChime();

        ready = true;
    }

    private RectTransform NewLayer(string layerName)
    {
        var go = new GameObject(layerName, typeof(RectTransform));
        go.transform.SetParent(transform, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = Vector2.zero;
        rt.anchoredPosition = Vector2.zero;
        return rt;
    }

    private Image NewGlow(string objName, RectTransform parent)
    {
        var go = new GameObject(objName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        var img = go.AddComponent<Image>();
        img.sprite = glow;
        img.raycastTarget = false;
        return img;
    }

    // ------------------------------------------------------------------ events from the menu

    public float Punch(int index)
    {
        if (!ready || index < 0 || index >= punch.Length) return 1f;
        return 1f + 0.12f * punch[index];
    }

    public void OnHover(int index)
    {
        if (!ready || index < 0 || index >= punch.Length) return;
        punch[index] = Mathf.Max(punch[index], 0.4f);
        Burst(owner.NodePosition(index), 6, 130f, 16f, 0.35f);
    }

    public void OnRotate()
    {
        if (!ready) return;
        StartPulse(0.35f);
        if (swoosh != null) audioSrc.PlayOneShot(swoosh, 0.35f);
    }

    public void OnActivate(int index)
    {
        if (!ready || index < 0 || index >= punch.Length) return;
        flash[index] = 1f;
        punch[index] = 1f;
        Burst(owner.NodePosition(index), 30, 330f, 22f, 0.9f);
        StartPulse(0.9f);
        if (chime != null) audioSrc.PlayOneShot(chime, 0.7f);
    }

    private void StartPulse(float strength)
    {
        pulseT = 0f;
        pulseStrength = strength;
    }

    // ------------------------------------------------------------------ per frame

    private void Update()
    {
        if (!ready) return;

        float dt = Time.unscaledDeltaTime;
        float t = Time.unscaledTime;
        bool locked = owner.InteractionLocked;

        UpdateHalos(dt, t);
        UpdatePulse(dt);
        UpdateSparks(dt);

        if (locked)
        {
            hasLastMouse = false;
            return;
        }

        // Cursor trail
        trailTimer -= dt;
        if (MouseLocal(out Vector2 m))
        {
            if (hasLastMouse && trailTimer <= 0f && (m - lastMouse).sqrMagnitude > 16f)
            {
                Emit(m, Random.insideUnitCircle * 25f, 0.5f, 18f, Color.Lerp(accent, Color.white, 0.4f));
                trailTimer = 0.035f;
            }
            lastMouse = m;
            hasLastMouse = true;
        }

        // Tiny sparks drifting off the front node
        frontTimer -= dt;
        if (frontTimer <= 0f)
        {
            frontTimer = 0.22f;
            int f = owner.Selected;
            Vector2 p = owner.NodePosition(f);
            Vector2 sz = owner.NodeSize(f);
            p.x += Random.Range(-0.45f, 0.45f) * sz.x;
            p.y += Random.Range(-0.3f, 0.3f) * sz.y;
            Emit(p, new Vector2(Random.Range(-12f, 12f), Random.Range(25f, 55f)), 0.9f, 12f, accent);
        }
    }

    private void UpdateHalos(float dt, float t)
    {
        for (int i = 0; i < halos.Length; i++)
        {
            punch[i] = Mathf.MoveTowards(punch[i], 0f, dt * 3.5f);
            flash[i] = Mathf.MoveTowards(flash[i], 0f, dt * 1.8f);

            float depth = owner.NodeDepth(i);
            float breathe = Mathf.Pow(depth, 6f) * (0.2f + 0.08f * Mathf.Sin(t * 2.2f));
            float intensity = owner.NodeHover(i) * 0.6f + breathe + flash[i] * 0.9f;

            Vector2 size = owner.NodeSize(i);
            haloRts[i].anchoredPosition = owner.NodePosition(i);
            haloRts[i].sizeDelta = new Vector2(size.x * 1.3f + flash[i] * 90f, size.y * 2.2f + flash[i] * 70f);

            var c = accent;
            c.a = Mathf.Clamp01(intensity) * owner.NodeAlpha(i);
            halos[i].color = c;
        }
    }

    private void UpdatePulse(float dt)
    {
        if (pulseT < 1f)
        {
            pulseT = Mathf.Min(1f, pulseT + dt / 0.95f);
            float e = 1f - Mathf.Pow(1f - pulseT, 2f);
            pulseRt.localScale = Vector3.one * (1f + 0.3f * e);
            pulseRt.anchoredPosition = owner.RingCenter;
            var pc = accent;
            pc.a = pulseStrength * Mathf.Pow(1f - pulseT, 1.5f);
            pulse.color = pc;
        }
        else if (pulse.color.a > 0f)
        {
            pulse.color = new Color(accent.r, accent.g, accent.b, 0f);
        }
    }

    private void UpdateSparks(float dt)
    {
        float drag = Mathf.Exp(-2.2f * dt);
        for (int i = 0; i < pool.Count; i++)
        {
            var s = pool[i];
            if (s.life <= 0f) continue;

            s.life -= dt;
            if (s.life <= 0f)
            {
                s.img.gameObject.SetActive(false);
                continue;
            }

            s.vel *= drag;
            s.pos += s.vel * dt;
            float k = s.life / s.maxLife;
            s.rt.anchoredPosition = s.pos;
            float sz = s.size * (0.4f + 0.6f * k);
            s.rt.sizeDelta = new Vector2(sz, sz);
            var c = s.col;
            c.a = k;
            s.img.color = c;
        }
    }

    // ------------------------------------------------------------------ sparks

    private void Burst(Vector2 pos, int count, float speed, float size, float lifeScale)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized;
            float sp = speed * Random.Range(0.35f, 1f);
            Color col = Color.Lerp(accent, Color.white, Random.value * 0.6f);
            Emit(pos, dir * sp, Random.Range(0.45f, 0.9f) * Mathf.Max(0.6f, lifeScale), size * Random.Range(0.6f, 1.1f), col);
        }
    }

    private void Emit(Vector2 pos, Vector2 vel, float life, float size, Color col)
    {
        Spark s = null;
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i].life <= 0f) { s = pool[i]; break; }
        }
        if (s == null) return;

        s.pos = pos;
        s.vel = vel;
        s.life = s.maxLife = life;
        s.size = size;
        s.col = col;
        s.rt.anchoredPosition = pos;
        s.rt.sizeDelta = new Vector2(size, size);
        s.img.color = col;
        s.img.gameObject.SetActive(true);
    }

    private bool MouseLocal(out Vector2 p)
    {
        p = Vector2.zero;
#if ENABLE_LEGACY_INPUT_MANAGER
        Camera cam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? canvas.worldCamera : null;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(root, Input.mousePosition, cam, out Vector2 lp))
        {
            p = lp - root.rect.center;
            return true;
        }
#endif
        return false;
    }

    // ------------------------------------------------------------------ synthesized sounds

    private static AudioClip BuildSwoosh()
    {
        const int sr = 44100;
        int n = Mathf.CeilToInt(sr * 0.3f);
        var d = new float[n];
        var rng = new System.Random(7);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / n;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            float a = Mathf.Lerp(0.04f, 0.3f, Mathf.Sin(t * Mathf.PI));
            lp += (noise - lp) * a;
            float env = Mathf.Sin(t * Mathf.PI);
            env *= env;
            d[i] = lp * env * 0.9f;
        }
        var clip = AudioClip.Create("Orbit_Swoosh", n, 1, sr, false);
        clip.SetData(d, 0);
        return clip;
    }

    private static AudioClip BuildChime()
    {
        const int sr = 44100;
        int n = Mathf.CeilToInt(sr * 0.6f);
        var d = new float[n];
        float[] freqs = { 784f, 1174.7f, 1568f };
        float[] starts = { 0f, 0.06f, 0.12f };
        for (int i = 0; i < n; i++)
        {
            float time = (float)i / sr;
            float v = 0f;
            for (int k = 0; k < freqs.Length; k++)
            {
                float tt = time - starts[k];
                if (tt < 0f) continue;
                float env = Mathf.Exp(-tt * 7f);
                v += Mathf.Sin(2f * Mathf.PI * freqs[k] * tt) * env * (1f - k * 0.2f);
            }
            v *= Mathf.Min(1f, time / 0.004f);
            d[i] = v * 0.28f;
        }
        var clip = AudioClip.Create("Orbit_Chime", n, 1, sr, false);
        clip.SetData(d, 0);
        return clip;
    }
}
