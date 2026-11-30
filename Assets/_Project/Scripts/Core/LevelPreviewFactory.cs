using System.Collections.Generic;
using UnityEngine;

namespace EcoGenesis.Core
{
    /// <summary>
    /// Carga y cachea las vistas previas de cada nivel para la pantalla de selección de nivel.
    /// Incluye fallback directo en Editor y una ilustración procedural por código si falta el PNG.
    /// </summary>
    public static class LevelPreviewFactory
    {
        private static readonly Dictionary<int, Texture2D> Cache = new Dictionary<int, Texture2D>();
        private static readonly HashSet<int> ResourceBackedIndices = new HashSet<int>();

        public static void ClearCache()
        {
            foreach (KeyValuePair<int, Texture2D> kv in Cache)
            {
                if (!ResourceBackedIndices.Contains(kv.Key) && kv.Value != null)
                {
                    if (Application.isPlaying) Object.Destroy(kv.Value);
                    else Object.DestroyImmediate(kv.Value);
                }
            }
            Cache.Clear();
            ResourceBackedIndices.Clear();
        }

        public static Texture2D GetTexture(int levelIndex)
        {
            if (Cache.TryGetValue(levelIndex, out Texture2D cached) && cached != null)
                return cached;

            Texture2D res = Resources.Load<Texture2D>("LevelPreviews/preview_" + levelIndex);
            if (res != null)
            {
                ResourceBackedIndices.Add(levelIndex);
                Cache[levelIndex] = res;
                return res;
            }

#if UNITY_EDITOR
            string filePath = System.IO.Path.Combine(Application.dataPath, "_Project/Resources/LevelPreviews/preview_" + levelIndex + ".png");
            if (System.IO.File.Exists(filePath))
            {
                byte[] bytes = System.IO.File.ReadAllBytes(filePath);
                var fileTex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                {
                    name = "PreviewFile_" + levelIndex,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                if (ImageConversion.LoadImage(fileTex, bytes, true))
                {
                    ResourceBackedIndices.Remove(levelIndex);
                    Cache[levelIndex] = fileTex;
                    return fileTex;
                }
                if (Application.isPlaying) Object.Destroy(fileTex);
                else Object.DestroyImmediate(fileTex);
            }
#endif

            Texture2D fallback = BuildFallbackPreview(levelIndex);
            ResourceBackedIndices.Remove(levelIndex);
            Cache[levelIndex] = fallback;
            return fallback;
        }

        public static Rect ComputeCoverUvRect(Texture tex, float targetWidth, float targetHeight)
        {
            if (tex == null || tex.height <= 0 || targetHeight <= 0f)
                return new Rect(0f, 0f, 1f, 1f);

            float texAspect = (float)tex.width / tex.height;
            float rectAspect = targetWidth / targetHeight;
            if (texAspect <= 0.001f || rectAspect <= 0.001f)
                return new Rect(0f, 0f, 1f, 1f);

            if (texAspect > rectAspect)
            {
                float w = rectAspect / texAspect;
                return new Rect((1f - w) * 0.5f, 0f, w, 1f);
            }

            float h = texAspect / rectAspect;
            return new Rect(0f, (1f - h) * 0.5f, 1f, h);
        }

        private static Texture2D BuildFallbackPreview(int levelIndex)
        {
            const int w = 256;
            const int h = 160;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "PreviewFallback_" + levelIndex,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color[] pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                for (int x = 0; x < w; x++)
                {
                    float nx = (float)x / (w - 1);
                    pixels[y * w + x] = SampleFallbackScene(levelIndex, nx, ny);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static Color SampleFallbackScene(int levelIndex, float x, float y)
        {
            // Cielo cálido de día con degradado suave y nubes simples
            Color skyTop = levelIndex == 2 ? UiKit.Hex("#4A90D9") : UiKit.Hex("#3E98E8");
            Color skyBot = levelIndex == 2 ? UiKit.Hex("#BFE3FF") : UiKit.Hex("#A8E1FA");
            Color col = Color.Lerp(skyBot, skyTop, Mathf.Clamp01((y - 0.35f) / 0.65f));

            if (DistEllipse(x - 0.22f, y - 0.84f, 0.10f, 0.045f) < 1f ||
                DistEllipse(x - 0.78f, y - 0.80f, 0.12f, 0.05f) < 1f)
            {
                col = Color.Lerp(col, Color.white, 0.88f);
            }

            // Cordillera andina de fondo
            float ridge = 0.52f
                + 0.14f * Mathf.Max(0f, 1f - Mathf.Abs(x - 0.25f) * 3.8f)
                + 0.17f * Mathf.Max(0f, 1f - Mathf.Abs(x - 0.72f) * 3.4f)
                + 0.06f * Mathf.Sin(x * 11f);
            if (y < ridge)
            {
                col = y > ridge - 0.055f ? UiKit.Hex("#F3F6F9") : UiKit.Hex("#678B63");
            }

            switch (levelIndex)
            {
                case 1:
                    return SampleRiverFallback(x, y, col);
                case 2:
                    return SampleMarketFallback(x, y, col);
                case 3:
                    return SampleRecParkFallback(x, y, col);
                default:
                    return SampleCentralParkFallback(x, y, col);
            }
        }

        private static Color SampleCentralParkFallback(float x, float y, Color col)
        {
            if (y < 0.52f && y > 0.40f)
            {
                float bx = (x * 7f) % 1f;
                if (bx > 0.12f && bx < 0.86f)
                    col = ((int)(x * 7f) % 2 == 0) ? UiKit.Hex("#D9CDB8") : UiKit.Hex("#B9CEE0");
            }
            if (y < 0.42f)
            {
                col = UiKit.Hex("#6CC264");
                if (Mathf.Abs(x - 0.5f) < 0.08f + (0.42f - y) * 0.26f)
                    col = UiKit.Hex("#E3D3AE");
                if (DistEllipse(x - 0.50f, y - 0.26f, 0.11f, 0.075f) < 1f)
                    col = UiKit.Hex("#66B9F2");
                if (DistEllipse(x - 0.50f, y - 0.31f, 0.04f, 0.07f) < 1f)
                    col = UiKit.Hex("#D6EEF9");
            }
            col = DrawSimpleTree(x, y, col, 0.16f, 0.34f, UiKit.Hex("#4A9D48"));
            col = DrawSimpleTree(x, y, col, 0.84f, 0.36f, UiKit.Hex("#3E8E43"));
            return col;
        }

        private static Color SampleRiverFallback(float x, float y, Color col)
        {
            if (y < 0.44f)
            {
                col = UiKit.Hex("#68BA5F");
                float riverCenter = 0.50f + 0.16f * Mathf.Sin(y * 9f);
                if (Mathf.Abs(x - riverCenter) < 0.14f - y * 0.10f)
                    col = UiKit.Hex("#34A6DE");
                if (y > 0.19f && y < 0.25f && Mathf.Abs(x - riverCenter) < 0.17f)
                    col = UiKit.Hex("#9B6E43");
            }
            col = DrawSimpleTree(x, y, col, 0.14f, 0.35f, UiKit.Hex("#3E8E43"));
            col = DrawSimpleTree(x, y, col, 0.86f, 0.34f, UiKit.Hex("#50A864"));
            return col;
        }

        private static Color SampleMarketFallback(float x, float y, Color col)
        {
            // Iglesia central al fondo
            if (x > 0.38f && x < 0.62f && y >= 0.42f && y < 0.72f)
                col = UiKit.Hex("#EFE3CC");
            if (x > 0.40f && x < 0.46f && y >= 0.42f && y < 0.80f)
                col = y > 0.72f ? UiKit.Hex("#4B7DA6") : UiKit.Hex("#F2E8D5");
            if (x > 0.54f && x < 0.60f && y >= 0.42f && y < 0.80f)
                col = y > 0.72f ? UiKit.Hex("#4B7DA6") : UiKit.Hex("#F2E8D5");

            if (y < 0.42f)
            {
                col = UiKit.Hex("#CBBFA8");
                if (DistEllipse(x - 0.50f, y - 0.20f, 0.12f, 0.075f) < 1f)
                    col = UiKit.Hex("#5AB3EA");
            }
            // Toldos rayados verde/blanco a izquierda y derecha
            if (y > 0.26f && y < 0.37f && ((x > 0.08f && x < 0.32f) || (x > 0.68f && x < 0.92f)))
            {
                col = ((int)(x * 40f) % 2 == 0) ? UiKit.Hex("#20944F") : Color.white;
            }
            return col;
        }

        private static Color SampleRecParkFallback(float x, float y, Color col)
        {
            if (y < 0.46f)
            {
                col = UiKit.Hex("#6AC465");
                // Piscina turquesa derecha arriba
                if (DistEllipse(x - 0.76f, y - 0.34f, 0.13f, 0.07f) < 1f)
                    col = UiKit.Hex("#38BCE6");
                // Cancha deportiva derecha abajo
                if (x > 0.62f && x < 0.91f && y > 0.05f && y < 0.23f)
                    col = UiKit.Hex("#3F994D");
                // Rotonda central
                float d = DistEllipse(x - 0.44f, y - 0.24f, 0.16f, 0.12f);
                if (d < 1.15f && d > 0.72f)
                    col = UiKit.Hex("#D8D1C1");
            }
            col = DrawSimpleTree(x, y, col, 0.15f, 0.36f, UiKit.Hex("#469D49"));
            col = DrawSimpleTree(x, y, col, 0.25f, 0.18f, UiKit.Hex("#F29F38"));
            return col;
        }

        private static Color DrawSimpleTree(float x, float y, Color col, float tx, float ty, Color leaf)
        {
            if (Mathf.Abs(x - tx) < 0.015f && y > ty - 0.10f && y < ty)
                return UiKit.Hex("#7A5234");
            if (DistEllipse(x - tx, y - (ty + 0.06f), 0.06f, 0.09f) < 1f)
                return leaf;
            return col;
        }

        private static float DistEllipse(float dx, float dy, float rx, float ry)
        {
            float nx = dx / rx;
            float ny = dy / ry;
            return nx * nx + ny * ny;
        }
    }
}
