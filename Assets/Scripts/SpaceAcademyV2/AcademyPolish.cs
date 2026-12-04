using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace SpaceAcademyV2
{
    // Keeps the 1920x1080 layout fully visible on any aspect ratio (never cropped).
    [RequireComponent(typeof(CanvasScaler))]
    public class AcademyScalerFit : MonoBehaviour
    {
        CanvasScaler scaler; int w, h;
        void OnEnable() { scaler = GetComponent<CanvasScaler>(); Apply(); }
        void Update() { if (Screen.width != w || Screen.height != h) Apply(); }
        void Apply()
        {
            w = Screen.width; h = Screen.height;
            if (scaler == null || h <= 0) return;
            float aspect = (float)w / h;
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = aspect < 1920f / 1080f ? 0f : 1f;
        }
    }

}
