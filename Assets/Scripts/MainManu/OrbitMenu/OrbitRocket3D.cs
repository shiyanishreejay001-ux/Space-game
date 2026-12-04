using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 3D rocket + thrust VFX for the Orbit Menu lift-off. It is parented to the menu camera, so it stays glued
/// to the screen while the camera dollies / shakes, and its exhaust particles simulate in WORLD space, so
/// they trail behind the rocket as it climbs. OrbitLiftoff drives it with SetState().
/// The model is auto-normalised (any scale, pivot at its base), so the same prefab used elsewhere just works.
/// </summary>
public class OrbitRocket3D : MonoBehaviour
{
    private const float Depth = 8f;   // distance in front of the camera (UI canvas sits at 1, so UI stays on top)

    private class Flame
    {
        public ParticleSystem ps;
        public float rate, speedLo, speedHi, sizeLo, sizeHi;
        public bool smoke;
    }

    private Camera cam;
    private Transform spin;
    private Transform model;
    private Transform engine;
    private Renderer[] bodyRenderers;
    private Light thrustLight;
    private ParticleSystem sparks;
    private readonly List<Flame> flames = new List<Flame>();

    private float height;
    private Vector2 restViewport;
    private float arrive, rise, targetPower, jitter;
    private float power, flare;
    private bool bodyShown = true;

    public static OrbitRocket3D Create(GameObject prefab, Camera cam, Material flameMat, Material smokeMat,
                                       float screenHeight01, Vector2 restViewport)
    {
        if (prefab == null || cam == null) return null;
        var go = new GameObject("LaunchRocket3D");
        var r = go.AddComponent<OrbitRocket3D>();
        r.Build(prefab, cam, flameMat, smokeMat, screenHeight01, restViewport);
        return r;
    }

    /// <param name="arrive">0..1 fly-in from below the rest spot (1 = on the pad)</param>
    /// <param name="rise">0..1 lift-off progress (1 = far above the top of the screen)</param>
    /// <param name="thrust">0..1 engine strength</param>
    /// <param name="shake">jitter amount in viewport units</param>
    public void SetState(float arrive, float rise, float thrust, float shake)
    {
        this.arrive = Mathf.Clamp01(arrive);
        this.rise = Mathf.Clamp01(rise);
        targetPower = Mathf.Clamp01(thrust);
        jitter = shake;
    }

    /// <summary>Engine ignition flare: brief extra-bright burst of flame, sparks and light.</summary>
    public void Ignite()
    {
        flare = 1f;
        if (sparks != null) sparks.Emit(60);
    }

    // ---------------------------------------------------------------- build

    private void Build(GameObject prefab, Camera camera, Material flameMat, Material smokeMat,
                       float screenHeight01, Vector2 rest)
    {
        cam = camera;
        restViewport = rest;

        // measure + normalise the model while this object is still at the world origin
        transform.position = Vector3.zero;
        transform.rotation = Quaternion.identity;
        transform.localScale = Vector3.one;

        spin = new GameObject("Spin").transform;
        spin.SetParent(transform, false);

        var inst = Instantiate(prefab, spin, false);
        inst.SetActive(true);
        model = inst.transform;
        foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Destroy(c);
        foreach (var rb in inst.GetComponentsInChildren<Rigidbody>(true)) Destroy(rb);

        bodyRenderers = inst.GetComponentsInChildren<Renderer>(true);
        Bounds b = Measure();
        float visibleH = 2f * Depth * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        height = Mathf.Max(0.01f, screenHeight01 * visibleH);
        float s = b.size.y > 0.0001f ? height / b.size.y : 1f;
        model.localScale *= s;
        b = Measure();
        model.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);   // pivot = bottom centre

        // engine nozzle: just inside the base, firing straight down (-Y)
        engine = new GameObject("Engine").transform;
        engine.SetParent(spin, false);
        engine.localPosition = new Vector3(0f, height * 0.03f, 0f);
        engine.localRotation = Quaternion.Euler(90f, 0f, 0f);

        BuildThrust(flameMat, smokeMat);

        transform.SetParent(cam.transform, false);
        transform.localRotation = Quaternion.identity;
        ApplyPose(0f);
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

    private void BuildThrust(Material flameMat, Material smokeMat)
    {
        float H = height;

        // warm light under the engine, so the rocket body picks up the glow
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
            Debug.LogWarning("OrbitRocket3D: no thrust flame material assigned, rocket will have no flame.");
            return;
        }

        // hot core
        AddFlame("ThrustCore", flameMat, 120f, 0.24f, 0.36f, 2.6f * H, 3.5f * H, 0.30f * H, 0.42f * H, 2.5f, 0.07f * H,
                 Grad(new Color(1f, 1f, 0.88f, 1f), new Color(1f, 0.82f, 0.38f, 0.9f), new Color(1f, 0.42f, 0.08f, 0.5f), new Color(0.6f, 0.1f, 0f, 0f)),
                 Curve(1f, 0.85f, 0.45f, 0.1f), false, 300, 0f);

