#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// One-shot generator for the stylized main-menu background (palette: space #0B1026,
/// cyan #2EC4F1, soft violet, orange accent). Menu: Tools/Space Game/Generate Menu Background.
/// </summary>
public static class MenuBackgroundGenerator
{
    const string OutPath = "Assets/UI/images/main menu/MenuBackground_Stylized.png";

    [MenuItem("Tools/Space Game/Generate Menu Background")]
    public static void Generate()
    {
        const int W = 1920, H = 1080;
        var px = new Color[W * H];
        Color top = new Color(0.043f, 0.063f, 0.149f);      // #0B1026
        Color bottom = new Color(0.020f, 0.030f, 0.085f);
        Color cyan = new Color(0.18f, 0.77f, 0.95f);         // #2EC4F1
        Color violet = new Color(0.33f, 0.20f, 0.62f);
        Color orange = new Color(1f, 0.62f, 0.11f);          // #FF9F1C

        var rng = new System.Random(7);
        float ox = (float)rng.NextDouble() * 100f, oy = (float)rng.NextDouble() * 100f;

        for (int y = 0; y < H; y++)
        {
            for (int x = 0; x < W; x++)
            {
                float u = x / (float)W, v = y / (float)H;
                Color c = Color.Lerp(bottom, top, v);

                // soft diagonal nebula band, quantized slightly for a painted look
                float band = 1f - Mathf.Abs((v - (0.25f + 0.45f * u)) * 2.4f);
                band = Mathf.Clamp01(band);
                float n = Mathf.PerlinNoise(ox + u * 3.2f, oy + v * 3.2f) * 0.65f + Mathf.PerlinNoise(ox + u * 8f, oy + v * 8f) * 0.35f;
                float neb = band * band * Mathf.SmoothStep(0.25f, 0.85f, n);
                c = Color.Lerp(c, violet, neb * 0.55f);
                c = Color.Lerp(c, cyan, neb * neb * 0.35f);

                // cyan glow behind the right side (where the planet sits), faint orange glow lower-left
                float dr = Vector2.Distance(new Vector2(u * 1.78f, v), new Vector2(1.34f, 0.46f));
                c += cyan * Mathf.Exp(-dr * dr * 14f) * 0.16f;
                float dl = Vector2.Distance(new Vector2(u * 1.78f, v), new Vector2(0.15f, 0.05f));
                c += orange * Mathf.Exp(-dl * dl * 10f) * 0.05f;

                // vignette
                float vx = u - 0.5f, vy = v - 0.5f;
                c *= 1f - Mathf.Clamp01((vx * vx + vy * vy) * 1.1f);

                c.a = 1f;
                px[y * W + x] = c;
            }
        }

        // clean stylized stars: small soft dots, a few larger with a cyan/white tint
        for (int i = 0; i < 520; i++)
        {
            int sx = rng.Next(W), sy = rng.Next(H);
            float big = rng.NextDouble() < 0.07 ? 2.6f : (rng.NextDouble() < 0.3 ? 1.6f : 1.0f);
            float bright = 0.45f + (float)rng.NextDouble() * 0.55f;
            Color tint = rng.NextDouble() < 0.3 ? cyan : Color.white;
            int r = Mathf.CeilToInt(big * 2.2f);
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    int xx = sx + dx, yy = sy + dy;
                    if (xx < 0 || yy < 0 || xx >= W || yy >= H) continue;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d / (big * 1.6f)) * bright;
                    var p = px[yy * W + xx];
                    px[yy * W + xx] = new Color(Mathf.Min(1f, p.r + tint.r * a), Mathf.Min(1f, p.g + tint.g * a), Mathf.Min(1f, p.b + tint.b * a), 1f);
                }
        }

        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(OutPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(OutPath);

        var ti = (TextureImporter)AssetImporter.GetAtPath(OutPath);
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.mipmapEnabled = false;
        ti.maxTextureSize = 2048;
        ti.SaveAndReimport();
        Debug.Log("Menu background generated: " + OutPath);
    }
}
#endif
