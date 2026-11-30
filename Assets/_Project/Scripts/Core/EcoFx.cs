using System.Collections.Generic;
using UnityEngine;

namespace EcoGenesis.Core
{
    /// <summary>
    /// Efectos visuales compartidos (destellos y ráfagas de hojas) y materiales generados por código.
    /// Un único ParticleSystem por escena para todos los destellos: barato y sin configuración.
    /// </summary>
    public static class EcoFx
    {
        private static ParticleSystem sparkles;
        private static ParticleSystem leaves;
        private static Texture2D softDot;
        private static Texture2D leafTex;
        private static readonly Dictionary<Color, Material> litCache = new Dictionary<Color, Material>();
        private static Material unlitTransparent;

        // ------------------------------------------------------------------ DESTELLOS

        /// <summary>Ráfaga de destellos brillantes que suben y se desvanecen.</summary>
        public static void Sparkle(Vector3 position, Color color, int count = 14, float spread = 0.4f)
        {
            ParticleSystem ps = GetSparkles();
            if (ps == null) return;

            var p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < count; i++)
            {
                p.position = position + Random.insideUnitSphere * spread;
                p.velocity = new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(1.2f, 2.6f), Random.Range(-0.6f, 0.6f));
                p.startSize = Random.Range(0.08f, 0.2f);
                p.startLifetime = Random.Range(0.7f, 1.3f);
                p.startColor = Color.Lerp(color, Color.white, Random.Range(0f, 0.45f));
                ps.Emit(p, 1);
            }
        }

        /// <summary>Ráfaga de hojitas verdes que saltan en círculo (al reciclar bien).</summary>
        public static void LeafBurst(Vector3 position, int count = 22)
        {
            ParticleSystem ps = GetLeaves();
            if (ps == null) return;

            var p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < count; i++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f);
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                p.position = position + dir * 0.25f;
                p.velocity = dir * Random.Range(1.5f, 3.2f) + Vector3.up * Random.Range(2.5f, 4.5f);
                p.startSize = Random.Range(0.14f, 0.26f);
                p.startLifetime = Random.Range(1.2f, 1.9f);
                p.rotation = Random.Range(0f, 360f);
                p.startColor = Color.Lerp(new Color(0.35f, 0.85f, 0.35f), new Color(0.75f, 0.95f, 0.4f), Random.value);
                ps.Emit(p, 1);
            }
        }

        private static ParticleSystem GetSparkles()
        {
            if (sparkles != null) return sparkles;
            sparkles = CreateSystem("EcoFx_Sparkles", GetSoftDot(), 0f, 600);
            return sparkles;
        }

        private static ParticleSystem GetLeaves()
        {
            if (leaves != null) return leaves;
            leaves = CreateSystem("EcoFx_Leaves", GetLeafTexture(), 0.9f, 400);
            var spin = leaves.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-4f, 4f);
            return leaves;
        }

        private static ParticleSystem CreateSystem(string name, Texture2D texture, float gravity, int max)
        {
            var go = new GameObject(name);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.maxParticles = max;

            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;

            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = fade;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.2f));

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                var mat = new Material(shader) { mainTexture = texture };
                renderer.material = mat;
            }
            ps.Play();
            return ps;
        }

        // ------------------------------------------------------------------ MATERIALES

        /// <summary>Material URP Lit opaco de un color (cacheado: un material por color).</summary>
        public static Material LitColor(Color color, float smoothness = 0.12f)
        {
            if (litCache.TryGetValue(color, out Material cached) && cached != null) return cached;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (shader == null) shader = Shader.Find("Sprites/Default");

            var mat = new Material(shader) { name = "EcoLit_" + ColorUtility.ToHtmlStringRGB(color) };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            mat.enableInstancing = true;
            litCache[color] = mat;
            return mat;
        }

        /// <summary>Material transparente sin iluminación (anillos de brillo, haces de luz). Instancia nueva cada vez.</summary>
        public static Material NewGlowMaterial(Color color)
        {
            if (unlitTransparent == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                unlitTransparent = new Material(shader) { mainTexture = GetSoftDot() };
            }
            var mat = new Material(unlitTransparent) { color = color };
            return mat;
        }

        // ------------------------------------------------------------------ TEXTURAS

        public static Texture2D GetSoftDot()
        {
            if (softDot != null) return softDot;
            const int n = 32;
            softDot = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f;
                    float dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    softDot.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            softDot.Apply();
            return softDot;
        }

        private static Texture2D GetLeafTexture()
        {
            if (leafTex != null) return leafTex;
            const int n = 32;
            leafTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float nx = (x + 0.5f) / n * 2f - 1f;
                    float ny = (y + 0.5f) / n * 2f - 1f;
                    float width = 0.5f * (1f - ny * ny);
                    float a = Mathf.Clamp01((width - Mathf.Abs(nx)) * 10f);
                    float shade = Mathf.Abs(nx) < 0.05f ? 0.8f : 1f;
                    leafTex.SetPixel(x, y, new Color(shade, shade, shade, a));
                }
            }
            leafTex.Apply();
            return leafTex;
        }
    }
}
