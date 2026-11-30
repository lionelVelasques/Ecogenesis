using System.Collections.Generic;
using UnityEngine;

namespace EcoGenesis.Core
{
    /// <summary>
    /// Genera y cachea iconos ilustrados 128x128 con contorno nítido para las 5 categorías de residuos.
    /// Se usan tanto en las ranuras de la mochila del HUD como en las placas frontales y traseras de los tachos.
    /// </summary>
    public static class WasteIconFactory
    {
        private const int Size = 128;
        private static readonly float AA = 2.4f / Size;

        private static readonly Dictionary<WasteType, Texture2D> textures = new Dictionary<WasteType, Texture2D>();
        private static readonly Dictionary<WasteType, Sprite> sprites = new Dictionary<WasteType, Sprite>();
        private static readonly Dictionary<WasteType, Material> materials = new Dictionary<WasteType, Material>();

        public static Texture2D GetTexture(WasteType type)
        {
            if (textures.TryGetValue(type, out Texture2D cached) && cached != null) return cached;
            Texture2D tex = BuildTexture(type);
            textures[type] = tex;
            return tex;
        }

        public static Sprite GetSprite(WasteType type)
        {
            if (sprites.TryGetValue(type, out Sprite cached) && cached != null) return cached;
            Texture2D tex = GetTexture(type);
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
            sp.name = "Icon_" + type;
            sprites[type] = sp;
            return sp;
        }

        public static Material GetWorldMaterial(WasteType type)
        {
            if (materials.TryGetValue(type, out Material cached) && cached != null) return cached;
            Shader shader = Shader.Find("Sprites/Default");
            var mat = new Material(shader)
            {
                name = "BinIconMat_" + type,
                mainTexture = GetTexture(type),
                color = Color.white
            };
            materials[type] = mat;
            return mat;
        }

