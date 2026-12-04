using UnityEngine;

/// <summary>
/// Ambient 3D life for the Orbit Menu: slow Earth spin, gentle mouse parallax, and a single place
/// that owns the camera offset so the lift-off sequence can add dolly, FOV pull and shake safely.
/// </summary>
public class OrbitAmbient : MonoBehaviour
{
    [Header("Targets (auto-found when empty)")]
    public Transform earth;
    public ParticleSystem stars;
    public Camera cam;

    [Header("Motion")]
    [SerializeField] private float earthSpinDegPerSec = 3f;
    [SerializeField] private float parallaxAmount = 0.35f;
    [SerializeField] private float parallaxSmooth = 3f;

    // Driven by OrbitLiftoff.
    [HideInInspector] public Vector3 shakeOffset;
    [HideInInspector] public float dolly;
    [HideInInspector] public float fovOffset;
    [HideInInspector] public bool parallaxEnabled = true;

    private Vector3 basePosition;
    private float baseFov;
    private Vector2 parallax;

    private void Awake()
    {
        if (cam == null) cam = Camera.main;
        if (earth == null)
        {
            var e = GameObject.Find("Earth");
            if (e != null) earth = e.transform;
        }
        if (stars == null)
        {
            var s = GameObject.Find("Stars");
            if (s != null) stars = s.GetComponent<ParticleSystem>();
        }

        if (cam != null)
        {
            basePosition = cam.transform.position;
            baseFov = cam.fieldOfView;
        }
    }

    private void LateUpdate()
    {
        if (cam == null) return;

        float dt = Time.unscaledDeltaTime;

        if (earth != null)
        {
            earth.Rotate(0f, earthSpinDegPerSec * dt, 0f, Space.Self);
        }

        Vector2 target = Vector2.zero;
#if ENABLE_LEGACY_INPUT_MANAGER
        if (parallaxEnabled && Screen.width > 0 && Screen.height > 0)
        {
            Vector2 m = new Vector2(Input.mousePosition.x / Screen.width, Input.mousePosition.y / Screen.height) * 2f - Vector2.one;
            target = Vector2.ClampMagnitude(m, 1f);
        }
#endif
        parallax = Vector2.Lerp(parallax, target, 1f - Mathf.Exp(-parallaxSmooth * dt));

        cam.transform.position = basePosition
                                 + new Vector3(parallax.x * parallaxAmount, parallax.y * parallaxAmount * 0.6f, dolly)
                                 + shakeOffset;
        cam.fieldOfView = baseFov + fovOffset;
    }
}
