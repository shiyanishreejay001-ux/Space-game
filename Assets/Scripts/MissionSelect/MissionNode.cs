using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public enum MissionNodeState { Locked, Available, Completed }

// One planet/station on an orbit ring. Moves itself around the map centre in code (no animation clips).
// UI Image only. All visual references are optional so the node works before the art is wired.
public class MissionNode : MonoBehaviour, IPointerClickHandler
{
    [Header("Visuals (all optional)")]
    [SerializeField] private Image body;
    [SerializeField] private Image glow;
    [SerializeField] private Image lockIcon;
    [SerializeField] private Image completedBadge;
    [SerializeField] private RectTransform beacon;      // pulsing NEW ring
    [SerializeField] private Image selectionRing;

    [Header("Orbit")]
    public float orbitRadius = 300f;
    public float angleDeg;
    public float degreesPerSecond = 6f;
    [Range(0.4f, 1f)] public float verticalSquash = 0.55f;

    [Header("Colours (Main Menu palette)")]
    [SerializeField] private Color availableTint = new Color(0.18f, 0.77f, 0.945f, 1f);   // #2EC4F1
    [SerializeField] private Color completedTint = new Color(0.29f, 0.87f, 0.50f, 1f);    // #4ADE80
    [SerializeField] private Color lockedTint = new Color(0.30f, 0.33f, 0.45f, 1f);

    public OrbitMissionData Mission { get; private set; }
    public int Index { get; private set; }
    public MissionNodeState State { get; private set; }
    public bool IsRecommended { get; private set; }

    public event Action<MissionNode> Clicked;

    private bool selected;
    private float phase;

    public void Setup(OrbitMissionData mission, int index, MissionNodeState state, bool recommended,
                      float radius, float startAngle, float speed, Sprite bodySprite)
    {
        Mission = mission;
        Index = index;
        State = state;
        IsRecommended = recommended && state == MissionNodeState.Available;
        orbitRadius = radius;
        angleDeg = startAngle;
        degreesPerSecond = speed;
        phase = index * 0.7f;

        if (body != null)
        {
            if (bodySprite != null) body.sprite = bodySprite;
            else if (mission != null && mission.icon != null) body.sprite = mission.icon;
            body.color = state == MissionNodeState.Locked ? lockedTint : Color.white;
        }
        if (lockIcon != null) lockIcon.gameObject.SetActive(state == MissionNodeState.Locked);
        if (completedBadge != null) completedBadge.gameObject.SetActive(state == MissionNodeState.Completed);
        if (glow != null)
        {
            glow.gameObject.SetActive(state != MissionNodeState.Locked);
            glow.color = state == MissionNodeState.Completed ? completedTint : availableTint;
        }
        if (beacon != null) beacon.gameObject.SetActive(IsRecommended);
        SetSelected(false);
        UpdatePosition();
    }

    public void SetSelected(bool value)
    {
        selected = value;
        if (selectionRing != null) selectionRing.gameObject.SetActive(value);
    }

    void Update()
    {
        // Orbit uses unscaled time so the map keeps moving during transitions.
        angleDeg += degreesPerSecond * Time.unscaledDeltaTime;
        UpdatePosition();

        float t = Time.unscaledTime + phase;
        if (glow != null && glow.gameObject.activeSelf)
        {
            float pulse = State == MissionNodeState.Available ? 0.55f + 0.35f * Mathf.Sin(t * 2.4f) : 0.7f;
            Color c = glow.color; c.a = pulse; glow.color = c;
        }
        if (beacon != null && beacon.gameObject.activeSelf)
        {
            float s = 1f + 0.18f * Mathf.Sin(t * 4f);
            beacon.localScale = new Vector3(s, s, 1f);
        }
        if (selected && selectionRing != null)
            selectionRing.rectTransform.localRotation = Quaternion.Euler(0, 0, -t * 40f);
    }

    private void UpdatePosition()
    {
        float r = angleDeg * Mathf.Deg2Rad;
        ((RectTransform)transform).anchoredPosition =
            new Vector2(Mathf.Cos(r) * orbitRadius, Mathf.Sin(r) * orbitRadius * verticalSquash);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        Clicked?.Invoke(this);
    }
}
