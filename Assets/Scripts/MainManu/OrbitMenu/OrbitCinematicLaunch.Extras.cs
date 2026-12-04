using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Extras for the cinematic lift-off: separating boosters, shock rings, procedural sound (no audio files needed)
/// and a shorter version for players who have already seen the launch once.
/// </summary>
public partial class OrbitCinematicLaunch
{
    [Header("Extras")]
    [SerializeField] private bool boosters = true;
    [Tooltip("Seconds after lift-off when the side boosters let go.")]
    [SerializeField] private float boosterSeparateAt = 1.7f;
    [Tooltip("How far from the rocket's centre line the boosters sit, as a fraction of rocket height.")]
    [SerializeField] private float boosterOffset = 0.14f;
    [SerializeField] private bool shockRings = true;
    [SerializeField] private bool sound = true;
    [SerializeField, Range(0f, 1f)] private float soundVolume = 0.8f;
    [Tooltip("After the first launch, later launches play a quick version (no long hero shot / slow countdown).")]
    [SerializeField] private bool shortAfterFirstLaunch = true;

    private const string SeenKey = "OrbitCinematic.Seen";
    private const float RingLife = 0.9f;

    private class Booster
    {
        public Transform root;
        public Vector3 localPos;
        public Vector3 side;
        public float tumble;
        public ParticleSystem flame;
    }

    private readonly List<Booster> boosterList = new List<Booster>();
    private readonly List<Transform> ringList = new List<Transform>();
    private readonly List<MeshRenderer> ringRend = new List<MeshRenderer>();
    private MaterialPropertyBlock ringBlock;

    private AudioSource rumbleSrc, shotSrc;
    private AudioClip boomClip;
    private bool boomPlayed, sepFired;
    private int lastTick = -1;

    private float introTime = 0.9f;
    private bool shortCaptured;
    private float oLead, oStep, oHold, oFlight;
    private int forceShort = -1;   // -1 = automatic, 0 = full, 1 = short

    public bool IsShortVersion { get; private set; }

    // ------------------------------------------------------------------ short version

    [ContextMenu("Reset 'seen launch' flag (next PLAY shows the full version)")]
    public void ResetSeen()
    {
        PlayerPrefs.DeleteKey(SeenKey);
    }

    /// <summary>For testing: -1 automatic, 0 force the full version, 1 force the short version.</summary>
    public void ForceShort(int mode)
    {
        forceShort = mode;
    }

    private void ApplyShortMode()
    {
        if (!shortCaptured)
        {
            oLead = leadIn; oStep = countStep; oHold = holdAfterIgnition; oFlight = flightTime;
            shortCaptured = true;
        }

        bool s = forceShort >= 0 ? forceShort == 1 : (shortAfterFirstLaunch && PlayerPrefs.GetInt(SeenKey, 0) == 1);
        IsShortVersion = s;
        leadIn = s ? 0.5f : oLead;
        countStep = s ? 0.3f : oStep;
        holdAfterIgnition = s ? 0.5f : oHold;
        flightTime = s ? 3.2f : oFlight;
        introTime = Mathf.Min(0.9f, leadIn);
    }

    private void MarkSeen()
    {
        PlayerPrefs.SetInt(SeenKey, 1);
        PlayerPrefs.Save();
    }

    // ------------------------------------------------------------------ build

    private void BuildExtras(Material flameMat, Material smokeMat)
    {
        if (boosters) BuildBoosters(flameMat);
        BuildRings(flameMat);
        BuildAudio();
    }

