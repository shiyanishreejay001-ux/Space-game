using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

// Press-and-hold launch button. A radial ring fills over holdDuration with a 3-2-1 countdown and the
// rocket icon shakes harder as it charges. Releasing (or sliding off) early cancels. All motion is code.
// UI Image + TextMeshPro only. Sprites for the 4 states are optional; colours are used until the art is wired.
public class HoldToLaunchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    [Header("Visuals")]
    [SerializeField] private Image baseImage;        // the clickable base (this object's Image)
    [SerializeField] private Image fillRing;         // Image.Type.Filled / Radial360
    [SerializeField] private Image rocketIcon;
    [SerializeField] private TMP_Text countdownText;
    [SerializeField] private TMP_Text labelText;

    [Header("State sprites (optional)")]
    [SerializeField] private Sprite normalSprite;
    [SerializeField] private Sprite pressedSprite;
    [SerializeField] private Sprite holdingSprite;
    [SerializeField] private Sprite disabledSprite;

    [Header("State colours")]
    [SerializeField] private Color normalColor = new Color(0.15f, 0.24f, 0.40f, 1f);
    [SerializeField] private Color holdingColor = new Color(0.20f, 0.36f, 0.58f, 1f);
    [SerializeField] private Color disabledColor = new Color(0.12f, 0.14f, 0.20f, 0.8f);

    [Header("Hold")]
    public float holdDuration = 3f;
    public float maxShake = 8f;

    public event Action HoldStarted;
    public event Action HoldCancelled;
    public event Action HoldCompleted;
    public event Action<float, int> HoldProgress;     // progress 0..1, countdown number

    public bool IsHolding { get; private set; }
    public bool Interactable { get { return interactable; } }

    private bool interactable = true;
    private bool completed;
    private Vector2 rocketRest;
    private bool restCaptured;
    private Coroutine holdRoutine;
    private Coroutine resetRoutine;

    void Awake()
    {
        CaptureRest();
        ApplyVisual(false);
        if (fillRing != null) fillRing.fillAmount = 0f;
        if (countdownText != null) countdownText.text = string.Empty;
    }

    private void CaptureRest()
    {
        if (restCaptured || rocketIcon == null) return;
        rocketRest = rocketIcon.rectTransform.anchoredPosition;
        restCaptured = true;
    }

    public void SetInteractable(bool value, string label)
    {
        interactable = value;
        if (labelText != null) labelText.text = label;
        if (!value) CancelHold();
        ApplyVisual(false);
    }

    /// <summary>Clears the "completed" latch so the button can be used again.</summary>
    public void ResetState()
    {
        CancelHold();
        completed = false;
        ApplyVisual(false);
    }

    public void CancelHold()
    {
        if (!IsHolding) return;
        IsHolding = false;
        if (holdRoutine != null) { StopCoroutine(holdRoutine); holdRoutine = null; }
        StartReset();
        ApplyVisual(false);
        if (HoldCancelled != null) HoldCancelled();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (!interactable || completed || IsHolding) return;
        CaptureRest();
        if (resetRoutine != null) { StopCoroutine(resetRoutine); resetRoutine = null; }
        IsHolding = true;
        ApplyVisual(true);
        if (HoldStarted != null) HoldStarted();
        holdRoutine = StartCoroutine(HoldRoutine());
    }

    public void OnPointerUp(PointerEventData eventData) { CancelHold(); }
    public void OnPointerExit(PointerEventData eventData) { CancelHold(); }

    private IEnumerator HoldRoutine()
    {
        float t = 0f;
        while (t < holdDuration)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / holdDuration);
            int count = Mathf.Max(1, Mathf.CeilToInt(holdDuration - t));

            if (fillRing != null) fillRing.fillAmount = p;
            if (countdownText != null) countdownText.text = count.ToString();
            if (rocketIcon != null)
            {
                float amp = maxShake * p;
                rocketIcon.rectTransform.anchoredPosition = rocketRest + UnityEngine.Random.insideUnitCircle * amp;
                rocketIcon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(-1f, 1f) * 7f * p);
            }
            if (HoldProgress != null) HoldProgress(p, count);
            yield return null;
        }

        IsHolding = false;
        completed = true;
        holdRoutine = null;
        if (fillRing != null) fillRing.fillAmount = 1f;
        if (countdownText != null) countdownText.text = string.Empty;
        if (rocketIcon != null)
        {
            rocketIcon.rectTransform.anchoredPosition = rocketRest;
            rocketIcon.rectTransform.localRotation = Quaternion.identity;
        }
        if (HoldCompleted != null) HoldCompleted();
    }

    private void StartReset()
    {
        if (!isActiveAndEnabled) { InstantReset(); return; }
        if (resetRoutine != null) StopCoroutine(resetRoutine);
        resetRoutine = StartCoroutine(ResetRoutine());
    }

    private IEnumerator ResetRoutine()
    {
        if (countdownText != null) countdownText.text = string.Empty;
        float start = fillRing != null ? fillRing.fillAmount : 0f;
        float t = 0f;
        const float dur = 0.25f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / dur);
            if (fillRing != null) fillRing.fillAmount = Mathf.Lerp(start, 0f, k);
            if (rocketIcon != null)
            {
                rocketIcon.rectTransform.anchoredPosition = Vector2.Lerp(rocketIcon.rectTransform.anchoredPosition, rocketRest, k);
                rocketIcon.rectTransform.localRotation = Quaternion.Slerp(rocketIcon.rectTransform.localRotation, Quaternion.identity, k);
            }
            yield return null;
        }
        InstantReset();
        resetRoutine = null;
    }

    private void InstantReset()
    {
        if (fillRing != null) fillRing.fillAmount = 0f;
        if (countdownText != null) countdownText.text = string.Empty;
        if (rocketIcon != null)
        {
            rocketIcon.rectTransform.anchoredPosition = rocketRest;
            rocketIcon.rectTransform.localRotation = Quaternion.identity;
        }
    }

    private void ApplyVisual(bool pressed)
    {
        if (baseImage == null) return;
        Sprite s; Color c;
        if (!interactable) { s = disabledSprite; c = disabledColor; }
        else if (pressed) { s = holdingSprite != null ? holdingSprite : pressedSprite; c = holdingColor; }
        else { s = normalSprite; c = normalColor; }
        if (s != null) baseImage.sprite = s;
        baseImage.color = c;
        if (rocketIcon != null)
        {
            var rc = rocketIcon.color; rc.a = interactable ? 1f : 0.35f; rocketIcon.color = rc;
        }
    }

    void OnDisable()
    {
        IsHolding = false;
        holdRoutine = null;
        resetRoutine = null;
        if (restCaptured) InstantReset();
    }
}
