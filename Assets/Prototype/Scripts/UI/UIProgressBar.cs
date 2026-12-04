using UnityEngine;
using UnityEngine.UI;

namespace SpaceGame.Prototype.UI
{
    // Reusable progress bar for the core-loop UI (fuel, mission progress, XP).
    // Fill is a 9-sliced Image resized through its anchors, so the rounded
    // corners never stretch. Value is 0..1.
    [ExecuteAlways]
    public class UIProgressBar : MonoBehaviour
    {
        [SerializeField] private RectTransform fill;
        [SerializeField] private Image fillImage;
        [SerializeField, Range(0f, 1f)] private float value = 0.5f;
        [SerializeField] private float inset = 3f; // keeps the fill inside the track border

        public float Value
        {
            get => value;
            set
            {
                this.value = Mathf.Clamp01(value);
                Apply();
            }
        }

        public void SetColor(Color c)
        {
            if (fillImage != null) fillImage.color = c;
        }

        private void OnEnable() => Apply();
        private void OnValidate() => Apply();

        private void Apply()
        {
            if (fill == null) return;
            fill.anchorMin = new Vector2(0f, 0f);
            fill.anchorMax = new Vector2(Mathf.Clamp01(value), 1f);
            fill.offsetMin = new Vector2(inset, inset);
            fill.offsetMax = new Vector2(-inset, -inset);
        }
    }
}