    private void BuildBoosters(Material flameMat)
    {
        Material baseMat = (bodyRenderers != null && bodyRenderers.Length > 0) ? bodyRenderers[0].sharedMaterial : null;
        Material white = MakeBoosterMaterial(baseMat, new Color(0.9f, 0.92f, 0.96f));
        Material orange = MakeBoosterMaterial(baseMat, new Color(1f, 0.42f, 0.1f));
        Material dark = MakeBoosterMaterial(baseMat, new Color(0.15f, 0.16f, 0.2f));

        float H = height;
        float len = H * 0.42f;
        float r = H * 0.032f;
        float baseY = H * 0.10f;

        for (int i = 0; i < 2; i++)
        {
            float sgn = i == 0 ? 1f : -1f;
            var b = new Booster();
            b.side = new Vector3(sgn, 0f, 0f);
            b.localPos = new Vector3(sgn * H * boosterOffset, baseY, 0f);
            b.tumble = sgn * 85f;

            var root = new GameObject("Booster" + i).transform;
            root.SetParent(rigRoot.transform, false);
            b.root = root;

            AddPart(root, PrimitiveType.Cylinder, "Body", new Vector3(0f, len * 0.5f, 0f), new Vector3(r * 2f, len * 0.5f, r * 2f), white);
            AddPart(root, PrimitiveType.Sphere, "Nose", new Vector3(0f, len, 0f), new Vector3(r * 2f, r * 3.2f, r * 2f), orange);
            AddPart(root, PrimitiveType.Cylinder, "Band", new Vector3(0f, len * 0.72f, 0f), new Vector3(r * 2.08f, len * 0.035f, r * 2.08f), orange);
            AddPart(root, PrimitiveType.Cylinder, "Nozzle", new Vector3(0f, -r * 0.2f, 0f), new Vector3(r * 1.3f, r * 0.45f, r * 1.3f), dark);

            if (flameMat != null)
            {
                b.flame = MakeBoosterFlame(root, flameMat, r);
            }

            boosterList.Add(b);
        }
    }

