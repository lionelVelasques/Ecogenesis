using System.Collections.Generic;
using EcoGenesis.Core;
using EcoGenesis.Interaction;
using EcoGenesis.Player;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace EcoGenesis.Environment
{
    /// <summary>
    /// Pulido gráfico y atmosférico en tiempo real:
    /// - Sombras suaves dinámicas en el sol.
    /// - Post-procesado URP dinámico (Bloom cálido, ColorAdjustments y Vignette según restauración).
    /// - Motas doradas flotando bajo el sol conforme el ambiente sana.
    /// - Halo de brillo suave bajo cada residuo para que destaque y invite a recogerlo.
    /// </summary>
    public class VisualPolishDirector : MonoBehaviour
    {
        private sealed class TrashGleam
        {
            public TrashItem item;
            public GameObject quadGo;
        }

        private readonly List<TrashGleam> gleams = new List<TrashGleam>();

        private EnvironmentalManager environment;
        private Light sunLight;
        private Transform playerTransform;

        private Volume polishVolume;
        private VolumeProfile polishProfile;
        private Bloom bloom;
        private ColorAdjustments colorAdjustments;
        private Vignette vignette;

        private ParticleSystem sunMotes;
        private Transform sunMotesTransform;
        private Material motesMaterial;
        private Material gleamMaterial;

        private float targetHealth;
        private float shownHealth = -1f;

        private static readonly Color PollutedFilter = new Color(0.85f, 0.86f, 0.83f);
        private static readonly Color CleanFilter = new Color(1f, 0.972f, 0.922f);
        private static readonly Color WarmBloomTint = new Color(1f, 0.965f, 0.875f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureInstance();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnsureInstance();

        private static void EnsureInstance()
        {
            if (FindAnyObjectByType<VisualPolishDirector>() != null) return;
            var go = new GameObject("VisualPolishDirector");
            go.AddComponent<VisualPolishDirector>();
        }

        private void Awake()
        {
            BuildPostProcessVolume();
            BuildSunMotes();
        }

        private void OnEnable() => GameEvents.HealthChanged += OnHealthChanged;
        private void OnDisable() => GameEvents.HealthChanged -= OnHealthChanged;

        private void OnDestroy()
        {
            if (polishProfile != null) Destroy(polishProfile);
            if (motesMaterial != null) Destroy(motesMaterial);
            if (gleamMaterial != null) Destroy(gleamMaterial);
        }

        private void Start()
        {
            environment = FindAnyObjectByType<EnvironmentalManager>();
            PlayerController pc = FindAnyObjectByType<PlayerController>();
            playerTransform = pc != null ? pc.transform : null;

            FindDirectionalSun();
            BuildTrashGleams();

            targetHealth = environment != null ? environment.Health01 : 0.05f;
            shownHealth = targetHealth;
            ApplyAtmosphere(shownHealth);
        }

        private void OnHealthChanged(float health01) => targetHealth = Mathf.Clamp01(health01);

        private void FindDirectionalSun()
        {
            Light[] lights = FindObjectsByType<Light>();
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].type == LightType.Directional)
                {
                    sunLight = lights[i];
                    sunLight.shadows = LightShadows.Soft;
                    sunLight.shadowNormalBias = 0.4f;
                    break;
                }
            }
        }

        private void BuildPostProcessVolume()
        {
            var volGo = new GameObject("PolishVolume");
            volGo.transform.SetParent(transform, false);

            polishVolume = volGo.AddComponent<Volume>();
            polishVolume.isGlobal = true;
            polishVolume.priority = 10f;
            polishVolume.weight = 1f;

            polishProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            polishProfile.name = "RuntimePolishProfile";

            bloom = polishProfile.Add<Bloom>(true);
            bloom.threshold.Override(0.88f);
            bloom.intensity.Override(0.15f);
            bloom.scatter.Override(0.72f);
            bloom.tint.Override(WarmBloomTint);

            colorAdjustments = polishProfile.Add<ColorAdjustments>(true);
            colorAdjustments.saturation.Override(-18f);
            colorAdjustments.contrast.Override(2f);
            colorAdjustments.postExposure.Override(-0.05f);
            colorAdjustments.colorFilter.Override(PollutedFilter);

            vignette = polishProfile.Add<Vignette>(true);
            vignette.color.Override(Color.black);
            vignette.intensity.Override(0.22f);
            vignette.smoothness.Override(0.55f);

            polishVolume.profile = polishProfile;
        }

        private void BuildSunMotes()
        {
            var go = new GameObject("SunlightMotes");
            go.transform.SetParent(transform, false);
            sunMotesTransform = go.transform;

            sunMotes = go.AddComponent<ParticleSystem>();
            var main = sunMotes.main;
            main.loop = true;
            main.startLifetime = 6.5f;
            main.startSpeed = 0.14f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.94f, 0.65f, 0.72f),
                new Color(1f, 0.99f, 0.88f, 0.55f));
            main.gravityModifier = -0.02f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 140;

            var emission = sunMotes.emission;
            emission.rateOverTime = 0f;

            var shape = sunMotes.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(18f, 4f, 18f);
            shape.position = new Vector3(0f, 2.2f, 0f);

            var noise = sunMotes.noise;
            noise.enabled = true;
            noise.strength = 0.55f;
            noise.frequency = 0.35f;

            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.25f), new GradientAlphaKey(0.85f, 0.75f), new GradientAlphaKey(0f, 1f) });
            var col = sunMotes.colorOverLifetime;
            col.enabled = true;
            col.color = fade;

            var psRenderer = go.GetComponent<ParticleSystemRenderer>();
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                motesMaterial = new Material(shader) { mainTexture = EcoFx.GetSoftDot() };
                psRenderer.material = motesMaterial;
            }
            sunMotes.Play();
        }

        private void BuildTrashGleams()
        {
            gleams.Clear();
            TrashItem[] items = FindObjectsByType<TrashItem>();
            if (items == null || items.Length == 0) return;

            gleamMaterial = EcoFx.NewGlowMaterial(new Color(0.95f, 0.92f, 0.50f, 0.42f));

            for (int i = 0; i < items.Length; i++)
            {
                TrashItem item = items[i];
                if (item == null) continue;

                Vector3 gleamPos = item.transform.position;
                Collider col = item.GetComponentInChildren<Collider>();
                if (col != null) gleamPos.y = col.bounds.min.y + 0.04f;
                else
                {
                    Renderer r = item.GetComponentInChildren<Renderer>();
                    gleamPos.y = r != null ? r.bounds.min.y + 0.04f : item.transform.position.y + 0.04f;
                }

                GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = "TrashGleam_" + i;
                q.transform.SetParent(transform, false);
                q.transform.position = gleamPos;
                q.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                q.transform.localScale = Vector3.one * 0.58f;

                Collider qCol = q.GetComponent<Collider>();
                if (qCol != null) Destroy(qCol);

                Renderer qRend = q.GetComponent<Renderer>();
                if (qRend != null)
                {
                    qRend.sharedMaterial = gleamMaterial;
                    qRend.shadowCastingMode = ShadowCastingMode.Off;
                    qRend.receiveShadows = false;
                }

                q.SetActive(item.gameObject.activeInHierarchy);
                gleams.Add(new TrashGleam { item = item, quadGo = q });
            }
        }

        private void Update()
        {
            if (playerTransform != null && sunMotesTransform != null)
            {
                sunMotesTransform.position = playerTransform.position;
            }

            float next = Mathf.MoveTowards(shownHealth, targetHealth, 0.28f * Time.deltaTime);
            if (!Mathf.Approximately(next, shownHealth))
            {
                shownHealth = next;
                ApplyAtmosphere(shownHealth);
            }

            if (gleamMaterial != null)
            {
                float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * 3.2f);
                Color goldCyan = Color.Lerp(new Color(0.45f, 0.95f, 1f), new Color(1f, 0.90f, 0.45f), wave);
                goldCyan.a = Mathf.Lerp(0.26f, 0.54f, wave);
                gleamMaterial.color = goldCyan;
            }

            for (int i = gleams.Count - 1; i >= 0; i--)
            {
                TrashGleam g = gleams[i];
                if (g.quadGo == null)
                {
                    gleams.RemoveAt(i);
                    continue;
                }
                bool active = g.item != null && g.item.gameObject.activeInHierarchy;
                if (g.quadGo.activeSelf != active) g.quadGo.SetActive(active);
            }
        }

        private void ApplyAtmosphere(float h)
        {
            if (sunLight != null)
            {
                sunLight.shadowStrength = Mathf.Lerp(0.55f, 0.86f, h);
            }

            if (bloom != null)
            {
                bloom.intensity.value = Mathf.Lerp(0.08f, 0.60f, h);
            }

            if (colorAdjustments != null)
            {
                colorAdjustments.saturation.value = Mathf.Lerp(-34f, 26f, h);
                colorAdjustments.contrast.value = Mathf.Lerp(4f, 15f, h);
                colorAdjustments.postExposure.value = Mathf.Lerp(-0.18f, 0.20f, h);
                colorAdjustments.colorFilter.value = Color.Lerp(PollutedFilter, CleanFilter, h);
            }

            if (vignette != null)
            {
                vignette.intensity.value = Mathf.Lerp(0.28f, 0.08f, h);
            }

            if (sunMotes != null)
            {
                var emission = sunMotes.emission;
                emission.rateOverTime = Mathf.InverseLerp(0.18f, 1.0f, h) * 20f;
            }
        }
    }
}
