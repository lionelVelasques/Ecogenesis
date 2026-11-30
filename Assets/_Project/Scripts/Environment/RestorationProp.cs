using System;
using System.Collections.Generic;
using EcoGenesis.Core;
using UnityEngine;

namespace EcoGenesis.Environment
{
    /// <summary>
    /// Objeto del parque que se transforma con la salud del área: cambia de color (gris/seco -> vivo),
    /// de tamaño (árboles que crecen, flores que brotan, basura que desaparece) y de luz (farolas que se encienden).
    /// Cada objeto tiene su propio rango [startAt, fullAt] para que el parque reverdezca poco a poco.
    /// </summary>
    [DisallowMultipleComponent]
    public class RestorationProp : MonoBehaviour
    {
        [Serializable]
        public class ColorPart
        {
            public Renderer renderer;
            public Color polluted = Color.gray;
            public Color clean = Color.green;
        }

        [Serializable]
        public class LightPart
        {
            public Light light;
            public float polluted;
            public float clean = 1.5f;
        }

        [SerializeField, Range(0f, 1f)] private float startAt;
        [SerializeField, Range(0f, 1f)] private float fullAt = 1f;
        [Tooltip("Multiplicador de tamaño con el parque contaminado (0 = invisible).")]
        [SerializeField] private float pollutedScale = 1f;
        [Tooltip("Multiplicador de tamaño con el parque restaurado (0 = desaparece).")]
        [SerializeField] private float cleanScale = 1f;
        [SerializeField, Min(0.05f)] private float smoothSpeed = 1.2f;
        [SerializeField] private List<ColorPart> parts = new List<ColorPart>();
        [SerializeField] private List<LightPart> lights = new List<LightPart>();

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private MaterialPropertyBlock block;
        private Renderer[] allRenderers;
        private Vector3 baseScale;
        private float target;
        private float shown;
        private bool dirty = true;
        private bool renderersVisible = true;

        // Si este objeto es la mitad de un par "seco <-> vivo" (árboles), la transición se escalona:
        // primero se encoge el seco y después crece el vivo, en vez de cambiar los dos a la vez.
        private float stageFrom;
        private float stageTo = 1f;

        public float StartAt => startAt;
        public float FullAt => fullAt;
        public float PollutedScale => pollutedScale;
        public float CleanScale => cleanScale;

        // ---------- API de configuración por código (la usa la herramienta del editor) ----------

        public void Configure(float start, float full, float pollutedSize, float cleanSize)
        {
            startAt = start;
            fullAt = full;
            pollutedScale = pollutedSize;
            cleanScale = cleanSize;
        }

        public void RemapRange(float newStart, float newFull, float currentHealth01)
        {
            startAt = Mathf.Clamp01(newStart);
            fullAt = Mathf.Clamp(newFull, startAt + 0.05f, 1f);
            OnHealthChanged(currentHealth01);
            dirty = true;
        }

        public void AddPart(Renderer renderer, Color polluted, Color clean)
        {
            parts.Add(new ColorPart { renderer = renderer, polluted = polluted, clean = clean });
        }

        public void ReplacePartColors(Renderer targetRenderer, Color newPolluted, Color newClean)
        {
            if (targetRenderer == null) return;
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i].renderer == targetRenderer)
                {
                    parts[i].polluted = newPolluted;
                    parts[i].clean = newClean;
                    dirty = true;
                }
            }
        }

        public void RefreshStagedPair(float currentHealth01)
        {
            baseScale = transform.localScale;
            allRenderers = GetComponentsInChildren<Renderer>(true);
            if (block == null) block = new MaterialPropertyBlock();
            stageFrom = 0f;
            stageTo = 1f;
            DetectStagedPair();
            OnHealthChanged(currentHealth01);
            shown = target;
            dirty = false;
            Apply(shown);
        }

        public void AddLight(Light light, float pollutedIntensity, float cleanIntensity)
        {
            lights.Add(new LightPart { light = light, polluted = pollutedIntensity, clean = cleanIntensity });
        }

        // ---------- Ciclo de vida ----------

        private void Awake()
        {
            baseScale = transform.localScale;
            block = new MaterialPropertyBlock();
            allRenderers = GetComponentsInChildren<Renderer>(true);
            DetectStagedPair();
        }

        private void DetectStagedPair()
        {
            Transform parent = transform.parent;
            if (parent == null) return;

            foreach (Transform sibling in parent)
            {
                if (sibling == transform) continue;
                RestorationProp partner = sibling.GetComponent<RestorationProp>();
                if (partner == null) continue;

                bool iFade = cleanScale < pollutedScale;
                bool iGrow = cleanScale > pollutedScale;
                bool partnerFades = partner.cleanScale < partner.pollutedScale;
                bool partnerGrows = partner.cleanScale > partner.pollutedScale;

                if (iFade && partnerGrows) { stageFrom = 0f; stageTo = 0.45f; return; }
                if (iGrow && partnerFades) { stageFrom = 0.4f; stageTo = 1f; return; }
            }
        }

        private void OnEnable() => GameEvents.HealthChanged += OnHealthChanged;
        private void OnDisable() => GameEvents.HealthChanged -= OnHealthChanged;

        private void Update()
        {
            float next = Mathf.MoveTowards(shown, target, smoothSpeed * Time.deltaTime);
            if (!dirty && Mathf.Approximately(next, shown)) return;

            shown = next;
            dirty = false;
            Apply(shown);
        }

        private void OnHealthChanged(float health01)
        {
            target = Mathf.Clamp01(Mathf.InverseLerp(startAt, fullAt, health01));
        }

        private void Apply(float t)
        {
            if (stageTo > stageFrom) t = Mathf.Clamp01(Mathf.InverseLerp(stageFrom, stageTo, t));
            float eased = t * t * (3f - 2f * t);

            float scale = Mathf.Lerp(pollutedScale, cleanScale, eased);
            if (cleanScale > pollutedScale && pollutedScale <= 0.05f && eased > 0.35f && eased < 1f)
            {
                float pop = Mathf.Sin(((eased - 0.35f) / 0.65f) * Mathf.PI) * 0.30f;
                scale = Mathf.Max(scale, cleanScale * Mathf.Min(1.09f, eased + pop));
            }
            transform.localScale = baseScale * scale;
            SetRenderersVisible(scale >= 0.02f);

            foreach (ColorPart part in parts)
            {
                if (part.renderer == null) continue;
                part.renderer.GetPropertyBlock(block);
                block.SetColor(BaseColorId, Color.Lerp(part.polluted, part.clean, eased));
                part.renderer.SetPropertyBlock(block);
            }

            foreach (LightPart lp in lights)
            {
                if (lp.light == null) continue;
                lp.light.intensity = Mathf.Lerp(lp.polluted, lp.clean, eased);
                lp.light.enabled = lp.light.intensity > 0.01f;
            }
        }

        private void SetRenderersVisible(bool visible)
        {
            if (visible == renderersVisible) return;
            renderersVisible = visible;
            foreach (Renderer r in allRenderers)
            {
                if (r != null) r.enabled = visible;
            }
        }
    }
}