        private static Texture2D BuildTexture(WasteType type)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                name = "WasteTex_" + type,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color[] pixels = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                float ny = (y + 0.5f) / Size * 2f - 1f;
                for (int x = 0; x < Size; x++)
                {
                    float nx = (x + 0.5f) / Size * 2f - 1f;
                    Vector2 p = new Vector2(nx, ny);
                    Color c;
                    switch (type)
                    {
                        case WasteType.Plastic: c = SamplePlastic(p); break;
                        case WasteType.Organic: c = SampleOrganic(p); break;
                        case WasteType.Paper: c = SamplePaper(p); break;
                        case WasteType.Glass: c = SampleGlass(p); break;
                        case WasteType.Hazardous: c = SampleHazardous(p); break;
                        default: c = SamplePlastic(p); break;
                    }
                    pixels[y * Size + x] = c;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        // ------------------------------------------------------------------ 1. PLÁSTICO (Botella azul/celeste)

        private static Color SamplePlastic(Vector2 p)
        {
            Color col = Color.clear;
            Color outline = UiKit.Hex("#1B3548");
            Color bodyLight = UiKit.Hex("#BCE8FF");
            Color bodyShade = UiKit.Hex("#7CC4EE");
            Color capBlue = UiKit.Hex("#2B8CE5");
            Color labelBlue = UiKit.Hex("#2E9DF0");

            // Silueta completa de la botella: tapón + cuello + cuerpo con ligera cintura
            float lowerHalfW = 0.34f - 0.035f * Mathf.Exp(-Mathf.Pow((p.y + 0.14f) / 0.16f, 2f));
            if (p.y > 0.24f) lowerHalfW = Mathf.Lerp(0.34f, 0.115f, Mathf.SmoothStep(0.24f, 0.63f, p.y));
            float dBottleBody = SdRoundedBox(p - new Vector2(0f, -0.07f), new Vector2(lowerHalfW, 0.71f), 0.10f);
            float dCap = SdRoundedBox(p - new Vector2(0f, 0.71f), new Vector2(0.145f, 0.095f), 0.035f);
            float dNeckRing = SdRoundedBox(p - new Vector2(0f, 0.61f), new Vector2(0.155f, 0.028f), 0.014f);
            float dSilhouette = Mathf.Min(dBottleBody, Mathf.Min(dCap, dNeckRing));

            // Contorno oscuro
            col = BlendSdf(col, dSilhouette - 0.055f, outline);

            // Cuerpo translúcido celeste con sombreado derecho y brillo izquierdo
            Color bodyFill = p.x > 0.06f ? Color.Lerp(bodyLight, bodyShade, Mathf.Clamp01((p.x - 0.06f) / 0.25f)) : bodyLight;
            col = BlendSdf(col, dBottleBody, bodyFill);

            // Nervaduras horizontales inferiores
            float dRidges = Mathf.Min(
                SdRoundedBox(p - new Vector2(0f, -0.42f), new Vector2(0.26f, 0.018f), 0.008f),
                SdRoundedBox(p - new Vector2(0f, -0.56f), new Vector2(0.26f, 0.018f), 0.008f));
            float maskBody = MaskSdf(dBottleBody);
            col = BlendOver(col, bodyShade, MaskSdf(dRidges) * maskBody * 0.7f);

            // Etiqueta central azul con banda blanca
            float dLabel = SdBox(p - new Vector2(0f, -0.02f), new Vector2(0.36f, 0.17f));
            col = BlendOver(col, labelBlue, MaskSdf(dLabel) * maskBody);
            float dStripe = SdBox(p - new Vector2(0f, 0.01f), new Vector2(0.36f, 0.045f));
            col = BlendOver(col, Color.white, MaskSdf(dStripe) * maskBody * 0.92f);

            // Tapón azul superior
            col = BlendSdf(col, dNeckRing, UiKit.Hex("#5CB3FA"));
            col = BlendSdf(col, dCap, capBlue);

            // Reflejo blanco en el costado izquierdo
            float dHighlight = SdRoundedBox(p - new Vector2(-0.18f, -0.10f), new Vector2(0.036f, 0.42f), 0.018f);
            col = BlendOver(col, Color.white, MaskSdf(dHighlight) * maskBody * 0.72f);

            return col;
        }

        // ------------------------------------------------------------------ 2. ORGÁNICO (Cáscara de plátano)

        private static Color SampleOrganic(Vector2 p)
        {
            Color col = Color.clear;
            Color outline = UiKit.Hex("#3D2512");
            Color stemBrown = UiKit.Hex("#5C3B1E");
            Color fruitCream = UiKit.Hex("#FFF4C2");
            Color peelYellow = UiKit.Hex("#FFD83D");
            Color peelShade = UiKit.Hex("#E5A91A");

            // Tallo superior y corazón abierto
            float dStem = SdSegment(p, new Vector2(0f, 0.46f), new Vector2(0.02f, 0.76f), 0.065f);
            float dCrown = SdRoundedBox(p - new Vector2(0f, 0.30f), new Vector2(0.11f, 0.22f), 0.07f);

            // 3 pétalos curvos de la cáscara
            float dLeftPeel = SdTaperedCurve(p, new Vector2(-0.04f, 0.20f), new Vector2(-0.46f, -0.02f), new Vector2(-0.68f, -0.58f), 0.135f, 0.045f);
            float dRightPeel = SdTaperedCurve(p, new Vector2(0.04f, 0.20f), new Vector2(0.46f, -0.02f), new Vector2(0.68f, -0.58f), 0.135f, 0.045f);
            float dCenterPeel = SdTaperedCurve(p, new Vector2(0f, 0.20f), new Vector2(-0.06f, -0.35f), new Vector2(0.10f, -0.74f), 0.145f, 0.055f);

            float dAll = Mathf.Min(Mathf.Min(dStem, dCrown), Mathf.Min(dCenterPeel, Mathf.Min(dLeftPeel, dRightPeel)));
            col = BlendSdf(col, dAll - 0.055f, outline);

            // Relleno de centro pálido y tallo
            col = BlendSdf(col, dCrown, fruitCream);
            col = BlendSdf(col, dStem, stemBrown);

            // Cáscara izquierda y derecha con doble tono amarillo/dorado
            col = BlendSdf(col, dLeftPeel, p.y < -0.18f ? Color.Lerp(peelYellow, peelShade, 0.35f) : peelYellow);
            col = BlendSdf(col, dRightPeel, p.y < -0.18f ? Color.Lerp(peelYellow, peelShade, 0.45f) : peelYellow);

            // Cáscara central al frente
            float centerShadeT = Mathf.Clamp01((p.x + 0.04f) / 0.18f);
            col = BlendSdf(col, dCenterPeel, Color.Lerp(peelYellow, peelShade, centerShadeT * 0.4f));

            // Línea de detalle interior en la cáscara central
            float dHighlight = SdTaperedCurve(p, new Vector2(-0.03f, 0.08f), new Vector2(-0.07f, -0.28f), new Vector2(0.02f, -0.58f), 0.025f, 0.015f);
            col = BlendOver(col, fruitCream, MaskSdf(dHighlight) * MaskSdf(dCenterPeel) * 0.65f);

            return col;
        }

        // ------------------------------------------------------------------ 3. PAPEL Y CARTÓN (Periódico)

        private static Color SamplePaper(Vector2 p)
        {
            Color col = Color.clear;
            Color outline = UiKit.Hex("#1E2D3D");
            Color backPage = UiKit.Hex("#DDD6C5");
            Color frontPage = UiKit.Hex("#F7F3E8");
            Color navy = UiKit.Hex("#264E78");
            Color photoBlue = UiKit.Hex("#5596D6");
            Color textGray = UiKit.Hex("#5A6572");

            float dBack = SdRoundedBox(Rotate(p - new Vector2(0.14f, 0.02f), -0.10f), new Vector2(0.56f, 0.64f), 0.07f);
            float dFront = SdRoundedBox(p - new Vector2(-0.08f, -0.02f), new Vector2(0.58f, 0.68f), 0.07f);
            float dSilhouette = Mathf.Min(dBack, dFront);

            col = BlendSdf(col, dSilhouette - 0.055f, outline);
            col = BlendSdf(col, dBack, backPage);
            // Sombra sutil en el pliegue entre hoja trasera y portada
            float dFoldShadow = SdBox(p - new Vector2(0.51f, -0.02f), new Vector2(0.03f, 0.62f));
            col = BlendOver(col, outline, MaskSdf(dFoldShadow) * MaskSdf(dBack) * 0.28f);

            // Portada
            col = BlendSdf(col, dFront, frontPage);
            float maskFront = MaskSdf(dFront);

            // Cabecera azul marino con título blanco
            float dHeader = SdRoundedBox(p - new Vector2(-0.08f, 0.45f), new Vector2(0.46f, 0.10f), 0.025f);
            col = BlendOver(col, navy, MaskSdf(dHeader) * maskFront);
            float dTitleBar = SdRoundedBox(p - new Vector2(-0.08f, 0.45f), new Vector2(0.32f, 0.028f), 0.012f);
            col = BlendOver(col, frontPage, MaskSdf(dTitleBar) * maskFront);

            // Cuadro de foto azul cielo a la izquierda
            float dPhoto = SdRoundedBox(p - new Vector2(-0.30f, 0.06f), new Vector2(0.22f, 0.19f), 0.025f);
            col = BlendOver(col, photoBlue, MaskSdf(dPhoto) * maskFront);
            float dPhotoSun = SdCircle(p - new Vector2(-0.20f, 0.14f), 0.05f);
            col = BlendOver(col, Color.white, MaskSdf(dPhotoSun) * MaskSdf(dPhoto) * 0.8f);

            // Líneas de texto a la derecha de la foto
            float[] rightRowsY = { 0.21f, 0.09f, -0.03f };
            for (int i = 0; i < rightRowsY.Length; i++)
            {
                float dLine = SdRoundedBox(p - new Vector2(0.16f, rightRowsY[i]), new Vector2(0.18f, 0.028f), 0.012f);
                col = BlendOver(col, textGray, MaskSdf(dLine) * maskFront);
            }

            // Líneas inferiores completas
            float[] bottomRowsY = { -0.25f, -0.39f, -0.53f };
            for (int i = 0; i < bottomRowsY.Length; i++)
            {
                float w = i == 2 ? 0.34f : 0.45f;
                float cx = i == 2 ? -0.19f : -0.08f;
                float dLine = SdRoundedBox(p - new Vector2(cx, bottomRowsY[i]), new Vector2(w, 0.028f), 0.012f);
                col = BlendOver(col, textGray, MaskSdf(dLine) * maskFront);
            }

            return col;
        }

        // ------------------------------------------------------------------ 4. VIDRIO (Botella esmeralda)

        private static Color SampleGlass(Vector2 p)
        {
            Color col = Color.clear;
            Color outline = UiKit.Hex("#103A1E");
            Color glassDark = UiKit.Hex("#238C47");
            Color glassGlow = UiKit.Hex("#48C76A");
            Color corkGold = UiKit.Hex("#D4A259");
            Color labelCream = UiKit.Hex("#F5ECCE");

            float halfW = 0.29f;
            if (p.y > 0.02f)
            {
                float t = Mathf.SmoothStep(0.02f, 0.36f, p.y);
                halfW = Mathf.Lerp(0.29f, 0.095f, t);
            }
            float dGlassBody = SdRoundedBox(p - new Vector2(0f, -0.05f), new Vector2(halfW, 0.75f), 0.085f);
            float dCork = SdRoundedBox(p - new Vector2(0f, 0.75f), new Vector2(0.092f, 0.095f), 0.025f);
            float dRim = SdRoundedBox(p - new Vector2(0f, 0.67f), new Vector2(0.125f, 0.03f), 0.015f);
            float dSilhouette = Mathf.Min(dGlassBody, Mathf.Min(dCork, dRim));

            col = BlendSdf(col, dSilhouette - 0.055f, outline);

            // Cuerpo verde esmeralda con brillo interior
            float centerGlow = Mathf.Clamp01(1f - Mathf.Abs(p.x + 0.04f) / 0.26f);
            Color glassFill = Color.Lerp(glassDark, glassGlow, centerGlow * 0.65f);
            col = BlendSdf(col, dGlassBody, glassFill);
            float maskBody = MaskSdf(dGlassBody);

            // Etiqueta crema con banda verde oscura
            float dLabel = SdRoundedBox(p - new Vector2(0f, -0.32f), new Vector2(0.21f, 0.20f), 0.02f);
            col = BlendOver(col, labelCream, MaskSdf(dLabel) * maskBody);
            float dBand = SdBox(p - new Vector2(0f, -0.32f), new Vector2(0.21f, 0.045f));
            col = BlendOver(col, outline, MaskSdf(dBand) * maskBody * 0.78f);

            // Corcho / tapa dorada y cuello
            col = BlendSdf(col, dCork, corkGold);
            col = BlendSdf(col, dRim, glassGlow);

            // Reflejo blanco nítido en el costado izquierdo y hombro
            float dSpecular = SdRoundedBox(p - new Vector2(-0.16f, -0.22f), new Vector2(0.032f, 0.28f), 0.016f);
            float dShoulderSpec = SdSegment(p, new Vector2(-0.16f, 0.09f), new Vector2(-0.055f, 0.34f), 0.024f);
            col = BlendOver(col, Color.white, Mathf.Max(MaskSdf(dSpecular), MaskSdf(dShoulderSpec)) * maskBody * 0.80f);

            return col;
        }

        // ------------------------------------------------------------------ 5. PELIGROSO (Pila con rayo)

        private static Color SampleHazardous(Vector2 p)
        {
            Color col = Color.clear;
            Color outline = UiKit.Hex("#181A1F");
            Color terminalMetal = UiKit.Hex("#CBD4DC");
            Color topRed = UiKit.Hex("#E03B2F");
            Color darkBody = UiKit.Hex("#2D333B");
            Color darkHighlight = UiKit.Hex("#525C68");
            Color boltYellow = UiKit.Hex("#FFD43B");

            float dMain = SdRoundedBox(p - new Vector2(0f, -0.06f), new Vector2(0.38f, 0.70f), 0.075f);
            float dNub = SdRoundedBox(p - new Vector2(0f, 0.71f), new Vector2(0.145f, 0.09f), 0.03f);
            float dSilhouette = Mathf.Min(dMain, dNub);

            col = BlendSdf(col, dSilhouette - 0.055f, outline);
            col = BlendSdf(col, dNub, terminalMetal);
            col = BlendSdf(col, dMain, darkBody);

            float maskMain = MaskSdf(dMain);

            // Brillo lateral izquierdo en la parte oscura
            float dSideShine = SdRoundedBox(p - new Vector2(-0.22f, -0.28f), new Vector2(0.05f, 0.42f), 0.02f);
            col = BlendOver(col, darkHighlight, MaskSdf(dSideShine) * maskMain * 0.75f);

            // Franja roja superior (polo positivo) + signo '+' blanco
            float dRedBand = SdBox(p - new Vector2(0f, 0.44f), new Vector2(0.42f, 0.24f));
            col = BlendOver(col, topRed, MaskSdf(dRedBand) * maskMain);
            float dPlusH = SdRoundedBox(p - new Vector2(0f, 0.43f), new Vector2(0.11f, 0.028f), 0.01f);
            float dPlusV = SdRoundedBox(p - new Vector2(0f, 0.43f), new Vector2(0.028f, 0.11f), 0.01f);
            col = BlendOver(col, Color.white, MaskSdf(Mathf.Min(dPlusH, dPlusV)) * maskMain);

            // Separador metálico fino bajo la banda roja
            float dDivider = SdBox(p - new Vector2(0f, 0.20f), new Vector2(0.42f, 0.018f));
            col = BlendOver(col, terminalMetal, MaskSdf(dDivider) * maskMain * 0.85f);

            // Rayo amarillo en el cuerpo inferior (dos triángulos afilados unidos)
            float dBoltTop = SdTriangle(p,
                new Vector2(0.06f, 0.06f),
                new Vector2(-0.16f, -0.26f),
                new Vector2(0.06f, -0.24f));
            float dBoltBot = SdTriangle(p,
                new Vector2(-0.04f, -0.22f),
                new Vector2(0.16f, -0.20f),
                new Vector2(-0.08f, -0.60f));
            float dBolt = Mathf.Min(dBoltTop, dBoltBot);
            col = BlendOver(col, boltYellow, MaskSdf(dBolt) * maskMain);

            return col;
        }

        // ------------------------------------------------------------------ FUNCIONES SDF Y MEZCLA

        private static float MaskSdf(float d) => Mathf.Clamp01(0.5f - d / AA);

        private static Color BlendSdf(Color dst, float d, Color src) => BlendOver(dst, src, MaskSdf(d));

        private static Color BlendOver(Color dst, Color src, float alphaMask)
        {
            float sa = src.a * Mathf.Clamp01(alphaMask);
            if (sa <= 0.0001f) return dst;
            float da = dst.a;
            float outA = sa + da * (1f - sa);
            if (outA <= 0.0001f) return Color.clear;

            float invOut = 1f / outA;
            return new Color(
                (src.r * sa + dst.r * da * (1f - sa)) * invOut,
                (src.g * sa + dst.g * da * (1f - sa)) * invOut,
                (src.b * sa + dst.b * da * (1f - sa)) * invOut,
                outA
            );
        }

        private static Vector2 Rotate(Vector2 p, float rad)
        {
            float c = Mathf.Cos(rad);
            float s = Mathf.Sin(rad);
            return new Vector2(p.x * c - p.y * s, p.x * s + p.y * c);
        }

        private static float SdBox(Vector2 p, Vector2 halfSize)
        {
            Vector2 d = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - halfSize;
            return Mathf.Min(Mathf.Max(d.x, d.y), 0f) + new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f)).magnitude;
        }

