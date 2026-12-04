using UnityEngine;
using UnityEngine.UI;

// Code-only parallax starfield for the Mission Select canvas. Builds small UI Images at Start,
// drifts them slowly, and shifts each layer by Pan * panFactor so far stars move less than near ones.
// No sprite sheets, no particle system, UI Image only.
public class StarfieldParallax : MonoBehaviour
{
    [System.Serializable]
    public class Layer
    {
        public RectTransform root;
        [Min(0)] public int count = 60;
        public Vector2 sizeRange = new Vector2(2f, 4f);
        [Range(0f, 1f)] public float panFactor = 0.1f;
        public float driftSpeed = 4f;
        [Range(0f, 1f)] public float maxAlpha = 0.8f;
        public Sprite starSprite;   // optional: uses the default white square when empty
        public Color tint = new Color(0.96f, 0.97f, 1f, 1f);  // #F5F7FF
    }

    [SerializeField] private Layer[] layers;
    [SerializeField] private Vector2 area = new Vector2(2400f, 1400f);
    [SerializeField] private int seed = 7;

    /// <summary>Set by the map controller while the player drags.</summary>
    public Vector2 Pan { get; set; }

    private Image[][] stars;
    private float[][] phases;

    void Start()
    {
        if (layers == null) return;
        var rng = new System.Random(seed);
        stars = new Image[layers.Length][];
        phases = new float[layers.Length][];

        for (int l = 0; l < layers.Length; l++)
        {
            var layer = layers[l];
            if (layer.root == null) { stars[l] = new Image[0]; phases[l] = new float[0]; continue; }
            stars[l] = new Image[layer.count];
            phases[l] = new float[layer.count];

            for (int i = 0; i < layer.count; i++)
            {
                var go = new GameObject("Star", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(layer.root, false);
                var rt = (RectTransform)go.transform;
                float s = Mathf.Lerp(layer.sizeRange.x, layer.sizeRange.y, (float)rng.NextDouble());
                rt.sizeDelta = new Vector2(s, s);
                rt.anchoredPosition = new Vector2(((float)rng.NextDouble() - 0.5f) * area.x,
                                                  ((float)rng.NextDouble() - 0.5f) * area.y);
                var img = go.GetComponent<Image>();
                img.sprite = layer.starSprite;
                img.color = layer.tint;
                img.raycastTarget = false;
                stars[l][i] = img;
                phases[l][i] = (float)rng.NextDouble() * 6.28f;
            }
        }
    }

    void Update()
    {
        if (stars == null) return;
        float t = Time.unscaledTime;
        for (int l = 0; l < layers.Length; l++)
        {
            var layer = layers[l];
            if (layer.root == null) continue;

            layer.root.anchoredPosition = Pan * layer.panFactor;

            for (int i = 0; i < stars[l].Length; i++)
            {
                var rt = (RectTransform)stars[l][i].transform;
                Vector2 p = rt.anchoredPosition;
                p.x -= layer.driftSpeed * Time.unscaledDeltaTime;
                if (p.x < -area.x * 0.5f) p.x += area.x;
                rt.anchoredPosition = p;

                var c = stars[l][i].color;
                c.a = layer.maxAlpha * (0.55f + 0.45f * Mathf.Sin(t * 1.3f + phases[l][i]));
                stars[l][i].color = c;
            }
        }
    }
}
