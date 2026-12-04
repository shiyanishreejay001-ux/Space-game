using UnityEngine;

/// <summary>
/// Tiny procedural sprite helpers for the Orbit Menu (soft glow dot + thin glowing elliptical orbit line).
/// Generated at runtime so the menu needs no extra art files and always matches the accent colour.
/// </summary>
public static class OrbitSprites
{
    /// <summary>Soft white radial glow with a bright core. Tint it with Image.color.</summary>
    public static Sprite Glow(int size = 64)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "OrbitGlow",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var px = new Color32[size * size];
        float c = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - c) / c;
                float dy = (y - c) / c;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = r >= 1f ? 0f : Mathf.Pow(1f - r, 2.2f);
                a = Mathf.Clamp01(a + Mathf.Exp(-r * r * 40f));
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }

        tex.SetPixels32(px);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    /// <summary>
    /// Thin dashed ellipse with a soft outer glow. Texture size is (2*rx + 2*pad) x (2*ry + 2*pad)
    /// so one texel equals one canvas unit when the Image uses the sprite's native size.
    /// </summary>
    public static Sprite Ring(float rx, float ry, int pad = 30)
    {
        int w = Mathf.CeilToInt(rx * 2f) + pad * 2;
        int h = Mathf.CeilToInt(ry * 2f) + pad * 2;

        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            name = "OrbitRing",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var px = new Color32[w * h];
        float cx = w * 0.5f;
        float cy = h * 0.5f;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float dx = x + 0.5f - cx;
                float dy = y + 0.5f - cy;
                float nx = dx / rx;
                float ny = dy / ry;
                float d = Mathf.Sqrt(nx * nx + ny * ny);

                float a = 0f;
                if (d > 1e-4f)
                {
                    float gx = dx / (rx * rx);
                    float gy = dy / (ry * ry);
                    float gl = Mathf.Sqrt(gx * gx + gy * gy) / d;
                    float distPx = gl > 1e-6f ? (d - 1f) / gl : 999f;

                    if (Mathf.Abs(distPx) < 40f)
                    {
                        float core = Mathf.Exp(-(distPx * distPx) / (2f * 1.3f * 1.3f));
                        float glow = 0.22f * Mathf.Exp(-(distPx * distPx) / (2f * 9f * 9f));
                        float ang = Mathf.Atan2(ny, nx);
                        float dash = 0.45f + 0.55f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Sin(ang * 72f) * 2f + 0.5f));
                        a = Mathf.Clamp01(core * dash + glow);
                    }
                }

                px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }

        tex.SetPixels32(px);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
    }
}