        private static float SdRoundedBox(Vector2 p, Vector2 halfSize, float radius)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x) - halfSize.x + radius, Mathf.Abs(p.y) - halfSize.y + radius);
            return Mathf.Min(Mathf.Max(q.x, q.y), 0f) + new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude - radius;
        }

        private static float SdCircle(Vector2 p, float radius) => p.magnitude - radius;

        private static float SdSegment(Vector2 p, Vector2 a, Vector2 b, float radius)
        {
            Vector2 pa = p - a;
            Vector2 ba = b - a;
            float denom = Mathf.Max(0.00001f, Vector2.Dot(ba, ba));
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / denom);
            return (pa - ba * h).magnitude - radius;
        }

        private static float SdTaperedCurve(Vector2 p, Vector2 p0, Vector2 p1, Vector2 p2, float rStart, float rEnd)
        {
            const int steps = 7;
            float best = float.MaxValue;
            Vector2 prev = p0;
            for (int i = 1; i <= steps; i++)
            {
                float t = (float)i / steps;
                float it = 1f - t;
                Vector2 curr = it * it * p0 + 2f * it * t * p1 + t * t * p2;
                float r = Mathf.Lerp(rStart, rEnd, (t - 0.5f / steps));
                float d = SdSegment(p, prev, curr, r);
                if (d < best) best = d;
                prev = curr;
            }
            return best;
        }

        private static float SdTriangle(Vector2 p, Vector2 p0, Vector2 p1, Vector2 p2)
        {
            Vector2 e0 = p1 - p0, e1 = p2 - p1, e2 = p0 - p2;
            Vector2 v0 = p - p0, v1 = p - p1, v2 = p - p2;

            Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
            Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
            Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));

            float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            Vector2 d = Vector2.Min(
                Vector2.Min(
                    new Vector2(Vector2.Dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
                    new Vector2(Vector2.Dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
                new Vector2(Vector2.Dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));

            return -Mathf.Sqrt(d.x) * Mathf.Sign(d.y);
        }
    }
}
