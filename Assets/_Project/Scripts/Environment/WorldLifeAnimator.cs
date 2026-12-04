using System.Collections.Generic;
using EcoGenesis.Core;
using EcoGenesis.Player;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace EcoGenesis.Environment
{
    /// <summary>
    /// Da movimiento y vida constante a todo el escenario (incluso desde el menú principal):
    /// - Árboles, arbustos y pasto meciéndose con rachas de viento orgánico (sin tocar su escala).
    /// - Nubes bajas y nubes extra esponjosas deslizándose suavemente por el cielo.
    /// - Agua viva del estanque / río con oleaje sutil y destellos brillantes al sol.
    /// - Respiración suave y giro amigable hacia el jugador en Elena y Mateo.
    /// </summary>
    public class WorldLifeAnimator : MonoBehaviour
    {
        private sealed class SwayItem
        {
            public Transform target;
            public Quaternion baseRot;
            public float amplitude;
            public float speed;
            public float phase;
        }

        private sealed class CloudItem
        {
            public Transform target;
            public float speed;
            public float baseY;
            public float bobPhase;
        }

        private sealed class WaterWaveItem
        {
            public Transform target;
            public Vector3 baseLocalPos;
            public float phase;
        }

        private sealed class NpcIdleItem
        {
            public Transform target;
            public Vector3 baseScale;
            public float phase;
        }

        private static Mesh fluffyCloudMesh;

        private readonly List<SwayItem> swayItems = new List<SwayItem>();
        private readonly List<CloudItem> clouds = new List<CloudItem>();
        private readonly List<WaterWaveItem> waterWaves = new List<WaterWaveItem>();
        private readonly List<NpcIdleItem> npcs = new List<NpcIdleItem>();

        private ParticleSystem waterGlint;
        private Material glintMaterial;
        private EnvironmentalManager environment;
        private LevelManager levelManager;
        private Transform playerTransform;
        private float currentHealth = 0.1f;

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
            if (FindAnyObjectByType<WorldLifeAnimator>() != null) return;
            var go = new GameObject("WorldLifeAnimator");
            go.AddComponent<WorldLifeAnimator>();
        }

        private void OnEnable() => GameEvents.HealthChanged += OnHealthChanged;
        private void OnDisable() => GameEvents.HealthChanged -= OnHealthChanged;

        private void OnDestroy()
        {
            if (glintMaterial != null) Destroy(glintMaterial);
        }

        private void OnHealthChanged(float health01) => currentHealth = Mathf.Clamp01(health01);

        private void Start()
        {
            environment = FindAnyObjectByType<EnvironmentalManager>();
            levelManager = FindAnyObjectByType<LevelManager>();
            PlayerController pc = FindAnyObjectByType<PlayerController>();
            playerTransform = pc != null ? pc.transform : null;
            if (environment != null) currentHealth = environment.Health01;

            GatherVegetationWind();
            SetupClouds();
            SetupWaterLife();
            GatherNpcs();
        }

        private void GatherVegetationWind()
        {
            GameObject park = FindRootObject("Park");
            if (park == null) return;

            RegisterGroup(park.transform.Find("Trees"), 2.2f, 3.6f, 1.1f, 1.5f);
            RegisterGroup(park.transform.Find("Bushes"), 3.0f, 4.8f, 1.6f, 2.2f);
            RegisterGroup(park.transform.Find("Grass"), 3.5f, 5.5f, 2.1f, 2.8f);
        }

        private void RegisterGroup(Transform root, float minAmp, float maxAmp, float minSpd, float maxSpd)
        {
            if (root == null) return;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child == null) continue;

                Vector3 p = child.position;
                float hash = Mathf.Abs(Mathf.Sin(p.x * 1.37f + p.z * 2.19f + i * 0.7f));
                swayItems.Add(new SwayItem
                {
                    target = child,
                    baseRot = child.localRotation,
                    amplitude = Mathf.Lerp(minAmp, maxAmp, hash),
                    speed = Mathf.Lerp(minSpd, maxSpd, 1f - hash),
                    phase = p.x * 0.16f + p.z * 0.21f
                });
            }
        }

        private void SetupClouds()
        {
            Transform[] allTransforms = FindObjectsByType<Transform>();
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform tr = allTransforms[i];
                if (tr != null && tr.name.StartsWith("Cloud_"))
                {
                    clouds.Add(new CloudItem
                    {
                        target = tr,
                        speed = Random.Range(0.6f, 1.45f),
                        baseY = tr.position.y,
                        bobPhase = Random.Range(0f, Mathf.PI * 2f)
                    });
                }
            }

            // Añadir 8 nubes esponjosas extra distribuidas por el cielo
            EnsureFluffyCloudMesh();
            Material cloudMat = EcoFx.LitColor(new Color(0.97f, 0.98f, 1f), 0.05f);
            var cloudHolder = new GameObject("ExtraSkyClouds");
            cloudHolder.transform.SetParent(transform, false);

            var rng = new System.Random(SceneManager.GetActiveScene().name.GetHashCode() ^ 9123);
            for (int i = 0; i < 8; i++)
            {
                var c = new GameObject("SkyCloudExtra_" + i, typeof(MeshFilter), typeof(MeshRenderer));
                c.transform.SetParent(cloudHolder.transform, false);

                float x = Mathf.Lerp(-58f, 58f, (float)rng.NextDouble());
                float y = Mathf.Lerp(22f, 33f, (float)rng.NextDouble());
                float z = Mathf.Lerp(-55f, 55f, (float)rng.NextDouble());
                c.transform.position = new Vector3(x, y, z);
                c.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                c.transform.localScale = new Vector3(
                    Mathf.Lerp(0.95f, 1.45f, (float)rng.NextDouble()),
                    Mathf.Lerp(0.85f, 1.25f, (float)rng.NextDouble()),
                    Mathf.Lerp(0.95f, 1.45f, (float)rng.NextDouble())
                );

                c.GetComponent<MeshFilter>().sharedMesh = fluffyCloudMesh;
                MeshRenderer mr = c.GetComponent<MeshRenderer>();
                mr.sharedMaterial = cloudMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;

                clouds.Add(new CloudItem
                {
                    target = c.transform,
                    speed = Mathf.Lerp(0.65f, 1.60f, (float)rng.NextDouble()),
                    baseY = y,
                    bobPhase = (float)rng.NextDouble() * Mathf.PI * 2f
                });
            }
        }

        private void SetupWaterLife()
        {
            MeshRenderer[] renderers = FindObjectsByType<MeshRenderer>();
            bool hasWater = false;
            Bounds waterBounds = new Bounds();

            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer mr = renderers[i];
                if (mr == null) continue;
                string n = mr.gameObject.name;
                if (n != "Water" && !n.StartsWith("Water_")) continue;

                waterWaves.Add(new WaterWaveItem
                {
                    target = mr.transform,
                    baseLocalPos = mr.transform.localPosition,
                    phase = i * 1.1f
                });

                if (!hasWater)
                {
                    hasWater = true;
                    waterBounds = mr.bounds;
                }
                else
                {
                    waterBounds.Encapsulate(mr.bounds);
                }
            }

            if (!hasWater) return;

            var glintGo = new GameObject("WaterSparkles");
            glintGo.transform.SetParent(transform, false);
            glintGo.transform.position = waterBounds.center + Vector3.up * 0.08f;

            waterGlint = glintGo.AddComponent<ParticleSystem>();
            var main = waterGlint.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            main.startSpeed = 0.04f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.22f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.85f, 0.98f, 1f, 0.9f),
                new Color(1f, 0.97f, 0.78f, 0.85f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 120;

            var emission = waterGlint.emission;
            emission.rateOverTime = 4f;

            var shape = waterGlint.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(
                Mathf.Clamp(waterBounds.size.x * 0.85f, 2f, 36f),
                0.08f,
                Mathf.Clamp(waterBounds.size.z * 0.85f, 2f, 36f));

            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.35f), new GradientAlphaKey(0f, 1f) });
            var col = waterGlint.colorOverLifetime;
            col.enabled = true;
            col.color = fade;

            var pr = glintGo.GetComponent<ParticleSystemRenderer>();
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                glintMaterial = new Material(shader) { mainTexture = EcoFx.GetSoftDot() };
                pr.material = glintMaterial;
            }
            waterGlint.Play();
        }

        private void GatherNpcs()
        {
            string[] names = { "NPC_Elena", "NPC_Mateo" };
            for (int i = 0; i < names.Length; i++)
            {
                GameObject npc = GameObject.Find(names[i]);
                if (npc == null) continue;
                npcs.Add(new NpcIdleItem
                {
                    target = npc.transform,
                    baseScale = npc.transform.localScale,
                    phase = i * 1.8f
                });
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float time = Time.time;

            // 1. Viento suave en árboles, arbustos y pasto
            for (int i = swayItems.Count - 1; i >= 0; i--)
            {
                SwayItem s = swayItems[i];
                if (s.target == null)
                {
                    swayItems.RemoveAt(i);
                    continue;
                }
                if (!s.target.gameObject.activeInHierarchy) continue;

                float gust = Mathf.Sin(time * s.speed + s.phase) * 0.7f
                           + Mathf.Sin(time * s.speed * 1.9f + s.phase * 1.7f) * 0.3f;
                float swayZ = gust * s.amplitude;
                float swayX = Mathf.Cos(time * s.speed * 0.85f + s.phase) * s.amplitude * 0.65f;
                s.target.localRotation = s.baseRot * Quaternion.Euler(swayX, 0f, swayZ);
            }

            // 2. Desplazamiento continuo de nubes
            for (int i = clouds.Count - 1; i >= 0; i--)
            {
                CloudItem c = clouds[i];
                if (c.target == null)
                {
                    clouds.RemoveAt(i);
                    continue;
                }
                Vector3 pos = c.target.position;
                pos.x += c.speed * dt;
                if (pos.x > 68f) pos.x = -68f;
                pos.y = c.baseY + Mathf.Sin(time * 0.45f + c.bobPhase) * 0.25f;
                c.target.position = pos;
            }

            // 3. Oleaje suave y brillos del agua
            for (int i = waterWaves.Count - 1; i >= 0; i--)
            {
                WaterWaveItem w = waterWaves[i];
                if (w.target == null)
                {
                    waterWaves.RemoveAt(i);
                    continue;
                }
                float wave = Mathf.Sin(time * 1.4f + w.phase) * 0.014f;
                w.target.localPosition = w.baseLocalPos + Vector3.up * wave;
            }

            if (waterGlint != null)
            {
                var emission = waterGlint.emission;
                emission.rateOverTime = Mathf.Lerp(2f, 24f, currentHealth);
            }

            // 4. Respiración y giro amistoso de Elena y Mateo
            bool canGreet = playerTransform != null
                            && Time.timeScale > 0f
                            && levelManager != null && levelManager.Running;

            for (int i = npcs.Count - 1; i >= 0; i--)
            {
                NpcIdleItem npc = npcs[i];
                if (npc.target == null)
                {
                    npcs.RemoveAt(i);
                    continue;
                }

                float breath = 1f + Mathf.Sin(time * 2.2f + npc.phase) * 0.015f;
                npc.target.localScale = new Vector3(npc.baseScale.x, npc.baseScale.y * breath, npc.baseScale.z);

                if (canGreet)
                {
                    Vector3 toPlayer = playerTransform.position - npc.target.position;
                    toPlayer.y = 0f;
                    float sqr = toPlayer.sqrMagnitude;
                    if (sqr > 0.25f && sqr <= 49f)
                    {
                        Quaternion desired = Quaternion.LookRotation(toPlayer);
                        npc.target.rotation = Quaternion.Slerp(npc.target.rotation, desired, 3.5f * dt);
                    }
                }
            }
        }

        private static void EnsureFluffyCloudMesh()
        {
            if (fluffyCloudMesh != null) return;

            var tris = new List<Vector3>();
            AddTransformed(tris, LowPolyMeshes.IcosphereTris(2.3f, 1, 0.14f, 101), new Vector3(0f, 0.35f, 0f));
            AddTransformed(tris, LowPolyMeshes.IcosphereTris(1.75f, 1, 0.14f, 202), new Vector3(-2.1f, -0.05f, 0.25f));
            AddTransformed(tris, LowPolyMeshes.IcosphereTris(1.65f, 1, 0.14f, 303), new Vector3(2.0f, -0.10f, -0.2f));
            AddTransformed(tris, LowPolyMeshes.IcosphereTris(1.4f, 1, 0.14f, 404), new Vector3(0.4f, 0.15f, 1.35f));
            fluffyCloudMesh = LowPolyMeshes.ToMesh(tris, "FluffyLowPolyCloud");
        }

        private static void AddTransformed(List<Vector3> dst, List<Vector3> src, Vector3 offset)
        {
            for (int i = 0; i < src.Count; i++)
            {
                Vector3 v = src[i];
                v.y *= 0.65f; // Ligeramente achatada en Y como nube estilizada
                dst.Add(v + offset);
            }
        }

        private static GameObject FindRootObject(string objName)
        {
            GameObject[] roots = SceneManager.GetActiveScene().GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name == objName) return roots[i];
            }
            return null;
        }
    }
}
