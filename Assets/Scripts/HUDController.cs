using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Text))]
public class HUDController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Image healthBarFill;
    [SerializeField] private Text speedText;
    [SerializeField] private Image crosshair;

    [Header("Settings")]
    [SerializeField] private Color lowHealthColor = Color.red;
    [SerializeField] private Color highHealthColor = Color.green;

    private SpaceShipController shipController;
    private Text speedLabel;

    private void Awake()
    {
        speedLabel = GetComponent<Text>();
        shipController = FindObjectOfType<SpaceShipController>();

        if (healthBarFill != null)
            healthBarFill.color = highHealthColor;

        UpdateSpeedDisplay();
    }

    private void Update()
    {
        if (shipController != null)
        {
            UpdateSpeedDisplay();

            // Update health bar if we have a reference
            if (healthBarFill != null && shipController != null)
            {
                // Example: map speed to health (0-1 range)
                float healthPercent = 1f - Mathf.Clamp01(shipController.GetSpeed() / 60f);
                healthBarFill.fillAmount = healthPercent;

                // Color lerp
                healthBarFill.color = Color.Lerp(lowHealthColor, highHealthColor, healthPercent);
            }
        }

        // Simple crosshair pulse for visual feedback
        if (crosshair != null)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 3f);
            crosshair.transform.localScale = Vector3.one * pulse;
        }
    }

    private void UpdateSpeedDisplay()
    {
        if (speedLabel != null && shipController != null)
        {
            float speed = shipController.GetSpeed();
            speedLabel.text = $"Speed: {speed:0} km/h";
        }
    }

    // Public method for other scripts to update health
    public void SetHealth(float percent)
    {
        if (healthBarFill != null)
        {
            healthBarFill.fillAmount = Mathf.Clamp01(percent);
            healthBarFill.color = Color.Lerp(lowHealthColor, highHealthColor, percent);
        }
    }
}