        // outer orange plume
        AddFlame("ThrustPlume", flameMat, 46f, 0.40f, 0.66f, 1.8f * H, 2.6f * H, 0.50f * H, 0.74f * H, 6f, 0.10f * H,
                 Grad(new Color(1f, 0.58f, 0.16f, 0.36f), new Color(1f, 0.36f, 0.06f, 0.26f), new Color(0.55f, 0.12f, 0.02f, 0.1f), new Color(0.2f, 0.05f, 0f, 0f)),
                 Curve(0.6f, 0.9f, 0.7f, 0.2f), false, 200, 0f);

        // fast embers
        var sp = AddFlame("ThrustSparks", flameMat, 32f, 0.35f, 0.8f, 3f * H, 6.5f * H, 0.025f * H, 0.05f * H, 14f, 0.10f * H,
                          Grad(new Color(1f, 0.95f, 0.6f, 1f), new Color(1f, 0.62f, 0.2f, 0.9f), new Color(1f, 0.35f, 0.05f, 0.5f), new Color(0.5f, 0.1f, 0f, 0f)),
                          Curve(1f, 1f, 0.7f, 0.2f), true, 200, 0f);
        sparks = sp.ps;

        // soft exhaust smoke that hangs in space behind the rocket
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
        go.SetActive(false);                       // configure while inactive, then switch on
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

    // ---------------------------------------------------------------- per frame

    private void Update()
    {
        if (cam == null) { Destroy(gameObject); return; }

        float dt = Time.unscaledDeltaTime;
        power = Mathf.Lerp(power, targetPower, 1f - Mathf.Exp(-9f * dt));
        flare = Mathf.MoveTowards(flare, 0f, dt * 1.6f);

        ApplyPose(dt);

        // 3D feel: slow yaw + tiny sway while the engines are running
        float t = Time.unscaledTime;
        float yaw = t * 26f;
        float roll = Mathf.Sin(t * 1.7f) * (1.2f + 2.5f * power);
        float pitch = Mathf.Sin(t * 1.1f + 1f) * 1.2f;
        spin.localRotation = Quaternion.Euler(pitch, yaw, roll);

        // body visible only once it has started arriving
        bool show = arrive > 0.001f;
        if (show != bodyShown)
        {
            bodyShown = show;
            foreach (var r in bodyRenderers) if (r != null) r.enabled = show;
        }

        // thrust
        float gate = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, arrive));
        float p = Mathf.Clamp01(power + flare * 0.6f);
        float strength = Mathf.Lerp(0.3f, 1f, p);
        foreach (var f in flames)
        {
            var em = f.ps.emission;
            em.rateOverTime = f.rate * (f.smoke ? Mathf.Lerp(0.2f, 1f, p) : strength) * gate * (1f + flare);
            float sf = f.smoke ? Mathf.Lerp(0.8f, 1.2f, p) : Mathf.Lerp(0.55f, 1.15f, p) + flare * 0.25f;
            float zf = f.smoke ? 1f : Mathf.Lerp(0.6f, 1.1f, p) + flare * 0.3f;
            var main = f.ps.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(f.speedLo * sf, f.speedHi * sf);
            main.startSize = new ParticleSystem.MinMaxCurve(f.sizeLo * zf, f.sizeHi * zf);
        }

        if (thrustLight != null)
        {
            float flicker = 0.85f + 0.3f * Mathf.PerlinNoise(t * 22f, 3.7f);
            thrustLight.intensity = Mathf.Lerp(0.5f, 3.2f, p) * flicker * gate * (1f + flare * 0.8f);
        }
    }

    private void ApplyPose(float dt)
    {
        float tanH = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float halfH = Depth * tanH;
        float halfW = halfH * cam.aspect;

        float arr = 1f - Mathf.Pow(1f - arrive, 3f);            // ease-out fly-in
        float vy = Mathf.Lerp(restViewport.y - 0.30f, restViewport.y, arr);
        vy = Mathf.Lerp(vy, 1.6f, rise);
        float vx = restViewport.x;
        if (jitter > 0f)
        {
            var j = Random.insideUnitCircle * jitter;
            vx += j.x;
            vy += j.y * 0.6f;
        }

        transform.localPosition = new Vector3((vx - 0.5f) * 2f * halfW, (vy - 0.5f) * 2f * halfH, Depth);
        float sc = Mathf.Lerp(0.85f, 1f, arr) * Mathf.Lerp(1f, 1.25f, rise);
        spin.localScale = Vector3.one * sc;
    }
}