    private static Material MakeBoosterMaterial(Material baseMat, Color c)
    {
        Material m;
        if (baseMat != null)
        {
            m = new Material(baseMat);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", null);
        }
        else
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            m = new Material(sh);
        }
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.55f);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.65f);
        return m;
    }

    private static void AddPart(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 localScale, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
    }

    private ParticleSystem MakeBoosterFlame(Transform parent, Material mat, float r)
    {
        float H = height;
        var go = new GameObject("BoosterFlame");
        go.SetActive(false);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, -r * 0.3f, 0f);
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

        var ps = go.AddComponent<ParticleSystem>();
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = mat;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.useUnscaledTime = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 160;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.28f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(H * 1.2f, H * 2.0f);
        main.startSize = new ParticleSystem.MinMaxCurve(r * 3.5f, r * 5.5f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        var em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 0f;

        var sh = ps.shape;
        sh.enabled = true;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = 4f;
        sh.radius = r * 0.5f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(
            Grad(new Color(1f, 1f, 0.85f, 1f), new Color(1f, 0.7f, 0.3f, 0.9f), new Color(1f, 0.4f, 0.1f, 0.5f), new Color(0.5f, 0.1f, 0f, 0f)));

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, Curve(1f, 0.85f, 0.5f, 0.15f));

        go.SetActive(true);
        return ps;
    }

    private void BuildRings(Material flameMat)
    {
        var tex = MakeRingTexture(128);
        Material mat;
        if (flameMat != null)
        {
            mat = new Material(flameMat);
        }
        else
        {
            mat = new Material(Shader.Find("Sprites/Default"));
        }
        mat.mainTexture = tex;
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);

        ringBlock = new MaterialPropertyBlock();
        var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        for (int i = 0; i < 3; i++)
        {
            var go = new GameObject("ShockRing" + i);
            go.transform.SetParent(rigRoot.transform, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = quad;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.SetActive(false);
            ringList.Add(go.transform);
            ringRend.Add(mr);
        }
    }

    private static Texture2D MakeRingTexture(int n)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f;
                float dy = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float ring = Mathf.Exp(-Mathf.Pow((r - 0.78f) / 0.06f, 2f));
                float halo = 0.22f * Mathf.Exp(-Mathf.Pow((r - 0.62f) / 0.18f, 2f));
                float edge = 1f - Mathf.SmoothStep(0.9f, 1f, r);
                float a = Mathf.Clamp01(ring + halo) * edge;
                px[y * n + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    private void BuildAudio()
    {
        if (!sound) return;

        rumbleSrc = rigRoot.AddComponent<AudioSource>();
        rumbleSrc.clip = MakeRumble();
        rumbleSrc.loop = true;
        rumbleSrc.playOnAwake = false;
        rumbleSrc.spatialBlend = 0f;
        rumbleSrc.volume = 0f;
        rumbleSrc.ignoreListenerPause = true;

        shotSrc = rigRoot.AddComponent<AudioSource>();
        shotSrc.playOnAwake = false;
        shotSrc.spatialBlend = 0f;
        shotSrc.ignoreListenerPause = true;
        boomClip = MakeBoom();
    }

    // Low engine rumble: filtered noise plus two sub-bass tones, cross-faded so it loops without a click.
    private static AudioClip MakeRumble()
    {
        const int sr = 44100;
        const int n = sr * 2;
        const int xf = 4096;
        var raw = new float[n + xf];
        var rnd = new System.Random(7);
        float lp1 = 0f, lp2 = 0f;
        for (int i = 0; i < raw.Length; i++)
        {
            float w = (float)(rnd.NextDouble() * 2.0 - 1.0);
            lp1 += (w - lp1) * 0.02f;
            lp2 += (lp1 - lp2) * 0.05f;
            float tone = Mathf.Sin(2f * Mathf.PI * 47f * i / sr) * 0.35f + Mathf.Sin(2f * Mathf.PI * 71f * i / sr) * 0.2f;
            raw[i] = Mathf.Clamp(lp2 * 9f + tone * 0.6f, -1f, 1f);
        }

        var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            if (i < xf)
            {
                float a = (float)i / xf;
                d[i] = raw[i] * a + raw[n + i] * (1f - a);
            }
            else d[i] = raw[i];
        }

        var clip = AudioClip.Create("CinematicRumble", n, 1, sr, false);
        clip.SetData(d, 0);
        return clip;
    }

    // Ignition boom: a falling sub-bass sweep plus a burst of low-passed noise.
    private static AudioClip MakeBoom()
    {
        const int sr = 44100;
        int n = (int)(sr * 1.8f);
        var d = new float[n];
        var rnd = new System.Random(11);
        float phase = 0f, lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / sr;
            float f = 28f + 90f * Mathf.Exp(-t * 5f);
            phase += 2f * Mathf.PI * f / sr;
            float w = (float)(rnd.NextDouble() * 2.0 - 1.0);
            lp += (w - lp) * 0.12f;
            float env = Mathf.Exp(-t * 2.6f);
            float s = Mathf.Sin(phase) * 0.9f + lp * 2.2f * Mathf.Exp(-t * 7f);
            float attack = Mathf.Clamp01(t / 0.004f);
            d[i] = Mathf.Clamp(s * env * attack, -1f, 1f);
        }
        var clip = AudioClip.Create("CinematicBoom", n, 1, sr, false);
        clip.SetData(d, 0);
        return clip;
    }

    // ------------------------------------------------------------------ per frame

    private float RollAngle(float t)
    {
        float s0 = Mathf.Max(0f, t - tIgnite);
        return turntableRate * t + 80f * (1f - Mathf.Exp(-2.5f * t)) + (t > tIgnite ? 40f * s0 + 25f * s0 * s0 : 0f);
    }

    private float ExtraShake(float t)
    {
        if (!boosters) return 0f;
        float s = (t - tLift) - boosterSeparateAt;
        return (s >= 0f && s < 0.6f) ? (1f - s / 0.6f) * 1.2f : 0f;
    }

    private void EvaluateExtras(float t, float tau, float speed)
    {
        UpdateBoosters(t, tau);
        UpdateRings(t);
        UpdateAudio(t, tau);
    }

    private void UpdateBoosters(float t, float tau)
    {
        if (boosterList.Count == 0) return;

        float tauS = boosterSeparateAt;
        Sample(tauS, out Vector3 p0, out Vector3 d0, out float spd0);
        Quaternion q0 = Quaternion.FromToRotation(Vector3.up, d0) * Quaternion.Euler(0f, RollAngle(tLift + tauS), 0f);

        bool separated = tau >= tauS;
        if (separated && !sepFired)
        {
            sepFired = true;
            if (IsPlaying)
            {
                if (sparks != null) sparks.Emit(40);
                UISound.PlayClick();
            }
        }
        if (!separated) sepFired = false;

        foreach (var b in boosterList)
        {
            Vector3 pos;
            Quaternion rot;
            bool visible = true;
            float burn;

            if (!separated)
            {
                pos = spin.position + spin.rotation * b.localPos;
                rot = spin.rotation;
                burn = Mathf.Clamp01(power * 1.2f) * (t > tIgnite ? 1f : 0f);
            }
            else
            {
                float s = tau - tauS;
                Vector3 outDir = (q0 * b.side).normalized;
                Vector3 v0 = d0 * spd0 + outDir * 3.2f;
                pos = p0 + q0 * b.localPos + v0 * s + 0.5f * Vector3.down * 4f * s * s;
                Vector3 tumbleAxis = q0 * Vector3.Cross(b.side, Vector3.up);
                rot = Quaternion.AngleAxis(s * b.tumble, tumbleAxis) * q0;
                visible = s < 3f;
                burn = s < 0.45f ? 1f - s / 0.45f : 0f;
            }

            b.root.gameObject.SetActive(visible);
            b.root.SetPositionAndRotation(pos, rot);

            if (b.flame != null)
            {
                var em = b.flame.emission;
                em.rateOverTime = drive ? 70f * burn : 0f;
            }
        }
    }

    private void UpdateRings(float t)
    {
        if (ringList.Count == 0) return;

        for (int i = 0; i < ringList.Count; i++)
        {
            float tStart = i == 0 ? tLift : (i == 1 ? tLift + boosterSeparateAt : tFlash - 0.55f);
            float u = (t - tStart) / RingLife;
            bool alive = shockRings && u >= 0f && u <= 1f && (i != 1 || boosters);
            ringList[i].gameObject.SetActive(alive);
            if (!alive) continue;

            Vector3 pos, dir;
            if (i == 0)
            {
                pos = rocketBase + Vector3.up * 0.4f;
                dir = Vector3.up;
            }
            else
            {
                Sample(tStart - tLift, out pos, out dir, out _);
                pos += dir * (height * 0.25f);
            }

            float e = 1f - Mathf.Pow(1f - u, 3f);
            float size = Mathf.Lerp(height * 0.7f, height * (i == 0 ? 5.5f : 4f), e);
            float fade = Mathf.Pow(1f - u, 1.6f);
            var tint = i == 2 ? new Color(0.7f, 0.9f, 1f) : new Color(1f, 0.85f, 0.65f);
            var col = new Color(tint.r * fade, tint.g * fade, tint.b * fade, fade);

            ringList[i].SetPositionAndRotation(pos, Quaternion.LookRotation(dir));
            ringList[i].localScale = Vector3.one * size;

            ringBlock.Clear();
            ringBlock.SetColor("_BaseColor", col);
            ringBlock.SetColor("_Color", col);
            ringRend[i].SetPropertyBlock(ringBlock);
        }
    }

    private void UpdateAudio(float t, float tau)
    {
        if (rumbleSrc == null) return;

        if (!IsPlaying)
        {
            rumbleSrc.volume = 0f;
            if (rumbleSrc.isPlaying) rumbleSrc.Stop();
            return;
        }

        if (!rumbleSrc.isPlaying) rumbleSrc.Play();

        float v;
        if (t < leadIn) v = 0f;
        else if (t < tIgnite) v = Mathf.Lerp(0.05f, 0.35f, Mathf.InverseLerp(leadIn, tIgnite, t));
        else if (t < tLift) v = 0.75f;
        else v = Mathf.Lerp(0.9f, 0.65f, Smooth01(tau / 3f));
        v *= 1f - Smooth01((t - tFlash) / Mathf.Max(0.01f, flashTime));

        rumbleSrc.volume = v * soundVolume;
        rumbleSrc.pitch = Mathf.Lerp(0.8f, 1.35f, Mathf.Clamp01(power));

        // countdown ticks
        if (t >= leadIn && t < tIgnite)
        {
            int step = Mathf.Min(2, (int)((t - leadIn) / countStep));
            if (step != lastTick)
            {
                lastTick = step;
                UISound.PlayHover();
            }
        }

        // ignition boom
        if (t >= tIgnite && !boomPlayed)
        {
            boomPlayed = true;
            if (shotSrc != null && boomClip != null) shotSrc.PlayOneShot(boomClip, soundVolume);
        }
        if (t < tIgnite)
        {
            boomPlayed = false;
            if (t < leadIn) lastTick = -1;
        }
    }
}
