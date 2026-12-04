using TMPro;
using UnityEngine;

// Phase 5, step 2b: on-screen waypoint marker for the active mission.
// Targets: FlyToBody -> the target body; CheckpointScan -> nearest unscanned checkpoint.
// ReachOrbit has no world target, so the marker stays hidden. Off-screen or behind-camera
// targets pin the marker to the screen edge and point the arrow toward them.
// Read-only: it only reads objective state and positions.
public class MissionWaypointMarker : MonoBehaviour
{
    [Header("UI references")]
    [SerializeField] private RectTransform marker;      // moved around the canvas (anchors = center)
    [SerializeField] private RectTransform arrow;       // rotated when the target is off-screen
    [SerializeField] private TMP_Text distanceText;
    [SerializeField] private Canvas canvas;
    [SerializeField] private float edgePadding = 60f;

    [Header("Sources (auto-found if empty)")]
    [SerializeField] private FlyToBodyObjective flyToBody;
    [SerializeField] private Camera viewCamera;

    private MissionManager manager;
    private RectTransform canvasRect;
    private Rigidbody ship;
    private MissionCheckpoint[] checkpoints = new MissionCheckpoint[0];

    void Awake()
    {
        if (marker == null) marker = transform as RectTransform;
        if (canvas == null) canvas = GetComponentInParent<Canvas>();
        if (canvas != null) canvasRect = canvas.transform as RectTransform;
        marker.gameObject.SetActive(false);
    }

    void OnEnable()
    {
        manager = MissionManager.Instance;
        if (manager == null) manager = FindFirstObjectByType<MissionManager>();
        if (manager != null)
        {
            manager.OnMissionStarted += HandleStarted;
            manager.OnMissionCompleted += HandleEnded;
            manager.OnMissionFailed += HandleFailed;
        }
        if (flyToBody == null) flyToBody = FindFirstObjectByType<FlyToBodyObjective>();
    }

    void OnDisable()
    {
        if (manager == null) return;
        manager.OnMissionStarted -= HandleStarted;
        manager.OnMissionCompleted -= HandleEnded;
        manager.OnMissionFailed -= HandleFailed;
    }

    void HandleStarted(OrbitMissionData m)
    {
        checkpoints = m.type == OrbitMissionType.CheckpointScan
            ? FindObjectsByType<MissionCheckpoint>(FindObjectsSortMode.None)
            : new MissionCheckpoint[0];
    }

    void HandleEnded(OrbitMissionData m) { marker.gameObject.SetActive(false); }
    void HandleFailed(OrbitMissionData m, string reason) { marker.gameObject.SetActive(false); }

    void LateUpdate()
    {
        if (manager == null || !manager.IsActive) return;
        if (viewCamera == null) viewCamera = Camera.main;
        if (viewCamera == null || canvasRect == null) return;

        if (!TryGetTarget(manager.ActiveMission, out Vector3 worldPos, out float distance))
        {
            marker.gameObject.SetActive(false);
            return;
        }
        marker.gameObject.SetActive(true);

        Vector3 sp = viewCamera.WorldToScreenPoint(worldPos);
        bool behind = sp.z < 0f;
        if (behind) { sp.x = Screen.width - sp.x; sp.y = Screen.height - sp.y; } // flip so the edge pin points the right way

        float pad = edgePadding;
        bool onScreen = !behind && sp.x > pad && sp.x < Screen.width - pad && sp.y > pad && sp.y < Screen.height - pad;
        Vector2 clamped = new Vector2(Mathf.Clamp(sp.x, pad, Screen.width - pad), Mathf.Clamp(sp.y, pad, Screen.height - pad));

        Camera uiCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, clamped, uiCam, out Vector2 local);
        marker.anchoredPosition = local;

        if (arrow != null)
        {
            arrow.gameObject.SetActive(!onScreen);
            if (!onScreen)
            {
                Vector2 dir = clamped - new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
                arrow.localRotation = Quaternion.Euler(0f, 0f, angle);
            }
        }
        if (distanceText != null) distanceText.text = $"{distance:F0}";
    }

    bool TryGetTarget(OrbitMissionData m, out Vector3 pos, out float distance)
    {
        pos = Vector3.zero;
        distance = 0f;

        if (m.type == OrbitMissionType.FlyToBody)
        {
            if (flyToBody == null || flyToBody.TargetBody == null || flyToBody.DistanceToTarget < 0f) return false;
            pos = flyToBody.TargetBody.position;
            distance = flyToBody.DistanceToTarget;
            return true;
        }

        if (m.type == OrbitMissionType.CheckpointScan)
        {
            if (ship == null)
            {
                var runner = FindFirstObjectByType<ShipBlockRunner>();
                if (runner != null) ship = runner.GetComponent<Rigidbody>();
                if (ship == null) return false;
            }
            MissionCheckpoint best = null;
            float bestDist = float.MaxValue;
            foreach (var c in checkpoints)
            {
                if (c == null || c.Scanned) continue;
                float d = Vector3.Distance(ship.position, c.transform.position);
                if (d < bestDist) { bestDist = d; best = c; }
            }
            if (best == null) return false;
            pos = best.transform.position;
            distance = bestDist;
            return true;
        }

        return false; // ReachOrbit: no world target
    }
}
