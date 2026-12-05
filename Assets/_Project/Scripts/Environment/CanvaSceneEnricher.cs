using System;
using System.Collections.Generic;
using EcoGenesis.Core;
using EcoGenesis.Data;
using EcoGenesis.Interaction;
using EcoGenesis.Player;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace EcoGenesis.Environment
{
    /// <summary>
    /// Enriquece visualmente los 3 niveles para alinearlos con el diseño de la presentación y dar mayor vida:
    /// - Nivel 1 (Parque Central): vegetación estilizada Quaternius, fuente central animada con doble nivel y jardín circular.
    /// - Nivel 2 (Ribera del Río Mantaro): reemplazo Quaternius + densa arboleda ribereña, baranda de madera junto al río y aldea andina lejana.
    /// - Nivel 3 (Plaza y Mercado): toldos a rayas verde/blanco con frutas frescas, fuente animada e iglesia colonial de fondo.
    /// </summary>
    [DefaultExecutionOrder(-25)]
    public class CanvaSceneEnricher : MonoBehaviour
    {
        private readonly List<Mesh> ownedMeshes = new List<Mesh>();
        private readonly List<Material> ownedMaterials = new List<Material>();
        private readonly List<Texture2D> ownedTextures = new List<Texture2D>();
        private readonly List<ParticleSystem> fountainSprays = new List<ParticleSystem>();
        private readonly List<Transform> swingPivots = new List<Transform>();
        private readonly List<Transform> seesawBeams = new List<Transform>();
        private readonly List<Transform> carouselSpinners = new List<Transform>();

        private readonly List<Vector3> blockedTrash = new List<Vector3>();
        private readonly List<Vector3> blockedBins = new List<Vector3>();
        private readonly List<Vector3> blockedProps = new List<Vector3>();
        private readonly List<Vector3> blockedTrees = new List<Vector3>();
        private readonly List<Vector3> blockedBushes = new List<Vector3>();
        private readonly List<Vector3> blockedNpcs = new List<Vector3>();

        private static readonly Vector2 PlaygroundCenter = new Vector2(-19f, 24.5f);
        private static readonly Vector2 PlaygroundHalfSize = new Vector2(6.2f, 5.2f);
        private static readonly Vector2 ShopsCenter = new Vector2(18.5f, 18.5f);
        private static readonly Vector2 ShopsHalfSize = new Vector2(6.5f, 4.8f);

        private System.Random rng;
        private Transform scenicRoot;
        private EnvironmentalManager environment;
        private float initialHealth = 0.05f;
        private float currentHealth = 0.05f;
        private int createdCount;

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
            if (FindAnyObjectByType<CanvaSceneEnricher>() != null) return;
            var go = new GameObject("CanvaSceneEnricher");
            go.AddComponent<CanvaSceneEnricher>();
        }

        private void OnEnable() => GameEvents.HealthChanged += OnHealthChanged;
        private void OnDisable() => GameEvents.HealthChanged -= OnHealthChanged;

        private void Awake()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            if (sceneName != "Park_Prototype" && sceneName != "Level2_Rio" && sceneName != "Level3_Mercado")
            {
                return;
            }

            bool isLevel4 = LevelCatalog.IsLevel4Active;
            rng = new System.Random((sceneName.GetHashCode() ^ 4219) + (isLevel4 ? 97 : 0));
            environment = FindAnyObjectByType<EnvironmentalManager>();
            initialHealth = environment != null ? environment.Health01 : 0.05f;
            currentHealth = initialHealth;

            var scenicGo = new GameObject("CanvaScenicRoot");
            scenicGo.transform.SetParent(transform, false);
            scenicRoot = scenicGo.transform;

            NatureAssetCatalog catalog = Resources.Load<NatureAssetCatalog>("NatureAssetCatalog");
            GameObject park = FindRootObject("Park");

            if ((sceneName == "Park_Prototype" || sceneName == "Level2_Rio") && park != null && catalog != null && catalog.HasTrees)
            {
                UpgradeParkVegetationToQuaternius(park.transform, catalog);
            }

            if (isLevel4 && park != null)
            {
                PrepareLevel4SceneLayout(park.transform);
            }

            if (park != null)
            {
                CollectTrashAndBinPositions();
                SanitizeOversizedRocks(park.transform, catalog);

                if (isLevel4)
                {
                    ClearLevel4Zones(park.transform);
                }
                else if (sceneName == "Park_Prototype")
                {
                    ClearZoneForLandmark(park.transform, PlaygroundCenter, PlaygroundHalfSize);
                    ClearZoneForLandmark(park.transform, ShopsCenter, ShopsHalfSize);
                }
            }

            CollectProtectedZones(park != null ? park.transform : null);

            if (isLevel4)
            {
                EnrichLevel4Complex(park != null ? park.transform : null, catalog);
                SpawnScatteredBins("Level4");
                BuildAbandonedDecayProps(park != null ? park.transform : null);
                if (environment != null) environment.RecalculateTotalWeight();
            }
            else if (sceneName == "Park_Prototype")
            {
                EnrichLevel1Park(park != null ? park.transform : null, catalog);
                SpawnScatteredBins("Park_Prototype");
                BuildAbandonedDecayProps(park != null ? park.transform : null);
            }
            else if (sceneName == "Level2_Rio")
            {
                EnrichLevel2River(park != null ? park.transform : null, catalog);
                SpawnScatteredBins("Level2_Rio");
                BuildAbandonedDecayProps(park != null ? park.transform : null);
            }
            else if (sceneName == "Level3_Mercado")
            {
                EnrichLevel3Market(park != null ? park.transform : null, catalog);
                SpawnScatteredBins("Level3_Mercado");
            }
        }

        private void Start()
        {
            if (environment != null)
            {
                OnHealthChanged(environment.Health01);
            }
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;

            float t = Time.time;
            float swingAmp = Mathf.Lerp(4f, 22f, currentHealth);
            for (int i = swingPivots.Count - 1; i >= 0; i--)
            {
                Transform pivot = swingPivots[i];
                if (pivot == null) { swingPivots.RemoveAt(i); continue; }
                pivot.localRotation = Quaternion.Euler(Mathf.Sin(t * 2.1f + i * 1.4f) * swingAmp, 0f, 0f);
            }

            float seesawAmp = Mathf.Lerp(2f, 14f, currentHealth);
            for (int i = seesawBeams.Count - 1; i >= 0; i--)
            {
                Transform beam = seesawBeams[i];
                if (beam == null) { seesawBeams.RemoveAt(i); continue; }
                beam.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.65f + i) * seesawAmp);
            }

            float carouselSpeed = Mathf.Lerp(6f, 44f, currentHealth);
            for (int i = carouselSpinners.Count - 1; i >= 0; i--)
            {
                Transform spinner = carouselSpinners[i];
                if (spinner == null) { carouselSpinners.RemoveAt(i); continue; }
                spinner.Rotate(0f, carouselSpeed * Time.deltaTime, 0f, Space.Self);
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < ownedMeshes.Count; i++)
            {
                if (ownedMeshes[i] != null) Destroy(ownedMeshes[i]);
            }
            for (int i = 0; i < ownedMaterials.Count; i++)
            {
                if (ownedMaterials[i] != null) Destroy(ownedMaterials[i]);
            }
            for (int i = 0; i < ownedTextures.Count; i++)
            {
                if (ownedTextures[i] != null) Destroy(ownedTextures[i]);
            }
        }

        private void OnHealthChanged(float health01)
        {
            currentHealth = Mathf.Clamp01(health01);
            float sprayRate = Mathf.InverseLerp(0.16f, 0.95f, currentHealth) * 58f;
            for (int i = fountainSprays.Count - 1; i >= 0; i--)
            {
                ParticleSystem ps = fountainSprays[i];
                if (ps == null)
                {
                    fountainSprays.RemoveAt(i);
                    continue;
                }
                var emission = ps.emission;
                emission.rateOverTime = sprayRate;
            }
        }

        // ------------------------------------------------------------------ REEMPLAZO QUATERNIUS EN NIVELES 1 Y 2

        private void UpgradeParkVegetationToQuaternius(Transform park, NatureAssetCatalog catalog)
        {
            Transform treesRoot = park.Find("Trees");
            if (treesRoot != null) ReplaceTrees(treesRoot, catalog);

            Transform bushesRoot = park.Find("Bushes");
            if (bushesRoot != null) ReplaceBushes(bushesRoot, catalog);

            Transform flowersRoot = park.Find("Flowers");
            if (flowersRoot != null) ReplaceSmallFlora(flowersRoot, catalog.flowers, "NatureFlower_", 0.56f, 0.05f, 0.72f, 0.0f);

            Transform grassRoot = park.Find("Grass");
            if (grassRoot != null)
            {
                GameObject[] grassPool = CombineArrays(catalog.grass, catalog.ferns);
                ReplaceSmallFlora(grassRoot, grassPool, "NatureGrass_", 0.52f, 0.0f, 0.52f, 0.55f);
            }
        }

        private void ReplaceTrees(Transform root, NatureAssetCatalog catalog)
        {
            List<Transform> snapshot = SnapshotChildren(root);
            int idx = 0;
            for (int i = 0; i < snapshot.Count; i++)
            {
                Transform old = snapshot[i];
                if (old == null || old.name.StartsWith("Nature", StringComparison.Ordinal)) continue;

                bool isPine = old.name.StartsWith("Pine", StringComparison.Ordinal);
                Vector3 pos = old.position;

                old.SetParent(null);
                old.gameObject.SetActive(false);
                Destroy(old.gameObject);

                const bool alwaysVibrant = false;
                float start = Mathf.Lerp(0.05f, 0.78f, (float)rng.NextDouble());
                SpawnQuaterniusTree(root, pos, isPine, alwaysVibrant, start, catalog, "Nature" + (isPine ? "Pine_" : "Tree_") + idx);
                idx++;
            }
        }

        private void ReplaceBushes(Transform root, NatureAssetCatalog catalog)
        {
            if (catalog.bushes == null || catalog.bushes.Length == 0) return;
            List<Transform> snapshot = SnapshotChildren(root);
            int idx = 0;
            for (int i = 0; i < snapshot.Count; i++)
            {
                Transform old = snapshot[i];
                if (old == null || old.name.StartsWith("Nature", StringComparison.Ordinal)) continue;

                Vector3 pos = old.position;
                old.SetParent(null);
                old.gameObject.SetActive(false);
                Destroy(old.gameObject);

                float start = Mathf.Lerp(0.05f, 0.68f, (float)rng.NextDouble());
                SpawnQuaterniusBush(root, pos, start, catalog, "NatureBush_" + idx);
                idx++;
            }
        }

        private void ReplaceSmallFlora(Transform root, GameObject[] pool, string prefix, float height, float minStart, float maxStart, float pollutedScale)
        {
            if (pool == null || pool.Length == 0) return;
            List<Transform> snapshot = SnapshotChildren(root);
            int idx = 0;
            for (int i = 0; i < snapshot.Count; i++)
            {
                Transform old = snapshot[i];
                if (old == null || old.name.StartsWith("Nature", StringComparison.Ordinal)) continue;

                Vector3 pos = old.position;
                old.SetParent(null);
                old.gameObject.SetActive(false);
                Destroy(old.gameObject);

                GameObject prefab = Pick(pool);
                if (prefab == null) continue;

                GameObject instance = SpawnScaledModel(prefab, root, pos, height * Rand(0.88f, 1.18f));
                instance.name = prefix + idx;
                float start = Rand(minStart, maxStart);
                RestorationProp rp = instance.AddComponent<RestorationProp>();
                rp.Configure(start, Mathf.Min(1f, start + 0.25f), pollutedScale, 1f);
                rp.RefreshStagedPair(initialHealth);
                idx++;
            }
        }

        private GameObject SpawnQuaterniusTree(
            Transform parent,
            Vector3 pos,
            bool isPine,
            bool alwaysVibrant,
            float startAt,
            NatureAssetCatalog catalog,
            string objName,
            bool addCollider = true)
        {
            var holder = new GameObject(objName);
            holder.transform.SetParent(parent, false);
            holder.transform.position = pos;

            GameObject alivePrefab = PickTreePrefab(catalog, isPine);
            float height = isPine ? Rand(5.4f, 7.8f) : Rand(5.0f, 7.2f);
            float full = Mathf.Min(0.95f, startAt + 0.28f);

            RestorationProp rpAlive = null;
            if (alivePrefab != null)
            {
                GameObject alive = SpawnScaledModel(alivePrefab, holder.transform, pos, height);
                alive.name = "Alive";
                rpAlive = alive.AddComponent<RestorationProp>();
                if (alwaysVibrant)
                {
                    rpAlive.Configure(0f, 0.35f, 0.80f, 1.04f);
                }
                else
                {
                    rpAlive.Configure(startAt, full, 0f, 1f);
                }
            }

            RestorationProp rpDead = null;
            if (!alwaysVibrant && catalog.deadTrees != null && catalog.deadTrees.Length > 0)
            {
                GameObject deadPrefab = Pick(catalog.deadTrees);
                if (deadPrefab != null)
                {
                    GameObject dead = SpawnScaledModel(deadPrefab, holder.transform, pos, height * 0.85f);
                    dead.name = "Dead";
                    rpDead = dead.AddComponent<RestorationProp>();
                    rpDead.Configure(startAt, full, 1f, 0f);
                }
            }

            if (rpAlive != null) rpAlive.RefreshStagedPair(initialHealth);
            if (rpDead != null) rpDead.RefreshStagedPair(initialHealth);

            if (addCollider)
            {
                var col = holder.AddComponent<CapsuleCollider>();
                col.center = new Vector3(0f, 1.5f, 0f);
                col.radius = 0.38f;
                col.height = 3f;
            }

            blockedTrees.Add(pos);
            return holder;
        }

        private void SpawnQuaterniusBush(Transform parent, Vector3 pos, float startAt, NatureAssetCatalog catalog, string objName)
        {
            GameObject basePrefab = catalog.bushes != null && catalog.bushes.Length > 0 ? Pick(catalog.bushes) : null;
            GameObject flowerPrefab = catalog.flowerBushes != null && catalog.flowerBushes.Length > 0 ? Pick(catalog.flowerBushes) : null;
            if (basePrefab == null && flowerPrefab == null) return;

            var holder = new GameObject(objName);
            holder.transform.SetParent(parent, false);
            holder.transform.position = pos;

            float scaleH = Rand(1.15f, 1.55f);
            float full = Mathf.Min(0.95f, startAt + 0.26f);

            if (basePrefab != null)
            {
                GameObject bush = SpawnScaledModel(basePrefab, holder.transform, pos, scaleH);
                bush.name = "Bush";
                RestorationProp rpBush = bush.AddComponent<RestorationProp>();
                rpBush.Configure(startAt, full, 0.36f, 1f);
                rpBush.RefreshStagedPair(initialHealth);
            }

            if (flowerPrefab != null)
            {
                GameObject flowers = SpawnScaledModel(flowerPrefab, holder.transform, pos, scaleH * 1.04f);
                flowers.name = "BushFlowers";
                float flowerStart = Mathf.Clamp(startAt + 0.14f, 0.16f, 0.82f);
                RestorationProp rpFlowers = flowers.AddComponent<RestorationProp>();
                rpFlowers.Configure(flowerStart, Mathf.Min(1f, flowerStart + 0.24f), 0f, 1f);
                rpFlowers.RefreshStagedPair(initialHealth);
            }

            blockedBushes.Add(pos);
        }

        private GameObject PickTreePrefab(NatureAssetCatalog catalog, bool isPine)
        {
            if (isPine && catalog.pines != null && catalog.pines.Length > 0)
            {
                return Pick(catalog.pines);
            }

            bool hasTwisted = catalog.twistedTrees != null && catalog.twistedTrees.Length > 0;
            bool hasCommon = catalog.commonTrees != null && catalog.commonTrees.Length > 0;

            if (hasTwisted && (!hasCommon || rng.NextDouble() < 0.24))
            {
                return Pick(catalog.twistedTrees);
            }
            if (hasCommon) return Pick(catalog.commonTrees);
            if (hasTwisted) return Pick(catalog.twistedTrees);
            return catalog.pines != null && catalog.pines.Length > 0 ? Pick(catalog.pines) : null;
        }

        // ------------------------------------------------------------------ NIVEL 1: PARQUE CENTRAL (CANVA)

        private void EnrichLevel1Park(Transform park, NatureAssetCatalog catalog)
        {
            if (park != null && catalog != null && catalog.HasTrees)
            {
                Transform treesRoot = EnsureChildGroup(park, "Trees");
                PlantAdditionalTrees(treesRoot, catalog, 12, -35f, 35f, -35f, 35f, 0f, 0.08f, 0.72f);

                Transform bushesRoot = EnsureChildGroup(park, "Bushes");
                PlantAdditionalBushes(bushesRoot, catalog, 10, -35f, 35f, -35f, 35f);
            }

            if (park != null)
            {
                EnhanceFountain(park.Find("Fountain"), catalog);
                AddFountainFlankingFurniture(park);
            }

            BuildPlaygroundArea();
            BuildParkShopsArea();
        }

        private void EnhanceFountain(Transform fountain, NatureAssetCatalog catalog)
        {
            if (fountain == null) return;

            Material stoneMat = EcoFx.LitColor(UiKit.Hex("#9DA3A6"), 0.16f);
            AddStaticMeshPart(fountain, "UpperTierPillar", LowPolyMeshes.FrustumTris(0.18f, 0.12f, 0.52f, 8),
                stoneMat, new Vector3(0f, 1.55f, 0f), false);
            AddStaticMeshPart(fountain, "UpperBowl", LowPolyMeshes.FrustumTris(0.55f, 0.30f, 0.20f, 12),
                stoneMat, new Vector3(0f, 1.98f, 0f), false);
            AddStaticMeshPart(fountain, "Finial", LowPolyMeshes.FrustumTris(0.11f, 0.03f, 0.32f, 8),
                stoneMat, new Vector3(0f, 2.16f, 0f), false);

            // Chorros animados de agua cayendo hacia el estanque
            var sprayGo = new GameObject("FountainSprayParticles");
            sprayGo.transform.SetParent(fountain, false);
            sprayGo.transform.localPosition = new Vector3(0f, 2.48f, 0f);

            ParticleSystem ps = sprayGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.25f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
            main.gravityModifier = 0.85f;
            main.maxParticles = 140;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.75f, 0.94f, 1f, 0.92f),
                new Color(0.95f, 0.99f, 1f, 0.88f));

            var emission = ps.emission;
            emission.rateOverTime = Mathf.InverseLerp(0.16f, 0.95f, initialHealth) * 58f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 26f;
            shape.radius = 0.08f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.15f, 0f), new GradientAlphaKey(0.95f, 0.25f), new GradientAlphaKey(0f, 1f) });
            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            colOverLife.color = fade;

            var pr = sprayGo.GetComponent<ParticleSystemRenderer>();
            Shader spriteShader = Shader.Find("Sprites/Default");
            if (spriteShader != null)
            {
                var mat = new Material(spriteShader) { mainTexture = EcoFx.GetSoftDot() };
                ownedMaterials.Add(mat);
                pr.material = mat;
            }
            ps.Play();
            fountainSprays.Add(ps);

            // Anillo de jardín y flores alrededor de la fuente (como el Nivel 1 y 3 de Canva)
            var ringHolder = new GameObject("FountainGardenRing");
            ringHolder.transform.SetParent(fountain, false);
            RestorationProp ringRp = ringHolder.AddComponent<RestorationProp>();
            ringRp.Configure(0.04f, 0.55f, 0.45f, 1f);

            Mesh segMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(1.15f, 0.34f, 0.44f), true), "FountainPlanterSeg");
            Color deadPlanter = UiKit.Hex("#7D8276");
            Color cleanPlanter = UiKit.Hex("#3A8E4B");
            Color[] flowerColors =
            {
                UiKit.Hex("#F57DA6"),
                UiKit.Hex("#F7D44C"),
                UiKit.Hex("#FF9666"),
                UiKit.Hex("#7DBBF5")
            };

            const int segments = 12;
            for (int i = 0; i < segments; i++)
            {
                float angleDeg = i * (360f / segments);
                // Dejar una pequeña entrada abierta frente al camino sur (ángulo 180°) y norte (0°)
                if (i == 0 || i == 6) continue;

                float rad = angleDeg * Mathf.Deg2Rad;
                float r = 2.65f;
                Vector3 localPos = new Vector3(Mathf.Sin(rad) * r, 0.06f, Mathf.Cos(rad) * r);
                Quaternion rot = Quaternion.Euler(0f, angleDeg, 0f);

                MeshRenderer segMr = AddMeshPart(ringHolder.transform, "HedgeSeg_" + i, segMesh, deadPlanter, localPos, rot, Vector3.one, false);
                ringRp.AddPart(segMr, deadPlanter, cleanPlanter);

                if (catalog != null && catalog.flowers != null && catalog.flowers.Length > 0 && i % 2 == 1)
                {
                    Vector3 worldSpot = fountain.TransformPoint(localPos + new Vector3(0f, 0.28f, 0f));
                    GameObject flower = SpawnScaledModel(Pick(catalog.flowers), ringHolder.transform, worldSpot, 0.42f);
                    flower.name = "RingFlower_" + i;
                }
                else
                {
                    Mesh tuftMesh = TrackMesh(LowPolyMeshes.IcosphereTris(0.16f, 0, 0.14f, 300 + i), "RingBlossom");
                    Color c = flowerColors[i % flowerColors.Length];
                    MeshRenderer fMr = AddMeshPart(ringHolder.transform, "Blossom_" + i, tuftMesh, deadPlanter,
                        localPos + new Vector3(0f, 0.36f, 0f), Quaternion.identity, Vector3.one, false);
                    ringRp.AddPart(fMr, deadPlanter, c);
                }
            }
            ringRp.RefreshStagedPair(initialHealth);
        }

        private void AddFountainFlankingFurniture(Transform park)
        {
            Vector3[] lampSpots = { new Vector3(-3.8f, 0f, 24.4f), new Vector3(3.8f, 0f, 24.4f) };
            for (int i = 0; i < lampSpots.Length; i++)
            {
                if (!IsFurnitureSpotClear(lampSpots[i], 1.6f)) continue;
                SpawnCanvaLamp(park, lampSpots[i], "CanvaLamp_" + i);
            }

            Vector3[] benchSpots = { new Vector3(-3.9f, 0f, 20.6f), new Vector3(3.9f, 0f, 20.6f) };
            float[] benchYaws = { 90f, 270f };
            for (int i = 0; i < benchSpots.Length; i++)
            {
                if (!IsFurnitureSpotClear(benchSpots[i], 1.8f)) continue;
                SpawnCanvaBench(park, benchSpots[i], benchYaws[i], "CanvaBench_" + i);
            }
        }

        // ------------------------------------------------------------------ NIVEL 2: RIBERA DEL RÍO MANTARO (CANVA + VIDA)

        private void EnrichLevel2River(Transform park, NatureAssetCatalog catalog)
        {
            if (park != null && catalog != null && catalog.HasTrees)
            {
                Transform treesRoot = EnsureChildGroup(park, "Trees");
                // Franja densa en la ribera norte (z: -17.5 a -11.5)
                PlantAdditionalTrees(treesRoot, catalog, 16, -34.5f, 34.5f, -17.4f, -11.4f, 0f, 0.05f, 0.68f);
                // Franja en la ribera sur (z: -35.8 a -30.5)
                PlantAdditionalTrees(treesRoot, catalog, 10, -34.5f, 34.5f, -35.6f, -30.6f, 0f, 0.06f, 0.70f);
                // Resto del parque norte/oeste/este para hacerlo mucho más frondoso y vivo
                PlantAdditionalTrees(treesRoot, catalog, 12, -34.5f, 34.5f, -10.5f, 34.5f, 0f, 0.08f, 0.74f);

                Transform bushesRoot = EnsureChildGroup(park, "Bushes");
                PlantAdditionalBushes(bushesRoot, catalog, 16, -34.5f, 34.5f, -17.8f, -13.0f);
                PlantAdditionalBushes(bushesRoot, catalog, 10, -34.5f, 34.5f, -35.2f, -30.4f);

                // Helechos y flores ribereñas junto al agua
                GameObject[] riverFlora = CombineArrays(catalog.ferns, CombineArrays(catalog.flowers, catalog.grass));
                PlantRiverbankFlora(EnsureChildGroup(park, "Grass"), riverFlora, 34);
            }

            // Paisaje 360° del valle del Mantaro (montañas cercanas, colinas verdes, arboleda, casitas y mirador)
            BuildLevel2ValleyBackdrop(catalog);

            BuildRiversideFence();
            BuildAndeanRiverVillage(catalog);
            UpgradeRiverWaterColor();
        }

        private void BuildRiversideFence()
        {
            var fenceRoot = new GameObject("RiversideFence");
            fenceRoot.transform.SetParent(scenicRoot, false);
            RestorationProp rp = fenceRoot.AddComponent<RestorationProp>();
            rp.Configure(0.05f, 0.55f, 1f, 1f);

            Color deadWood = UiKit.Hex("#78756E");
            Color postWood = UiKit.Hex("#7C5332");
            Color railWood = UiKit.Hex("#9B6B43");
            Color capWood = UiKit.Hex("#B08052");

            Mesh postMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.14f, 1.02f, 0.14f), true), "FencePost");
            Mesh cornerMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.22f, 1.24f, 0.22f), true), "FenceCornerPost");
            Mesh capMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.24f, 0.08f, 0.24f), true), "FenceCap");

            float[] bankZs = { -19.3f, -28.7f };
            float[][] xSpans =
            {
                new[] { -36.4f, -3.3f },
                new[] { 3.3f, 36.4f }
            };

            int segIdx = 0;
            for (int b = 0; b < bankZs.Length; b++)
            {
                float z = bankZs[b];
                for (int s = 0; s < xSpans.Length; s++)
                {
                    float xStart = xSpans[s][0];
                    float xEnd = xSpans[s][1];
                    float spanLen = xEnd - xStart;
                    float midX = (xStart + xEnd) * 0.5f;

                    Mesh railMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(spanLen, 0.085f, 0.075f), true), "FenceRail_" + segIdx);
                    MeshRenderer rTop = AddMeshPart(fenceRoot.transform, "RailTop_" + segIdx, railMesh, deadWood,
                        new Vector3(midX, 0.84f, z), Quaternion.identity, Vector3.one, false);
                    MeshRenderer rBot = AddMeshPart(fenceRoot.transform, "RailBot_" + segIdx, railMesh, deadWood,
                        new Vector3(midX, 0.44f, z), Quaternion.identity, Vector3.one, false);
                    rp.AddPart(rTop, deadWood, railWood);
                    rp.AddPart(rBot, deadWood, railWood);

                    int posts = Mathf.Max(2, Mathf.RoundToInt(spanLen / 2.6f) + 1);
                    for (int p = 0; p < posts; p++)
                    {
                        float px = Mathf.Lerp(xStart, xEnd, (float)p / (posts - 1));
                        bool isBridgeCorner = Mathf.Abs(Mathf.Abs(px) - 3.3f) < 0.2f;
                        Mesh pMesh = isBridgeCorner ? cornerMesh : postMesh;
                        MeshRenderer pMr = AddMeshPart(fenceRoot.transform, "Post_" + segIdx + "_" + p, pMesh, deadWood,
                            new Vector3(px, 0f, z), Quaternion.identity, Vector3.one, false);
                        rp.AddPart(pMr, deadWood, postWood);

                        if (isBridgeCorner)
                        {
                            MeshRenderer cMr = AddMeshPart(fenceRoot.transform, "Cap_" + segIdx + "_" + p, capMesh, deadWood,
                                new Vector3(px, 1.24f, z), Quaternion.identity, Vector3.one, false);
                            rp.AddPart(cMr, deadWood, capWood);
                        }
                    }
                    segIdx++;
                }
            }

            rp.RefreshStagedPair(initialHealth);
        }

        private void BuildAndeanRiverVillage(NatureAssetCatalog catalog)
        {
            var village = new GameObject("MantaroVillage");
            village.transform.SetParent(scenicRoot, false);
            RestorationProp rp = village.AddComponent<RestorationProp>();
            rp.Configure(0.05f, 0.70f, 1f, 1f);

            Color deadWall = UiKit.Hex("#8B8E90");
            Color deadRoof = UiKit.Hex("#6C6A68");
            Color terracotta = UiKit.Hex("#B8583E");
            Color slateRoof = UiKit.Hex("#4B6787");
            Color windowGlow = UiKit.Hex("#FFE6A6");
            Color[] walls = { UiKit.Hex("#F2EADF"), UiKit.Hex("#E7D6B5"), UiKit.Hex("#D5E1E8"), UiKit.Hex("#EFE0D0") };

            Vector3[] housePos =
            {
                new Vector3(11f, 0f, -52f),
                new Vector3(16.5f, 0f, -55f),
                new Vector3(22.5f, 0f, -51.5f),
                new Vector3(28f, 0f, -54.5f),
                new Vector3(33.5f, 0f, -52.5f),
                new Vector3(19.5f, 0f, -59.5f),
                new Vector3(26f, 0f, -59f)
            };

            for (int i = 0; i < housePos.Length; i++)
            {
                float w = i == 3 ? 5.2f : Rand(3.8f, 5.4f);
                float d = Rand(3.4f, 4.6f);
                float h = i == 3 ? 6.4f : Rand(3.2f, 5.0f);

                var house = new GameObject("Cottage_" + i);
                house.transform.SetParent(village.transform, false);
                house.transform.position = housePos[i];
                house.transform.rotation = Quaternion.Euler(0f, Rand(-14f, 14f), 0f);

                Mesh bodyMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(w, h, d), true), "VillageBody_" + i);
                Mesh roofMesh = TrackMesh(LowPolyMeshes.FrustumTris(Mathf.Max(w, d) * 0.78f, 0f, 2.2f, 4), "VillageRoof_" + i);
                Mesh winMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.85f, 1.05f, 0.12f), false), "VillageWin_" + i);

                MeshRenderer bodyMr = AddMeshPart(house.transform, "Wall", bodyMesh, deadWall, Vector3.zero, Quaternion.identity, Vector3.one, false);
                Color roofCol = i % 3 == 2 ? slateRoof : terracotta;
                MeshRenderer roofMr = AddMeshPart(house.transform, "Roof", roofMesh, deadRoof, new Vector3(0f, h, 0f), Quaternion.Euler(0f, 45f, 0f), Vector3.one, false);
                MeshRenderer winMr = AddMeshPart(house.transform, "Window", winMesh, deadRoof, new Vector3(0f, h * 0.56f, d * 0.5f + 0.02f), Quaternion.identity, Vector3.one, false);

                rp.AddPart(bodyMr, deadWall, walls[i % walls.Length]);
                rp.AddPart(roofMr, deadRoof, roofCol);
                rp.AddPart(winMr, deadRoof, windowGlow);

                if (i == 3)
                {
                    Mesh crossV = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.2f, 1.2f, 0.2f), true), "ChapelCrossV");
                    Mesh crossH = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.75f, 0.2f, 0.2f), true), "ChapelCrossH");
                    AddMeshPart(house.transform, "CrossV", crossV, UiKit.Hex("#E7C66B"), new Vector3(0f, h + 2.0f, 0f), Quaternion.identity, Vector3.one, false);
                    AddMeshPart(house.transform, "CrossH", crossH, UiKit.Hex("#E7C66B"), new Vector3(0f, h + 2.65f, 0f), Quaternion.identity, Vector3.one, false);
                }
            }

            if (catalog != null && catalog.commonTrees != null && catalog.commonTrees.Length > 0)
            {
                for (int i = 0; i < 6; i++)
                {
                    Vector3 treePos = new Vector3(9f + i * 5.3f, 0f, -49f - (i % 2) * 3.5f);
                    SpawnQuaterniusTree(scenicRoot, treePos, i % 3 == 1, false, Rand(0.15f, 0.72f), catalog, "VillageTree_" + i, false);
                }
            }

            rp.RefreshStagedPair(initialHealth);
        }

        private void UpgradeRiverWaterColor()
        {
            GameObject extras = FindRootObject("LevelExtras");
            if (extras == null) return;
            Transform riverGroup = extras.transform.Find("River");
            if (riverGroup == null) return;

            Transform waterTf = riverGroup.Find("River");
            if (waterTf == null) waterTf = riverGroup.Find("Water");
            if (waterTf == null) return;

            MeshRenderer mr = waterTf.GetComponent<MeshRenderer>();
            RestorationProp rp = waterTf.GetComponent<RestorationProp>();
            if (mr != null && rp != null)
            {
                rp.ReplacePartColors(mr, UiKit.Hex("#6B5A3C"), UiKit.Hex("#2C96DC"));
                rp.RefreshStagedPair(initialHealth);
            }
        }

        // ------------------------------------------------------------------ NIVEL 3: PLAZA Y MERCADO (CANVA)

        private void EnrichLevel3Market(Transform park, NatureAssetCatalog catalog)
        {
            if (park != null)
            {
                EnhanceFountain(park.Find("Fountain"), catalog);
            }

            UpgradeMarketStalls();
            BuildColonialChurchBackdrop();
        }

        private void UpgradeMarketStalls()
        {
            GameObject extras = FindRootObject("LevelExtras");
            Transform market = extras != null ? extras.transform.Find("Market") : null;
            if (market == null)
            {
                GameObject marketGo = FindRootObject("Market");
                if (marketGo != null) market = marketGo.transform;
            }
            if (market == null) return;

            Texture2D stripeTex = BuildStripedTexture("CanvaAwningStripes", UiKit.Hex("#20944F"), UiKit.Hex("#F8FAF4"));
            Material stripeMat = CreateTexturedLitMaterial("MarketStripedAwning", stripeTex, 0.16f);
            Mesh stripedAwningMesh = CreateBoxWithPlanarStripesMesh(new Vector3(3.1f, 0.1f, 2f), true, 4.5f);

            Mesh crateMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.86f, 0.44f, 0.48f), true), "MarketProduceBox");
            Mesh produceMesh = TrackMesh(LowPolyMeshes.IcosphereTris(0.15f, 0, 0.16f, 512), "MarketProduceItem");
            Color deadCrate = UiKit.Hex("#7D7465");
            Color cleanCrate = UiKit.Hex("#9B6E43");
            Color deadProduce = UiKit.Hex("#757360");
            Color[] freshProduce =
            {
                UiKit.Hex("#42A84B"),
                UiKit.Hex("#F08A24"),
                UiKit.Hex("#D93B3B"),
                UiKit.Hex("#F2C94C")
            };

            int stallIdx = 0;
            for (int i = 0; i < market.childCount; i++)
            {
                Transform stall = market.GetChild(i);
                if (stall == null || !stall.name.StartsWith("Stall_", StringComparison.Ordinal)) continue;

                RestorationProp stallRp = stall.GetComponent<RestorationProp>();
                Transform awning = stall.Find("Awning");
                if (awning != null)
                {
                    MeshFilter mf = awning.GetComponent<MeshFilter>();
                    if (mf != null) mf.sharedMesh = stripedAwningMesh;

                    MeshRenderer mr = awning.GetComponent<MeshRenderer>();
                    if (mr != null)
                    {
                        mr.sharedMaterial = stripeMat;
                        if (stallRp != null)
                        {
                            stallRp.ReplacePartColors(mr, UiKit.Hex("#99A19E"), Color.white);
                        }
                    }
                }

                // Dos cajones frontales rebosantes de frutas y verduras (sin superponerse con Goods0..4)
                float[] trayXs = { -0.68f, 0.68f };
                for (int c = 0; c < trayXs.Length; c++)
                {
                    float lx = trayXs[c];
                    MeshRenderer boxMr = AddMeshPart(stall, "FrontProduceCrate_" + c, crateMesh, deadCrate,
                        new Vector3(lx, 0f, 1.04f), Quaternion.identity, Vector3.one, false);
                    if (stallRp != null) stallRp.AddPart(boxMr, deadCrate, cleanCrate);

                    Color heapColor = freshProduce[(stallIdx + c) % freshProduce.Length];
                    for (int p = 0; p < 4; p++)
                    {
                        float ox = ((p % 2) - 0.5f) * 0.28f;
                        float oz = (p / 2 - 0.5f) * 0.14f;
                        Vector3 pPos = new Vector3(lx + ox, 0.44f, 1.04f + oz);
                        MeshRenderer fruitMr = AddMeshPart(stall, "ProduceHeap_" + c + "_" + p, produceMesh, deadProduce,
                            pPos, Quaternion.identity, Vector3.one, false);
                        if (stallRp != null) stallRp.AddPart(fruitMr, deadProduce, heapColor);
                    }
                }

                if (stallRp != null) stallRp.RefreshStagedPair(initialHealth);
                stallIdx++;
            }
        }

        private void BuildColonialChurchBackdrop()
        {
            var backdrop = new GameObject("ColonialPlazaBackdrop");
            backdrop.transform.SetParent(scenicRoot, false);
            RestorationProp rp = backdrop.AddComponent<RestorationProp>();
            rp.Configure(0.05f, 0.70f, 1f, 1f);

            Color deadStucco = UiKit.Hex("#9B9C96");
            Color deadRoof = UiKit.Hex("#6C6A68");
            Color deadTrim = UiKit.Hex("#7E7A72");
            Color cleanStucco = UiKit.Hex("#F2E8D5");
            Color terracotta = UiKit.Hex("#B8573B");
            Color domeBlue = UiKit.Hex("#4B7DA6");
            Color darkWood = UiKit.Hex("#4B3122");
            Color goldStone = UiKit.Hex("#E8C466");
            Color roseGlass = UiKit.Hex("#5886B0");

            // Iglesia Colonial centrada detrás de la plaza (z = 45, mirando hacia el sur)
            var church = new GameObject("HuancayoCathedral");
            church.transform.SetParent(backdrop.transform, false);
            church.transform.position = new Vector3(0f, 0f, 45.5f);
            church.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            Mesh naveMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(11.6f, 10.6f, 8.6f), true), "ChurchNave");
            Mesh pedimentMesh = TrackMesh(LowPolyMeshes.FrustumTris(6.4f, 0f, 3.4f, 4), "ChurchPediment");
            Mesh doorMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(3.0f, 4.4f, 0.45f), true), "ChurchPortal");
            Mesh roseMesh = TrackMesh(LowPolyMeshes.IcosphereTris(1.15f, 1, 0.04f, 17), "ChurchRoseWindow");

            rp.AddPart(AddMeshPart(church.transform, "Nave", naveMesh, deadStucco, Vector3.zero, Quaternion.identity, Vector3.one, false), deadStucco, cleanStucco);
            rp.AddPart(AddMeshPart(church.transform, "Pediment", pedimentMesh, deadRoof, new Vector3(0f, 10.6f, 0f), Quaternion.Euler(0f, 45f, 0f), Vector3.one, false), deadRoof, terracotta);
            rp.AddPart(AddMeshPart(church.transform, "Portal", doorMesh, deadTrim, new Vector3(0f, 0f, 4.25f), Quaternion.identity, Vector3.one, false), deadTrim, darkWood);
            rp.AddPart(AddMeshPart(church.transform, "RoseWindow", roseMesh, deadTrim, new Vector3(0f, 7.6f, 4.22f), Quaternion.identity, new Vector3(1f, 1f, 0.2f), false), deadTrim, roseGlass);

            Mesh mainCrossV = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.32f, 2.0f, 0.32f), true), "ChurchCrossV");
            Mesh mainCrossH = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(1.2f, 0.32f, 0.32f), true), "ChurchCrossH");
            rp.AddPart(AddMeshPart(church.transform, "MainCrossV", mainCrossV, deadTrim, new Vector3(0f, 13.7f, 0f), Quaternion.identity, Vector3.one, false), deadTrim, goldStone);
            rp.AddPart(AddMeshPart(church.transform, "MainCrossH", mainCrossH, deadTrim, new Vector3(0f, 14.95f, 0f), Quaternion.identity, Vector3.one, false), deadTrim, goldStone);

            // Dos campanarios simétricos con cúpulas celestes
            Mesh towerMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(3.8f, 14.2f, 3.8f), true), "BellTower");
            Mesh belfryArchMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(1.4f, 2.5f, 0.3f), true), "BelfryArch");
            Mesh domeMesh = TrackMesh(LowPolyMeshes.IcosphereTris(1.9f, 1, 0.05f, 99), "TowerDome");
            Mesh miniCrossV = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.22f, 1.3f, 0.22f), true), "TowerCrossV");
            Mesh miniCrossH = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.8f, 0.22f, 0.22f), true), "TowerCrossH");

            float[] towerXs = { -7.2f, 7.2f };
            for (int t = 0; t < towerXs.Length; t++)
            {
                float tx = towerXs[t];
                rp.AddPart(AddMeshPart(church.transform, "Tower_" + t, towerMesh, deadStucco, new Vector3(tx, 0f, 0.4f), Quaternion.identity, Vector3.one, false), deadStucco, cleanStucco);
                rp.AddPart(AddMeshPart(church.transform, "Belfry_" + t, belfryArchMesh, deadTrim, new Vector3(tx, 10.6f, 2.25f), Quaternion.identity, Vector3.one, false), deadTrim, UiKit.Hex("#363A40"));
                rp.AddPart(AddMeshPart(church.transform, "Dome_" + t, domeMesh, deadRoof, new Vector3(tx, 14.3f, 0.4f), Quaternion.identity, new Vector3(1f, 0.9f, 1f), false), deadRoof, domeBlue);
                rp.AddPart(AddMeshPart(church.transform, "TCrossV_" + t, miniCrossV, deadTrim, new Vector3(tx, 15.9f, 0.4f), Quaternion.identity, Vector3.one, false), deadTrim, goldStone);
                rp.AddPart(AddMeshPart(church.transform, "TCrossH_" + t, miniCrossH, deadTrim, new Vector3(tx, 16.6f, 0.4f), Quaternion.identity, Vector3.one, false), deadTrim, goldStone);
            }

            // Dos casonas coloniales laterales con portales y balcones de madera
            float[] wingXs = { -18.5f, 18.5f };
            Color[] wingColors = { UiKit.Hex("#E7D0A7"), UiKit.Hex("#C9DCE8") };
            Mesh wingBodyMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(12.5f, 8.2f, 7.2f), true), "ColonialWingBody");
            Mesh wingRoofMesh = TrackMesh(LowPolyMeshes.FrustumTris(8.8f, 0f, 2.6f, 4), "ColonialWingRoof");
            Mesh balconyMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(10.8f, 0.95f, 0.65f), true), "ColonialBalcony");
            Mesh archMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(2.2f, 3.0f, 0.25f), true), "ColonialArch");
            Mesh winMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(1.1f, 1.5f, 0.18f), false), "ColonialWindow");

            for (int w = 0; w < wingXs.Length; w++)
            {
                var wing = new GameObject("ColonialTownhouse_" + w);
                wing.transform.SetParent(backdrop.transform, false);
                wing.transform.position = new Vector3(wingXs[w], 0f, 46.2f);
                wing.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

                rp.AddPart(AddMeshPart(wing.transform, "Wall", wingBodyMesh, deadStucco, Vector3.zero, Quaternion.identity, Vector3.one, false), deadStucco, wingColors[w]);
                rp.AddPart(AddMeshPart(wing.transform, "Roof", wingRoofMesh, deadRoof, new Vector3(0f, 8.2f, 0f), Quaternion.Euler(0f, 45f, 0f), Vector3.one, false), deadRoof, terracotta);
                rp.AddPart(AddMeshPart(wing.transform, "Balcony", balconyMesh, deadTrim, new Vector3(0f, 4.1f, 3.7f), Quaternion.identity, Vector3.one, false), deadTrim, darkWood);

                for (int a = -1; a <= 1; a++)
                {
                    float ax = a * 3.6f;
                    rp.AddPart(AddMeshPart(wing.transform, "Arch_" + (a + 1), archMesh, deadTrim, new Vector3(ax, 0f, 3.58f), Quaternion.identity, Vector3.one, false), deadTrim, UiKit.Hex("#35393E"));
                    rp.AddPart(AddMeshPart(wing.transform, "Win_" + (a + 1), winMesh, deadTrim, new Vector3(ax, 6.2f, 3.58f), Quaternion.identity, Vector3.one, false), deadTrim, UiKit.Hex("#FFE4A3"));
                }
            }

            rp.RefreshStagedPair(initialHealth);
        }

        // ------------------------------------------------------------------ PLANTACIÓN SEGURA DE ÁRBOLES Y FLORA EXTRA

        private void PlantAdditionalTrees(
            Transform treesRoot,
            NatureAssetCatalog catalog,
            int count,
            float minX,
            float maxX,
            float minZ,
            float maxZ,
            float vibrantChance,
            float minStart,
            float maxStart)
        {
            for (int i = 0; i < count; i++)
            {
                if (!TryFindClearSpot(minX, maxX, minZ, maxZ, 3.3f, 2.7f, true, out Vector3 spot)) continue;
                bool isPine = rng.NextDouble() < 0.30;
                bool vibrant = rng.NextDouble() < vibrantChance;
                float start = Rand(minStart, maxStart);
                SpawnQuaterniusTree(treesRoot, spot, isPine, vibrant, start, catalog, "NatureTreeExtra_" + createdCount++);
            }
        }

        private void PlantAdditionalBushes(
            Transform bushesRoot,
            NatureAssetCatalog catalog,
            int count,
            float minX,
            float maxX,
            float minZ,
            float maxZ)
        {
            for (int i = 0; i < count; i++)
            {
                if (!TryFindClearSpot(minX, maxX, minZ, maxZ, 1.9f, 1.9f, false, out Vector3 spot)) continue;
                float start = Rand(0.06f, 0.58f);
                SpawnQuaterniusBush(bushesRoot, spot, start, catalog, "NatureBushExtra_" + createdCount++);
            }
        }

        private void PlantRiverbankFlora(Transform grassRoot, GameObject[] pool, int count)
        {
            if (pool == null || pool.Length == 0) return;

            for (int i = 0; i < count; i++)
            {
                bool north = i % 2 == 0;
                float minZ = north ? -18.4f : -31.8f;
                float maxZ = north ? -15.8f : -29.6f;

                for (int attempt = 0; attempt < 20; attempt++)
                {
                    float x = Rand(-35f, 35f);
                    if (Mathf.Abs(x) < 3.6f) continue; // puente libre
                    float z = Rand(minZ, maxZ);
                    Vector3 spot = new Vector3(x, 0f, z);
                    if (IsNearAny(spot, blockedTrash, 1.3f) || IsNearAny(spot, blockedBins, 2.6f)) continue;

                    GameObject prefab = Pick(pool);
                    if (prefab == null) break;
                    GameObject item = SpawnScaledModel(prefab, grassRoot, spot, Rand(0.55f, 0.95f));
                    item.name = "NatureRiverFlora_" + createdCount++;
                    float start = Rand(0.04f, 0.56f);
                    RestorationProp rp = item.AddComponent<RestorationProp>();
                    rp.Configure(start, Mathf.Min(1f, start + 0.25f), 0.12f, 1f);
                    rp.RefreshStagedPair(initialHealth);
                    break;
                }
            }
        }

        private void BuildLevel2ValleyBackdrop(NatureAssetCatalog catalog)
        {
            var backdrop = new GameObject("MantaroValleyBackdrop");
            backdrop.transform.SetParent(scenicRoot, false);

            RestorationProp rp = backdrop.AddComponent<RestorationProp>();
            rp.Configure(0.05f, 0.72f, 1f, 1f);

            Color deadHill = UiKit.Hex("#6F756C");
            Color[] cleanHills = { UiKit.Hex("#5B8D54"), UiKit.Hex("#6C9D5E"), UiKit.Hex("#4E7D4A") };
            Color deadPeak = UiKit.Hex("#737873");
            Color cleanPeak = UiKit.Hex("#668A5C");
            Color deadSnow = UiKit.Hex("#CBD0CE");
            Color cleanSnow = UiKit.Hex("#F4F7FA");

            // 1. Colinas verdes y cordillera andina más cercana en 360°
            const int hillCount = 16;
            for (int i = 0; i < hillCount; i++)
            {
                float angle = (i / (float)hillCount) * Mathf.PI * 2f + Rand(-0.08f, 0.08f);
                float r = Rand(74f, 88f);
                Vector3 pos = new Vector3(Mathf.Cos(angle) * r, -1.5f, Mathf.Sin(angle) * r);
                Mesh hillMesh = TrackMesh(LowPolyMeshes.IcosphereTris(22f, 1, 0.14f, 700 + i), "ValleyFoothill_" + i);
                MeshRenderer hMr = AddMeshPart(backdrop.transform, "Foothill_" + i, hillMesh, deadHill,
                    pos, Quaternion.Euler(0f, Rand(0f, 360f), 0f), new Vector3(1.35f, Rand(0.45f, 0.75f), 1.0f), false);
                rp.AddPart(hMr, deadHill, cleanHills[i % cleanHills.Length]);
            }

            const int peakCount = 14;
            for (int i = 0; i < peakCount; i++)
            {
                float angle = (i / (float)peakCount) * Mathf.PI * 2f + Rand(-0.07f, 0.07f);
                float r = Rand(94f, 114f);
                float baseR = Rand(24f, 36f);
                float h = Rand(28f, 52f);
                Vector3 pos = new Vector3(Mathf.Cos(angle) * r, -1f, Mathf.Sin(angle) * r);

                var peak = new GameObject("CordilleraPeak_" + i);
                peak.transform.SetParent(backdrop.transform, false);
                peak.transform.position = pos;
                peak.transform.rotation = Quaternion.Euler(0f, Rand(0f, 360f), 0f);

                Mesh bodyMesh = TrackMesh(LowPolyMeshes.FrustumTris(baseR, 0f, h, 6), "ValleyPeakBody_" + i);
                Mesh snowMesh = TrackMesh(LowPolyMeshes.FrustumTris(baseR * 0.34f, 0f, h * 0.33f, 6), "ValleyPeakSnow_" + i);
                MeshRenderer bMr = AddMeshPart(peak.transform, "Rock", bodyMesh, deadPeak, Vector3.zero, Quaternion.identity, Vector3.one, false);
                MeshRenderer sMr = AddMeshPart(peak.transform, "SnowCap", snowMesh, deadSnow, new Vector3(0f, h * 0.67f, 0f), Quaternion.identity, Vector3.one, false);
                rp.AddPart(bMr, deadPeak, cleanPeak);
                rp.AddPart(sMr, deadSnow, cleanSnow);
            }

            // 2. Cinturón 360° de árboles Quaternius fuera de los 4 setos
            if (catalog != null && catalog.HasTrees)
            {
                var forest = new GameObject("ValleyPerimeterForest");
                forest.transform.SetParent(scenicRoot, false);

                // Norte (z: 41.5..50)
                for (int i = 0; i < 10; i++)
                {
                    float x = Mathf.Lerp(-44f, 44f, i / 9f) + Rand(-1.4f, 1.4f);
                    SpawnQuaterniusTree(forest.transform, new Vector3(x, 0f, Rand(41.5f, 50f)), i % 3 == 1, false, Rand(0.06f, 0.70f), catalog, "ValleyTreeN_" + i, false);
                }
                // Sur (z: -50..-40.5, dejando libre MantaroVillage x: 6..37)
                for (int i = 0; i < 10; i++)
                {
                    float x = Mathf.Lerp(-44f, 44f, i / 9f) + Rand(-1.4f, 1.4f);
                    if (x > 6f && x < 37f) x = i % 2 == 0 ? Rand(-44f, 4f) : Rand(38f, 46f);
                    SpawnQuaterniusTree(forest.transform, new Vector3(x, 0f, Rand(-50f, -40.5f)), i % 3 == 0, false, Rand(0.08f, 0.72f), catalog, "ValleyTreeS_" + i, false);
                }
                // Este y Oeste (evitando corredor del río z: -29..-19)
                for (int i = 0; i < 8; i++)
                {
                    float z = Mathf.Lerp(-37f, 37f, i / 7f) + Rand(-1.2f, 1.2f);
                    if (z >= -29.5f && z <= -18.5f) z = z < -24f ? -33f : -15f;
                    SpawnQuaterniusTree(forest.transform, new Vector3(Rand(41.5f, 50f), 0f, z), i % 2 == 0, false, Rand(0.06f, 0.72f), catalog, "ValleyTreeE_" + i, false);
                    SpawnQuaterniusTree(forest.transform, new Vector3(Rand(-50f, -41.5f), 0f, z), i % 2 == 1, false, Rand(0.06f, 0.72f), catalog, "ValleyTreeW_" + i, false);
                }
            }

            // 3. Caseríos del valle (Norte, Este y Oeste), capilla andina y mirador ribereño
            Color deadWall = UiKit.Hex("#8B8E90");
            Color deadRoof = UiKit.Hex("#6C6A68");
            Color[] cleanWalls = { UiKit.Hex("#F2EADF"), UiKit.Hex("#E7D6B5"), UiKit.Hex("#D5E1E8"), UiKit.Hex("#E9C9A8") };
            Color cleanTerracotta = UiKit.Hex("#B8583E");
            Color cleanSlate = UiKit.Hex("#4B6787");
            Color cleanWin = UiKit.Hex("#FFE6A6");

            var valleyHouseSpots = new List<Vector3>();
            // Norte frente al parque (visible directo por Path_Z)
            float[] northXs = { -32f, -18f, -6f, 8f, 20f, 32f };
            for (int i = 0; i < northXs.Length; i++)
            {
                valleyHouseSpots.Add(new Vector3(northXs[i], 0f, Rand(54f, 64f)));
            }
            // Este y Oeste (fuera del cauce del río)
            float[] sideZs = { -36f, -12f, 4f, 20f, 36f };
            for (int i = 0; i < sideZs.Length; i++)
            {
                valleyHouseSpots.Add(new Vector3(Rand(54f, 65f), 0f, sideZs[i]));
                valleyHouseSpots.Add(new Vector3(Rand(-65f, -54f), 0f, sideZs[i]));
            }

            for (int i = 0; i < valleyHouseSpots.Count; i++)
            {
                Vector3 pos = valleyHouseSpots[i];
                float w = Rand(4.6f, 7.2f);
                float d = Rand(4.2f, 6.2f);
                float h = Rand(4.0f, 7.4f);

                var house = new GameObject("ValleyHouse_" + i);
                house.transform.SetParent(backdrop.transform, false);
                house.transform.position = pos;
                house.transform.rotation = Quaternion.LookRotation(-new Vector3(pos.x, 0f, pos.z).normalized);

                Mesh bMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(w, h, d), true), "VHouseBody_" + i);
                Mesh rMesh = TrackMesh(LowPolyMeshes.FrustumTris(Mathf.Max(w, d) * 0.78f, 0f, 2.3f, 4), "VHouseRoof_" + i);
                Mesh wMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.95f, 1.25f, 0.12f), false), "VHouseWin_" + i);

                MeshRenderer wMr = AddMeshPart(house.transform, "Wall", bMesh, deadWall, Vector3.zero, Quaternion.identity, Vector3.one, false);
                MeshRenderer rMr = AddMeshPart(house.transform, "Roof", rMesh, deadRoof, new Vector3(0f, h, 0f), Quaternion.Euler(0f, 45f, 0f), Vector3.one, false);
                MeshRenderer gMr = AddMeshPart(house.transform, "Win", wMesh, deadRoof, new Vector3(0f, h * 0.56f, d * 0.5f + 0.03f), Quaternion.identity, Vector3.one, false);

                rp.AddPart(wMr, deadWall, cleanWalls[i % cleanWalls.Length]);
                rp.AddPart(rMr, deadRoof, i % 4 == 0 ? cleanSlate : cleanTerracotta);
                rp.AddPart(gMr, deadRoof, cleanWin);
            }

            // Capilla andina en el horizonte noroeste
            var chapel = new GameObject("NorthValleyChapel");
            chapel.transform.SetParent(backdrop.transform, false);
            chapel.transform.position = new Vector3(-25f, 0f, 55f);
            chapel.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            Mesh chBody = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(6.2f, 6.8f, 5.4f), true), "NChapelBody");
            Mesh chRoof = TrackMesh(LowPolyMeshes.FrustumTris(4.8f, 0f, 2.8f, 4), "NChapelRoof");
            Mesh chCrossV = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.24f, 1.5f, 0.24f), true), "NChapelCrossV");
            Mesh chCrossH = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.9f, 0.24f, 0.24f), true), "NChapelCrossH");
            rp.AddPart(AddMeshPart(chapel.transform, "Wall", chBody, deadWall, Vector3.zero, Quaternion.identity, Vector3.one, false), deadWall, UiKit.Hex("#F4EBDC"));
            rp.AddPart(AddMeshPart(chapel.transform, "Roof", chRoof, deadRoof, new Vector3(0f, 6.8f, 0f), Quaternion.Euler(0f, 45f, 0f), Vector3.one, false), deadRoof, cleanTerracotta);
            rp.AddPart(AddMeshPart(chapel.transform, "CrossV", chCrossV, deadRoof, new Vector3(0f, 9.3f, 0f), Quaternion.identity, Vector3.one, false), deadRoof, UiKit.Hex("#E7C66B"));
            rp.AddPart(AddMeshPart(chapel.transform, "CrossH", chCrossH, deadRoof, new Vector3(0f, 10.1f, 0f), Quaternion.identity, Vector3.one, false), deadRoof, UiKit.Hex("#E7C66B"));

            // Mirador de madera sobre la ribera este del río Mantaro
            var mirador = new GameObject("RiverMiradorTower");
            mirador.transform.SetParent(backdrop.transform, false);
            mirador.transform.position = new Vector3(47.5f, 0f, -15.5f);
            Mesh mBase = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(3.4f, 2.2f, 3.4f), true), "MiradorBase");
            Mesh mPost = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.22f, 3.4f, 0.22f), true), "MiradorPost");
            Mesh mRoof = TrackMesh(LowPolyMeshes.FrustumTris(2.9f, 0f, 1.8f, 4), "MiradorRoof");
            rp.AddPart(AddMeshPart(mirador.transform, "StoneBase", mBase, deadWall, Vector3.zero, Quaternion.identity, Vector3.one, false), deadWall, UiKit.Hex("#C7BEB0"));
            rp.AddPart(AddMeshPart(mirador.transform, "Roof", mRoof, deadRoof, new Vector3(0f, 5.5f, 0f), Quaternion.Euler(0f, 45f, 0f), Vector3.one, false), deadRoof, cleanTerracotta);
            for (int px = -1; px <= 1; px += 2)
            {
                for (int pz = -1; pz <= 1; pz += 2)
                {
                    rp.AddPart(AddMeshPart(mirador.transform, "Post_" + px + pz, mPost, deadRoof,
                        new Vector3(px * 1.4f, 2.2f, pz * 1.4f), Quaternion.identity, Vector3.one, false), deadRoof, UiKit.Hex("#8C6239"));
                }
            }

            rp.RefreshStagedPair(initialHealth);
        }

        // ------------------------------------------------------------------ NIVEL 1: ÁREA DE JUEGOS, TIENDAS Y ABANDONO INICIAL

        private void BuildPlaygroundArea()
        {
            var area = new GameObject("AreaJuegosNinos");
            area.transform.SetParent(scenicRoot, false);
            area.transform.position = new Vector3(PlaygroundCenter.x, 0f, PlaygroundCenter.y);

            RestorationProp rp = area.AddComponent<RestorationProp>();
            rp.Configure(0.05f, 0.65f, 1f, 1f);

            Color deadBg = UiKit.Hex("#7B7870");
            Color deadDark = UiKit.Hex("#5F5E5B");
            Color sandColor = UiKit.Hex("#E8D19A");
            Color woodColor = UiKit.Hex("#9B6E43");
            Color woodDark = UiKit.Hex("#785230");
            Color tealColor = UiKit.Hex("#2B95B5");
            Color yellowColor = UiKit.Hex("#F4C430");
            Color coralColor = UiKit.Hex("#E65A4C");
            Color skyBlue = UiKit.Hex("#39A0ED");

            // Base de arena y borde de madera
            Mesh padMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(11.2f, 0.05f, 9.2f), true), "PlaygroundSandPad");
            rp.AddPart(AddMeshPart(area.transform, "SandPad", padMesh, deadBg, Vector3.zero, Quaternion.identity, Vector3.one, false), deadBg, sandColor);

            Mesh curbHMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(11.2f, 0.22f, 0.28f), true), "PlaygroundCurbH");
            Mesh curbVMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.28f, 0.22f, 9.2f), true), "PlaygroundCurbV");
            Mesh curbShortMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(3.6f, 0.22f, 0.28f), true), "PlaygroundCurbS");
            rp.AddPart(AddMeshPart(area.transform, "CurbN", curbHMesh, deadDark, new Vector3(0f, 0f, 4.46f), Quaternion.identity, Vector3.one, false), deadDark, woodColor);
            rp.AddPart(AddMeshPart(area.transform, "CurbW", curbVMesh, deadDark, new Vector3(-5.46f, 0f, 0f), Quaternion.identity, Vector3.one, false), deadDark, woodColor);
            rp.AddPart(AddMeshPart(area.transform, "CurbSW", curbShortMesh, deadDark, new Vector3(-3.8f, 0f, -4.46f), Quaternion.identity, Vector3.one, false), deadDark, woodColor);
            rp.AddPart(AddMeshPart(area.transform, "CurbSE", curbShortMesh, deadDark, new Vector3(3.8f, 0f, -4.46f), Quaternion.identity, Vector3.one, false), deadDark, woodColor);

            // 1. Torre con Tobogán (-3.0, 0, 1.4)
            var slideGo = new GameObject("Tobogan");
            slideGo.transform.SetParent(area.transform, false);
            slideGo.transform.localPosition = new Vector3(-3.0f, 0f, 1.4f);

            Mesh postMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.16f, 1.75f, 0.16f), true), "SlidePost");
            Mesh platMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(1.5f, 0.14f, 1.5f), true), "SlidePlat");
            Mesh roofMesh = TrackMesh(LowPolyMeshes.FrustumTris(1.22f, 0f, 0.72f, 4), "SlideRoof");
            Mesh roofPostMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.12f, 1.05f, 0.12f), true), "SlideRoofPost");
            Mesh chuteMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.68f, 0.12f, 2.75f), false), "SlideChute");
            Mesh rungMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.75f, 0.08f, 0.08f), true), "SlideRung");

            float[] px = { -0.64f, 0.64f };
            for (int ix = 0; ix < 2; ix++)
            {
                for (int iz = 0; iz < 2; iz++)
                {
                    Vector3 pp = new Vector3(px[ix], 0f, px[iz]);
                    rp.AddPart(AddMeshPart(slideGo.transform, "Post_" + ix + iz, postMesh, deadDark, pp, Quaternion.identity, Vector3.one, true), deadDark, woodColor);
                    rp.AddPart(AddMeshPart(slideGo.transform, "RPost_" + ix + iz, roofPostMesh, deadDark, new Vector3(px[ix], 1.75f, px[iz]), Quaternion.identity, Vector3.one, true), deadDark, woodColor);
                }
            }
            rp.AddPart(AddMeshPart(slideGo.transform, "Platform", platMesh, deadBg, new Vector3(0f, 1.68f, 0f), Quaternion.identity, Vector3.one, true), deadBg, woodDark);
            rp.AddPart(AddMeshPart(slideGo.transform, "Canopy", roofMesh, deadDark, new Vector3(0f, 2.78f, 0f), Quaternion.Euler(0f, 45f, 0f), Vector3.one, true), deadDark, tealColor);
            rp.AddPart(AddMeshPart(slideGo.transform, "Chute", chuteMesh, deadBg, new Vector3(0f, 0.96f, -1.78f), Quaternion.Euler(34f, 0f, 0f), Vector3.one, true), deadBg, yellowColor);
            for (int r = 0; r < 5; r++)
            {
                rp.AddPart(AddMeshPart(slideGo.transform, "Rung_" + r, rungMesh, deadDark, new Vector3(0f, 0.28f + r * 0.30f, 0.85f), Quaternion.identity, Vector3.one, false), deadDark, coralColor);
            }
            var slideCol = slideGo.AddComponent<BoxCollider>();
            slideCol.center = new Vector3(0f, 1.0f, 0f);
            slideCol.size = new Vector3(1.6f, 2.0f, 1.6f);

            // 2. Columpios animados (1.8, 0, 2.2)
            var swingGo = new GameObject("Columpios");
            swingGo.transform.SetParent(area.transform, false);
            swingGo.transform.localPosition = new Vector3(1.8f, 0f, 2.2f);

            Mesh aLegMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.14f, 2.65f, 0.14f), true), "SwingLeg");
            Mesh topBarMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(3.5f, 0.16f, 0.16f), true), "SwingTopBar");
            Mesh ropeMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.04f, 1.85f, 0.04f), false), "SwingRope");
            Mesh seatMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.62f, 0.08f, 0.30f), false), "SwingSeat");

            float[] sideX = { -1.6f, 1.6f };
            for (int s = 0; s < 2; s++)
            {
                rp.AddPart(AddMeshPart(swingGo.transform, "LegF_" + s, aLegMesh, deadDark, new Vector3(sideX[s], 0f, 0.62f), Quaternion.Euler(-14f, 0f, 0f), Vector3.one, true), deadDark, woodColor);
                rp.AddPart(AddMeshPart(swingGo.transform, "LegB_" + s, aLegMesh, deadDark, new Vector3(sideX[s], 0f, -0.62f), Quaternion.Euler(14f, 0f, 0f), Vector3.one, true), deadDark, woodColor);
            }
            rp.AddPart(AddMeshPart(swingGo.transform, "TopBar", topBarMesh, deadDark, new Vector3(0f, 2.48f, 0f), Quaternion.identity, Vector3.one, true), deadDark, coralColor);

            float[] pivotX = { -0.78f, 0.78f };
            Color[] seatColors = { coralColor, skyBlue };
            for (int p = 0; p < 2; p++)
            {
                var pivot = new GameObject("SwingPivot_" + p);
                pivot.transform.SetParent(swingGo.transform, false);
                pivot.transform.localPosition = new Vector3(pivotX[p], 2.52f, 0f);
                rp.AddPart(AddMeshPart(pivot.transform, "RopeL", ropeMesh, deadBg, new Vector3(-0.24f, -0.92f, 0f), Quaternion.identity, Vector3.one, false), deadBg, woodDark);
                rp.AddPart(AddMeshPart(pivot.transform, "RopeR", ropeMesh, deadBg, new Vector3(0.24f, -0.92f, 0f), Quaternion.identity, Vector3.one, false), deadBg, woodDark);
                rp.AddPart(AddMeshPart(pivot.transform, "Seat", seatMesh, deadDark, new Vector3(0f, -1.85f, 0f), Quaternion.identity, Vector3.one, true), deadDark, seatColors[p]);
                swingPivots.Add(pivot.transform);
            }

            // 3. Sube y Baja animado (-2.5, 0, -2.4)
            var seesawGo = new GameObject("SubeYBaja");
            seesawGo.transform.SetParent(area.transform, false);
            seesawGo.transform.localPosition = new Vector3(-2.5f, 0f, -2.4f);

            Mesh fulcrumMesh = TrackMesh(LowPolyMeshes.FrustumTris(0.32f, 0.16f, 0.56f, 6), "SeesawFulcrum");
            Mesh plankMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(2.85f, 0.10f, 0.36f), false), "SeesawBeam");
            Mesh handleMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.08f, 0.24f, 0.24f), true), "SeesawHandle");
            rp.AddPart(AddMeshPart(seesawGo.transform, "Fulcrum", fulcrumMesh, deadDark, Vector3.zero, Quaternion.identity, Vector3.one, true), deadDark, woodDark);

            var beam = new GameObject("SeesawBeam");
            beam.transform.SetParent(seesawGo.transform, false);
            beam.transform.localPosition = new Vector3(0f, 0.56f, 0f);
            rp.AddPart(AddMeshPart(beam.transform, "Plank", plankMesh, deadBg, Vector3.zero, Quaternion.identity, Vector3.one, true), deadBg, yellowColor);
            rp.AddPart(AddMeshPart(beam.transform, "HandleL", handleMesh, deadDark, new Vector3(-0.98f, 0.05f, 0f), Quaternion.identity, Vector3.one, false), deadDark, coralColor);
            rp.AddPart(AddMeshPart(beam.transform, "HandleR", handleMesh, deadDark, new Vector3(0.98f, 0.05f, 0f), Quaternion.identity, Vector3.one, false), deadDark, skyBlue);
            seesawBeams.Add(beam.transform);

            // 4. Carrusel giratorio (2.6, 0, -2.0)
            var carouselGo = new GameObject("Carrusel");
            carouselGo.transform.SetParent(area.transform, false);
            carouselGo.transform.localPosition = new Vector3(2.6f, 0f, -2.0f);

            Mesh cBaseMesh = TrackMesh(LowPolyMeshes.FrustumTris(0.34f, 0.24f, 0.14f, 10), "CarouselBase");
            Mesh cDiscMesh = TrackMesh(LowPolyMeshes.FrustumTris(1.22f, 1.22f, 0.12f, 12), "CarouselDisc");
            Mesh cHubMesh = TrackMesh(LowPolyMeshes.FrustumTris(0.10f, 0.10f, 0.96f, 8), "CarouselHub");
            Mesh cRailMesh = TrackMesh(LowPolyMeshes.FrustumTris(0.05f, 0.05f, 0.72f, 6), "CarouselBar");
            rp.AddPart(AddMeshPart(carouselGo.transform, "Base", cBaseMesh, deadDark, Vector3.zero, Quaternion.identity, Vector3.one, false), deadDark, woodDark);

            var spinner = new GameObject("Spinner");
            spinner.transform.SetParent(carouselGo.transform, false);
            spinner.transform.localPosition = new Vector3(0f, 0.14f, 0f);
            rp.AddPart(AddMeshPart(spinner.transform, "Disc", cDiscMesh, deadBg, Vector3.zero, Quaternion.identity, Vector3.one, true), deadBg, tealColor);
            rp.AddPart(AddMeshPart(spinner.transform, "Hub", cHubMesh, deadDark, new Vector3(0f, 0.12f, 0f), Quaternion.identity, Vector3.one, true), deadDark, yellowColor);
            for (int r = 0; r < 4; r++)
            {
                float a = r * Mathf.PI * 0.5f;
                rp.AddPart(AddMeshPart(spinner.transform, "Bar_" + r, cRailMesh, deadDark,
                    new Vector3(Mathf.Cos(a) * 0.92f, 0.12f, Mathf.Sin(a) * 0.92f), Quaternion.identity, Vector3.one, false), deadDark, coralColor);
            }
            carouselSpinners.Add(spinner.transform);

            // 5. Arenero infantil (-0.2, 0, -0.4)
            var sandBox = new GameObject("Arenero");
            sandBox.transform.SetParent(area.transform, false);
            sandBox.transform.localPosition = new Vector3(-0.2f, 0f, -0.4f);

            Mesh sbFrameMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(2.0f, 0.24f, 2.0f), true), "SandboxFrame");
            Mesh sbSandMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(1.74f, 0.28f, 1.74f), true), "SandboxFill");
            Mesh bucketMesh = TrackMesh(LowPolyMeshes.FrustumTris(0.11f, 0.15f, 0.24f, 8), "ToyBucket");
            rp.AddPart(AddMeshPart(sandBox.transform, "Frame", sbFrameMesh, deadDark, Vector3.zero, Quaternion.identity, Vector3.one, false), deadDark, woodColor);
            rp.AddPart(AddMeshPart(sandBox.transform, "Sand", sbSandMesh, deadBg, Vector3.zero, Quaternion.identity, Vector3.one, false), deadBg, UiKit.Hex("#F3DC9E"));
            rp.AddPart(AddMeshPart(sandBox.transform, "Bucket", bucketMesh, deadDark, new Vector3(0.32f, 0.27f, 0.22f), Quaternion.identity, Vector3.one, false), deadDark, coralColor);

            rp.RefreshStagedPair(initialHealth);
        }

        private void BuildParkShopsArea()
        {
            var area = new GameObject("TiendasDelParque");
            area.transform.SetParent(scenicRoot, false);
            area.transform.position = new Vector3(ShopsCenter.x, 0f, ShopsCenter.y);

            RestorationProp rp = area.AddComponent<RestorationProp>();
            rp.Configure(0.08f, 0.68f, 1f, 1f);

            Color deadBase = UiKit.Hex("#7D807D");
            Color deadTrim = UiKit.Hex("#636566");
            Color patioStone = UiKit.Hex("#E0D2B2");
            Color coralRed = UiKit.Hex("#E05A47");
            Color cream = UiKit.Hex("#F6EFE2");
            Color woodColor = UiKit.Hex("#9B6E43");
            Color kioskBlue = UiKit.Hex("#1F86B8");
            Color cyanIce = UiKit.Hex("#47B8D6");
            Color sunnyYellow = UiKit.Hex("#F4C430");

            Mesh patioMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(12.2f, 0.05f, 8.8f), true), "ShopsPatio");
            rp.AddPart(AddMeshPart(area.transform, "Patio", patioMesh, deadBase, Vector3.zero, Quaternion.identity, Vector3.one, false), deadBase, patioStone);

            // 1. Food Truck de Café y Jugos (-2.8, 0, 2.1)
            var truck = new GameObject("FoodTruckCafe");
            truck.transform.SetParent(area.transform, false);
            truck.transform.localPosition = new Vector3(-2.8f, 0f, 2.1f);
            truck.transform.rotation = Quaternion.Euler(0f, 200f, 0f);

            Mesh truckLow = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(4.1f, 1.05f, 2.0f), true), "TruckBodyLow");
            Mesh truckUp = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(3.9f, 1.15f, 1.92f), true), "TruckBodyUp");
            Mesh cabFront = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.95f, 0.90f, 1.88f), true), "TruckCab");
            Mesh wheelMesh = TrackMesh(LowPolyMeshes.FrustumTris(0.34f, 0.34f, 0.24f, 10), "TruckWheel");
            Mesh winDark = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(1.85f, 0.72f, 0.14f), false), "TruckServeWin");
            Mesh counterMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(2.0f, 0.08f, 0.38f), true), "TruckCounter");
            Mesh cupMesh = TrackMesh(LowPolyMeshes.FrustumTris(0.06f, 0.08f, 0.16f, 6), "TruckCup");

            rp.AddPart(AddMeshPart(truck.transform, "Lower", truckLow, deadTrim, new Vector3(0f, 0.30f, 0f), Quaternion.identity, Vector3.one, true), deadTrim, coralRed);
            rp.AddPart(AddMeshPart(truck.transform, "Upper", truckUp, deadBase, new Vector3(0f, 1.35f, 0f), Quaternion.identity, Vector3.one, true), deadBase, cream);
            rp.AddPart(AddMeshPart(truck.transform, "Cab", cabFront, deadTrim, new Vector3(1.55f, 1.25f, 0f), Quaternion.identity, Vector3.one, true), deadTrim, coralRed);
            rp.AddPart(AddMeshPart(truck.transform, "ServeWindow", winDark, deadTrim, new Vector3(-0.35f, 1.62f, 0.96f), Quaternion.identity, Vector3.one, false), deadTrim, UiKit.Hex("#333B42"));
            rp.AddPart(AddMeshPart(truck.transform, "CounterShelf", counterMesh, deadTrim, new Vector3(-0.35f, 1.18f, 1.12f), Quaternion.identity, Vector3.one, false), deadTrim, woodColor);
            rp.AddPart(AddMeshPart(truck.transform, "CoffeeCupA", cupMesh, deadBase, new Vector3(-0.65f, 1.26f, 1.12f), Quaternion.identity, Vector3.one, false), deadBase, sunnyYellow);
            rp.AddPart(AddMeshPart(truck.transform, "CoffeeCupB", cupMesh, deadBase, new Vector3(0.05f, 1.26f, 1.12f), Quaternion.identity, Vector3.one, false), deadBase, cream);

            Texture2D coralStripe = BuildStripedTexture("CoralStripes", coralRed, cream);
            Material coralStripeMat = CreateTexturedLitMaterial("TruckAwningMat", coralStripe, 0.14f);
            Mesh truckAwningMesh = CreateBoxWithPlanarStripesMesh(new Vector3(2.25f, 0.09f, 0.95f), true, 4f);
            MeshRenderer tAwningMr = AddMeshPart(truck.transform, "TruckAwning", truckAwningMesh, coralStripeMat,
                new Vector3(-0.35f, 2.22f, 1.18f), Quaternion.Euler(22f, 0f, 0f), Vector3.one, true);
            rp.AddPart(tAwningMr, UiKit.Hex("#99A19E"), Color.white);

            Mesh roofSignMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(1.9f, 0.42f, 0.22f), true), "TruckRoofSign");
            rp.AddPart(AddMeshPart(truck.transform, "CafeSign", roofSignMesh, deadTrim, new Vector3(-0.3f, 2.50f, 0f), Quaternion.identity, Vector3.one, false), deadTrim, sunnyYellow);

            float[] wheelX = { -1.25f, 1.25f };
            float[] wheelZ = { -1.04f, 0.80f };
            for (int wx = 0; wx < 2; wx++)
            {
                for (int wz = 0; wz < 2; wz++)
                {
                    AddMeshPart(truck.transform, "Wheel_" + wx + wz, wheelMesh, EcoFx.LitColor(UiKit.Hex("#2F3235"), 0.2f),
                        new Vector3(wheelX[wx], 0.34f, wheelZ[wz]), Quaternion.Euler(90f, 0f, 0f), Vector3.one, true);
                }
            }
            var truckCol = truck.AddComponent<BoxCollider>();
            truckCol.center = new Vector3(0f, 1.2f, 0f);
            truckCol.size = new Vector3(4.2f, 2.4f, 2.1f);

            // 2. Kiosco de Snacks a Rayas Azules (2.9, 0, 2.2)
            var kiosk = new GameObject("KioscoSnacks");
            kiosk.transform.SetParent(area.transform, false);
            kiosk.transform.localPosition = new Vector3(2.9f, 0f, 2.2f);
            kiosk.transform.rotation = Quaternion.Euler(0f, 185f, 0f);

            Mesh kBaseMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(2.75f, 0.98f, 2.15f), true), "KioskBase");
            Mesh kPostMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.14f, 1.35f, 0.14f), true), "KioskPost");
            rp.AddPart(AddMeshPart(kiosk.transform, "CounterBase", kBaseMesh, deadTrim, Vector3.zero, Quaternion.identity, Vector3.one, true), deadTrim, woodColor);

            float[] kpX = { -1.25f, 1.25f };
            float[] kpZ = { -0.95f, 0.95f };
            for (int ix = 0; ix < 2; ix++)
            {
                for (int iz = 0; iz < 2; iz++)
                {
                    rp.AddPart(AddMeshPart(kiosk.transform, "Post_" + ix + iz, kPostMesh, deadBase,
                        new Vector3(kpX[ix], 0.98f, kpZ[iz]), Quaternion.identity, Vector3.one, true), deadBase, cream);
                }
            }

            Texture2D blueStripe = BuildStripedTexture("BlueKioskStripes", kioskBlue, cream);
            Material blueStripeMat = CreateTexturedLitMaterial("BlueKioskCanopyMat", blueStripe, 0.14f);
            Mesh kRoofMesh = CreateBoxWithPlanarStripesMesh(new Vector3(3.15f, 0.28f, 2.55f), true, 5f);
            MeshRenderer kRoofMr = AddMeshPart(kiosk.transform, "StripedCanopy", kRoofMesh, blueStripeMat,
                new Vector3(0f, 2.28f, 0f), Quaternion.identity, Vector3.one, true);
            rp.AddPart(kRoofMr, UiKit.Hex("#99A19E"), Color.white);

            Mesh snackJarMesh = TrackMesh(LowPolyMeshes.IcosphereTris(0.16f, 0, 0.15f, 405), "KioskSnack");
            Color[] snackCols = { coralRed, sunnyYellow, UiKit.Hex("#49B65B"), kioskBlue };
            for (int j = 0; j < 4; j++)
            {
                rp.AddPart(AddMeshPart(kiosk.transform, "SnackDisplay_" + j, snackJarMesh, deadBase,
                    new Vector3(-0.9f + j * 0.6f, 1.12f, 0.75f), Quaternion.identity, Vector3.one, false), deadBase, snackCols[j]);
            }
            var kioskCol = kiosk.AddComponent<BoxCollider>();
            kioskCol.center = new Vector3(0f, 1.1f, 0f);
            kioskCol.size = new Vector3(2.9f, 2.2f, 2.2f);

            // 3. Carrito de Helados (4.0, 0, -2.4)
            var cart = new GameObject("CarritoHelados");
            cart.transform.SetParent(area.transform, false);
            cart.transform.localPosition = new Vector3(4.0f, 0f, -2.4f);
            cart.transform.rotation = Quaternion.Euler(0f, 260f, 0f);

            Texture2D cyanStripe = BuildStripedTexture("CyanCartStripes", cyanIce, cream);
            Material cyanStripeMat = CreateTexturedLitMaterial("CartMat", cyanStripe, 0.18f);
            Mesh cartBody = CreateBoxWithPlanarStripesMesh(new Vector3(1.45f, 0.88f, 0.86f), true, 3.5f);
            MeshRenderer cartMr = AddMeshPart(cart.transform, "CartBox", cartBody, cyanStripeMat,
                new Vector3(0f, 0.28f, 0f), Quaternion.identity, Vector3.one, true);
            rp.AddPart(cartMr, UiKit.Hex("#99A19E"), Color.white);

            Mesh uPole = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.06f, 1.45f, 0.06f), true), "CartUmbrellaPole");
            Mesh uTop = TrackMesh(LowPolyMeshes.FrustumTris(1.12f, 0f, 0.42f, 8), "CartUmbrellaTop");
            rp.AddPart(AddMeshPart(cart.transform, "Pole", uPole, deadTrim, new Vector3(0f, 1.12f, 0f), Quaternion.identity, Vector3.one, false), deadTrim, woodColor);
            rp.AddPart(AddMeshPart(cart.transform, "Parasol", uTop, deadBase, new Vector3(0f, 2.32f, 0f), Quaternion.identity, Vector3.one, true), deadBase, sunnyYellow);

            // 4. Dos mesas con sombrilla para visitantes
            float[] tableXs = { -3.2f, 0.5f };
            Color[] umbrellaCols = { coralRed, sunnyYellow };
            Mesh tableTop = TrackMesh(LowPolyMeshes.FrustumTris(0.72f, 0.72f, 0.08f, 10), "CafeTableTop");
            Mesh tableLeg = TrackMesh(LowPolyMeshes.FrustumTris(0.08f, 0.08f, 0.74f, 6), "CafeTableLeg");
            Mesh stoolMesh = TrackMesh(LowPolyMeshes.FrustumTris(0.24f, 0.24f, 0.44f, 8), "CafeStool");
            Mesh tableUmbrellaTop = TrackMesh(LowPolyMeshes.FrustumTris(1.22f, 0f, 0.46f, 8), "CafeUmbrellaTop");

            for (int t = 0; t < 2; t++)
            {
                var table = new GameObject("MesaCafe_" + t);
                table.transform.SetParent(area.transform, false);
                table.transform.localPosition = new Vector3(tableXs[t], 0f, -2.5f);

                rp.AddPart(AddMeshPart(table.transform, "Leg", tableLeg, deadTrim, Vector3.zero, Quaternion.identity, Vector3.one, false), deadTrim, woodColor);
                rp.AddPart(AddMeshPart(table.transform, "Top", tableTop, deadBase, new Vector3(0f, 0.74f, 0f), Quaternion.identity, Vector3.one, true), deadBase, cream);
                rp.AddPart(AddMeshPart(table.transform, "StoolL", stoolMesh, deadTrim, new Vector3(-0.98f, 0f, 0f), Quaternion.identity, Vector3.one, false), deadTrim, woodColor);
                rp.AddPart(AddMeshPart(table.transform, "StoolR", stoolMesh, deadTrim, new Vector3(0.98f, 0f, 0f), Quaternion.identity, Vector3.one, false), deadTrim, woodColor);
                rp.AddPart(AddMeshPart(table.transform, "UPole", uPole, deadTrim, new Vector3(0f, 0.82f, 0f), Quaternion.identity, Vector3.one, false), deadTrim, woodColor);
                rp.AddPart(AddMeshPart(table.transform, "Umbrella", tableUmbrellaTop, deadBase, new Vector3(0f, 2.15f, 0f), Quaternion.identity, Vector3.one, true), deadBase, umbrellaCols[t]);
            }

            rp.RefreshStagedPair(initialHealth);
        }

        private void BuildAbandonedDecayProps(Transform park)
        {
            if (park == null) return;

            var decayRoot = new GameObject("AbandonedDecayClutter");
            decayRoot.transform.SetParent(scenicRoot, false);

            Mesh plankMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(1.15f, 0.08f, 0.24f), true), "DecayPlank");
            Mesh logMesh = TrackMesh(LowPolyMeshes.FrustumTris(0.16f, 0.12f, 1.3f, 5), "DecayLog");
            Mesh puddleMesh = TrackMesh(LowPolyMeshes.FrustumTris(0.95f, 0.95f, 0.025f, 9), "DecayPuddle");
            Mesh crateMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.55f, 0.44f, 0.45f), true), "DecayCrate");

            Material plankMat = EcoFx.LitColor(UiKit.Hex("#6C675E"), 0.08f);
            Material puddleMat = EcoFx.LitColor(UiKit.Hex("#4B473C"), 0.35f);
            Material crateMat = EcoFx.LitColor(UiKit.Hex("#5B5E60"), 0.10f);

            const int targetClusters = 15;
            for (int i = 0; i < targetClusters; i++)
            {
                if (!TryFindClearSpot(-33f, 33f, -33f, 33f, 2.2f, 2.1f, false, out Vector3 spot)) continue;

                var cluster = new GameObject("DecayCluster_" + i);
                cluster.transform.SetParent(decayRoot.transform, false);
                cluster.transform.position = spot;
                cluster.transform.rotation = Quaternion.Euler(0f, Rand(0f, 360f), 0f);

                float start = Mathf.Lerp(0.06f, 0.68f, (float)i / (targetClusters - 1));
                RestorationProp rp = cluster.AddComponent<RestorationProp>();
                rp.Configure(start, Mathf.Min(0.95f, start + 0.24f), 1f, 0f);

                int kind = i % 3;
                if (kind == 0)
                {
                    AddMeshPart(cluster.transform, "BrokenPlankA", plankMesh, plankMat, new Vector3(-0.22f, 0f, 0.1f), Quaternion.Euler(4f, 22f, -6f), Vector3.one, false);
                    AddMeshPart(cluster.transform, "BrokenPlankB", plankMesh, plankMat, new Vector3(0.24f, 0.06f, -0.14f), Quaternion.Euler(-5f, -38f, 8f), Vector3.one * 0.85f, false);
                }
                else if (kind == 1)
                {
                    AddMeshPart(cluster.transform, "MudPuddle", puddleMesh, puddleMat, new Vector3(0f, 0.01f, 0f), Quaternion.identity, Vector3.one * Rand(0.85f, 1.25f), false);
                    AddMeshPart(cluster.transform, "DeadBranch", logMesh, plankMat, new Vector3(0.25f, 0.08f, 0f), Quaternion.Euler(78f, 40f, 10f), Vector3.one, false);
                }
                else
                {
                    AddMeshPart(cluster.transform, "AbandonedCrate", crateMesh, crateMat, Vector3.zero, Quaternion.Euler(14f, 25f, -18f), Vector3.one, false);
                    AddMeshPart(cluster.transform, "LoosePlank", plankMesh, plankMat, new Vector3(0.42f, 0f, 0.2f), Quaternion.Euler(0f, -18f, 0f), Vector3.one * 0.8f, false);
                }

                rp.RefreshStagedPair(initialHealth);
            }
        }

        private void CollectTrashAndBinPositions()
        {
            blockedTrash.Clear();
            blockedBins.Clear();
            TrashItem[] trashItems = FindObjectsByType<TrashItem>();
            for (int i = 0; i < trashItems.Length; i++)
            {
                if (trashItems[i] != null) blockedTrash.Add(trashItems[i].transform.position);
            }
            BinController[] bins = FindObjectsByType<BinController>();
            for (int i = 0; i < bins.Length; i++)
            {
                if (bins[i] != null) blockedBins.Add(bins[i].transform.position);
            }
        }

        private void SanitizeOversizedRocks(Transform park, NatureAssetCatalog catalog)
        {
            Transform rocksRoot = park.Find("Rocks");
            if (rocksRoot == null) return;

            var furnitureSpots = new List<Vector3>();
            CollectChildPositions(park.Find("Benches"), furnitureSpots);
            CollectChildPositions(park.Find("Lamps"), furnitureSpots);

            GameObject world = FindRootObject("World");
            if (world != null)
            {
                Transform details = world.transform.Find("Details");
                if (details != null)
                {
                    for (int i = 0; i < details.childCount; i++)
                    {
                        Transform child = details.GetChild(i);
                        if (child != null && (child.name.StartsWith("PicnicTable", StringComparison.Ordinal) || child.name.StartsWith("Signpost", StringComparison.Ordinal)))
                        {
                            furnitureSpots.Add(child.position);
                        }
                    }
                }
            }

            var placedRocks = new List<Vector3>();

            for (int i = 0; i < rocksRoot.childCount; i++)
            {
                Transform rock = rocksRoot.GetChild(i);
                if (rock == null || !rock.gameObject.activeSelf) continue;

                Bounds b = MeasureRenderers(rock.gameObject);
                bool isRockPath = HasChildNamedLike(rock, "RockPath");
                bool oversized = b.size.x > 2.8f || b.size.z > 2.8f || b.size.y > 2.2f;
                bool overlapsFurniture = IsNearAny(b.center, furnitureSpots, 3.6f) || IsNearAny(rock.position, furnitureSpots, 3.4f);
                bool overlapsPathOrTrash = Mathf.Abs(rock.position.x) < 3.4f
                                           || Mathf.Abs(rock.position.z) < 3.4f
                                           || IsNearAny(rock.position, blockedTrash, 2.4f)
                                           || IsNearAny(rock.position, blockedBins, 3.4f);

                if (isRockPath)
                {
                    Vector3 targetPos = rock.position;
                    if (overlapsFurniture || overlapsPathOrTrash)
                    {
                        if (!TryFindClearRockSpot(furnitureSpots, placedRocks, out targetPos))
                        {
                            rock.gameObject.SetActive(false);
                            continue;
                        }
                    }

                    if (catalog != null && catalog.HasRocks)
                    {
                        for (int c = 0; c < rock.childCount; c++)
                        {
                            rock.GetChild(c).gameObject.SetActive(false);
                        }

                        rock.position = targetPos;
                        rock.localScale = Vector3.one;
                        GameObject boulder = SpawnScaledModel(Pick(catalog.rocks), rock, targetPos, Rand(0.85f, 1.38f));
                        boulder.name = "Boulder_" + i;

                        Bounds nb = MeasureRenderers(boulder);
                        rock.position += Vector3.up * (0f - nb.min.y);
                        nb = MeasureRenderers(boulder);

                        BoxCollider boxCol = rock.GetComponent<BoxCollider>();
                        if (boxCol != null)
                        {
                            boxCol.enabled = true;
                            boxCol.center = rock.InverseTransformPoint(nb.center);
                            boxCol.size = nb.size;
                        }
                        placedRocks.Add(rock.position);
                    }
                    else
                    {
                        rock.position = targetPos;
                        float maxXZ = Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.z));
                        float xzMult = maxXZ > 2.0f ? (2.0f / maxXZ) : 1f;
                        float yMult = b.size.y > 0.14f ? (0.12f / b.size.y) : 1f;
                        Vector3 ls = rock.localScale;
                        rock.localScale = new Vector3(ls.x * xzMult, ls.y * yMult, ls.z * xzMult);

                        Bounds nb = MeasureRenderers(rock.gameObject);
                        rock.position += Vector3.up * (0.005f - nb.min.y);

                        Collider[] cols = rock.GetComponentsInChildren<Collider>(true);
                        for (int c = 0; c < cols.Length; c++)
                        {
                            if (cols[c] != null) cols[c].enabled = false;
                        }
                        placedRocks.Add(rock.position);
                    }
                }
                else if (oversized || overlapsFurniture || overlapsPathOrTrash)
                {
                    if (overlapsFurniture || overlapsPathOrTrash)
                    {
                        if (!TryFindClearRockSpot(furnitureSpots, placedRocks, out Vector3 newPos))
                        {
                            rock.gameObject.SetActive(false);
                            continue;
                        }
                        rock.position = newPos;
                    }

                    if (oversized)
                    {
                        float xzRatio = 2.0f / Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.z));
                        float yRatio = 1.3f / Mathf.Max(0.01f, b.size.y);
                        float uni = Mathf.Min(1f, Mathf.Min(xzRatio, yRatio));
                        rock.localScale *= uni;
                    }

                    Bounds nb = MeasureRenderers(rock.gameObject);
                    rock.position += Vector3.up * (0f - nb.min.y);

                    BoxCollider boxCol = rock.GetComponent<BoxCollider>();
                    if (boxCol != null)
                    {
                        boxCol.center = rock.InverseTransformPoint(nb.center);
                        boxCol.size = new Vector3(
                            nb.size.x / Mathf.Max(0.01f, rock.lossyScale.x),
                            nb.size.y / Mathf.Max(0.01f, rock.lossyScale.y),
                            nb.size.z / Mathf.Max(0.01f, rock.lossyScale.z));
                    }
                    placedRocks.Add(rock.position);
                }
                else
                {
                    placedRocks.Add(rock.position);
                }
            }
        }

        private bool TryFindClearRockSpot(List<Vector3> furnitureSpots, List<Vector3> placedRocks, out Vector3 result)
        {
            string sceneName = SceneManager.GetActiveScene().name;
            bool isLevel4 = LevelCatalog.IsLevel4Active;
            for (int attempt = 0; attempt < 48; attempt++)
            {
                float x = Rand(-33f, 33f);
                float z = Rand(-33f, 33f);
                Vector3 c = new Vector3(x, 0f, z);

                if (Mathf.Abs(x) < 3.8f || Mathf.Abs(z) < 3.8f) continue;
                if (Vector2.Distance(new Vector2(x, z), new Vector2(0f, 28f)) < 8.0f) continue;
                if (Vector2.Distance(new Vector2(x, z), new Vector2(16f, -12f)) < 6.6f) continue;
                if (sceneName == "Level2_Rio" && z >= -30.5f && z <= -17.5f) continue;
                if (sceneName == "Level3_Mercado" && Vector2.Distance(new Vector2(x, z), new Vector2(0f, 28f)) < 14.0f) continue;
                if (isLevel4 && IsInsideLevel4LandmarkZone(x, z, 2.0f)) continue;
                if (!isLevel4 && sceneName == "Park_Prototype")
                {
                    if (Mathf.Abs(x - PlaygroundCenter.x) < PlaygroundHalfSize.x + 2.0f && Mathf.Abs(z - PlaygroundCenter.y) < PlaygroundHalfSize.y + 2.0f) continue;
                    if (Mathf.Abs(x - ShopsCenter.x) < ShopsHalfSize.x + 2.0f && Mathf.Abs(z - ShopsCenter.y) < ShopsHalfSize.y + 2.0f) continue;
                }

                if (IsNearAny(c, furnitureSpots, 3.6f)) continue;
                if (IsNearAny(c, blockedTrash, 2.5f)) continue;
                if (IsNearAny(c, blockedBins, 3.6f)) continue;
                if (IsNearAny(c, placedRocks, 3.2f)) continue;

                result = c;
                return true;
            }
            result = Vector3.zero;
            return false;
        }

        private static bool HasChildNamedLike(Transform root, string needle)
        {
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private void ClearZoneForLandmark(Transform park, Vector2 center, Vector2 halfSize)
        {
            string[] groupNames = { "Trees", "Bushes", "Rocks", "Flowers", "Grass" };
            for (int g = 0; g < groupNames.Length; g++)
            {
                ClearGroupInsideRect(park.Find(groupNames[g]), center, halfSize);
            }

            GameObject world = FindRootObject("World");
            if (world != null)
            {
                ClearGroupInsideRect(world.transform.Find("Details"), center, halfSize);
            }
        }

        private void ClearGroupInsideRect(Transform root, Vector2 center, Vector2 halfSize)
        {
            if (root == null) return;
            float marginX = halfSize.x + 1.0f;
            float marginZ = halfSize.y + 1.0f;

            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child == null || !child.gameObject.activeSelf) continue;

                Vector3 p = child.position;
                float dx = p.x - center.x;
                float dz = p.z - center.y;
                if (Mathf.Abs(dx) >= marginX || Mathf.Abs(dz) >= marginZ) continue;

                float pushLeft = marginX + dx;
                float pushRight = marginX - dx;
                float pushDown = marginZ + dz;
                float pushUp = marginZ - dz;

                Vector3 candidate = p;
                float minPush = Mathf.Min(Mathf.Min(pushLeft, pushRight), Mathf.Min(pushDown, pushUp));
                if (Mathf.Approximately(minPush, pushLeft)) candidate.x = center.x - marginX - 1.5f;
                else if (Mathf.Approximately(minPush, pushRight)) candidate.x = center.x + marginX + 1.5f;
                else if (Mathf.Approximately(minPush, pushDown)) candidate.z = center.y - marginZ - 1.5f;
                else candidate.z = center.y + marginZ + 1.5f;

                bool invalid = Mathf.Abs(candidate.x) > 35.5f || Mathf.Abs(candidate.z) > 35.5f
                               || Mathf.Abs(candidate.x) < 3.6f || Mathf.Abs(candidate.z) < 3.6f
                               || Vector2.Distance(new Vector2(candidate.x, candidate.z), new Vector2(0f, 28f)) < 7.2f
                               || IsNearAny(candidate, blockedTrash, 2.2f)
                               || IsNearAny(candidate, blockedBins, 3.6f);

                if (invalid)
                {
                    child.gameObject.SetActive(false);
                }
                else
                {
                    child.position = candidate;
                }
            }
        }

        // ------------------------------------------------------------------ MOBILIARIO DE PARQUE (FAROLAS Y BANCAS)

        private void SpawnCanvaLamp(Transform park, Vector3 pos, string objName)
        {
            var lamp = new GameObject(objName);
            lamp.transform.SetParent(park, false);
            lamp.transform.position = pos;

            RestorationProp rp = lamp.AddComponent<RestorationProp>();
            rp.Configure(0.15f, 0.55f, 1f, 1f);

            Mesh poleMesh = TrackMesh(LowPolyMeshes.FrustumTris(0.08f, 0.055f, 3.25f, 6), "CanvaLampPole");
            Mesh headMesh = TrackMesh(LowPolyMeshes.FrustumTris(0.24f, 0.16f, 0.34f, 6), "CanvaLampHead");
            Color deadHead = UiKit.Hex("#6E7072");

            AddMeshPart(lamp.transform, "Pole", poleMesh, EcoFx.LitColor(UiKit.Hex("#3E4347"), 0.25f), Vector3.zero, Quaternion.identity, Vector3.one, false);
            MeshRenderer headMr = AddMeshPart(lamp.transform, "Head", headMesh, deadHead, new Vector3(0f, 3.25f, 0f), Quaternion.identity, Vector3.one, false);
            rp.AddPart(headMr, deadHead, UiKit.Hex("#FFF2C2"));

            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(lamp.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 3.42f, 0f);
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 7.5f;
            light.color = new Color(1f, 0.90f, 0.68f);
            light.shadows = LightShadows.None;
            light.intensity = 0f;
            rp.AddLight(light, 0f, 1.6f);

            var col = lamp.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 1.6f, 0f);
            col.radius = 0.16f;
            col.height = 3.2f;

            rp.RefreshStagedPair(initialHealth);
            blockedProps.Add(pos);
        }

        private void SpawnCanvaBench(Transform park, Vector3 pos, float yaw, string objName)
        {
            var bench = new GameObject(objName);
            bench.transform.SetParent(park, false);
            bench.transform.position = pos;
            bench.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            RestorationProp rp = bench.AddComponent<RestorationProp>();
            rp.Configure(0.08f, 0.55f, 1f, 1f);

            Color deadWood = UiKit.Hex("#7D786C");
            Color cleanWood = UiKit.Hex("#9B6E43");
            Mesh seatMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(1.55f, 0.10f, 0.52f), true), "CanvaBenchSeat");
            Mesh backMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(1.55f, 0.48f, 0.08f), true), "CanvaBenchBack");
            Mesh legMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.10f, 0.45f, 0.45f), true), "CanvaBenchLeg");

            MeshRenderer seatMr = AddMeshPart(bench.transform, "Seat", seatMesh, deadWood, new Vector3(0f, 0.44f, 0f), Quaternion.identity, Vector3.one, false);
            MeshRenderer backMr = AddMeshPart(bench.transform, "Back", backMesh, deadWood, new Vector3(0f, 0.54f, -0.23f), Quaternion.identity, Vector3.one, false);
            rp.AddPart(seatMr, deadWood, cleanWood);
            rp.AddPart(backMr, deadWood, cleanWood);

            Material ironMat = EcoFx.LitColor(UiKit.Hex("#4B5154"), 0.25f);
            AddMeshPart(bench.transform, "LegL", legMesh, ironMat, new Vector3(-0.62f, 0f, 0f), Quaternion.identity, Vector3.one, false);
            AddMeshPart(bench.transform, "LegR", legMesh, ironMat, new Vector3(0.62f, 0f, 0f), Quaternion.identity, Vector3.one, false);

            var col = bench.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.45f, 0f);
            col.size = new Vector3(1.55f, 0.90f, 0.56f);

            rp.RefreshStagedPair(initialHealth);
            blockedProps.Add(pos);
        }

        // ------------------------------------------------------------------ VALIDACIÓN DE ESPACIO LIBRE

        // ------------------------------------------------------------------ NIVEL 4 (PARQUE RECREATIVO) Y TACHOS DISPERSOS

        private void PrepareLevel4SceneLayout(Transform park)
        {
            string[] disableParkGroups = { "Fountain", "PondDecor", "Paths", "Benches", "Lamps" };
            for (int i = 0; i < disableParkGroups.Length; i++)
            {
                Transform child = park.Find(disableParkGroups[i]);
                if (child != null) child.gameObject.SetActive(false);
            }

            GameObject pond = FindRootObject("Pond");
            if (pond != null) pond.SetActive(false);

            GameObject world = FindRootObject("World");
            if (world != null)
            {
                Transform details = world.transform.Find("Details");
                if (details != null) details.gameObject.SetActive(false);
            }

            GameObject elena = GameObject.Find("NPC_Elena");
            if (elena != null)
            {
                elena.transform.position = new Vector3(-4.6f, 1.0f, -2.5f);
                elena.transform.rotation = Quaternion.Euler(0f, 40f, 0f);
            }

            GameObject mateo = GameObject.Find("NPC_Mateo");
            if (mateo != null)
            {
                mateo.transform.position = new Vector3(4.6f, 1.0f, -2.5f);
                mateo.transform.rotation = Quaternion.Euler(0f, 320f, 0f);
            }

            // Reubicar los 5 tachos principales en arco limpio en el borde norte de la rotonda central
            GameObject binsGo = FindRootObject("Bins");
            if (binsGo != null)
            {
                WasteType[] order = { WasteType.Plastic, WasteType.Organic, WasteType.Paper, WasteType.Glass, WasteType.Hazardous };
                Vector3[] arcPos =
                {
                    new Vector3(-5.0f, 0f, 5.2f),
                    new Vector3(-2.5f, 0f, 5.6f),
                    new Vector3(0.0f, 0f, 5.8f),
                    new Vector3(2.5f, 0f, 5.6f),
                    new Vector3(5.0f, 0f, 5.2f)
                };
                BinController[] sceneBins = binsGo.GetComponentsInChildren<BinController>(false);
                for (int i = 0; i < sceneBins.Length; i++)
                {
                    if (sceneBins[i] == null) continue;
                    int idx = Array.IndexOf(order, sceneBins[i].AcceptedType);
                    if (idx < 0) continue;
                    Vector3 p = arcPos[idx];
                    sceneBins[i].transform.position = new Vector3(p.x, sceneBins[i].transform.position.y, p.z);
                    sceneBins[i].transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                }
            }

            RepositionAndCloneLevel4Trash();
        }

        private void RepositionAndCloneLevel4Trash()
        {
            TrashItem[] existing = FindObjectsByType<TrashItem>();
            if (existing == null || existing.Length == 0) return;

            var templates = new Dictionary<WasteType, TrashItem>();
            var allItems = new List<TrashItem>(existing);
            for (int i = 0; i < existing.Length; i++)
            {
                TrashItem item = existing[i];
                if (item == null || item.Data == null) continue;
                if (!templates.ContainsKey(item.Data.wasteType))
                {
                    templates[item.Data.wasteType] = item;
                }
            }

            // Clonar 2 residuos extra por categoría (total ~30 residuos en el complejo)
            Transform trashRoot = existing[0].transform.parent;
            WasteType[] types = { WasteType.Plastic, WasteType.Organic, WasteType.Paper, WasteType.Glass, WasteType.Hazardous };
            for (int t = 0; t < types.Length; t++)
            {
                if (!templates.TryGetValue(types[t], out TrashItem template) || template == null) continue;
                for (int k = 0; k < 2; k++)
                {
                    GameObject clone = Instantiate(template.gameObject, trashRoot);
                    clone.name = "TrashL4_" + types[t] + "_" + k;
                    TrashItem cloneItem = clone.GetComponent<TrashItem>();
                    if (cloneItem != null) allItems.Add(cloneItem);
                }
            }

            Vector3[] l4Spots =
            {
                // Pasillo circular central (6)
                new Vector3(11.8f, 0.08f, 0.0f), new Vector3(-11.8f, 0.08f, 0.0f),
                new Vector3(0.0f, 0.08f, 11.8f), new Vector3(0.0f, 0.08f, -11.8f),
                new Vector3(8.4f, 0.08f, -8.4f), new Vector3(-8.4f, 0.08f, 8.4f),
                // Zona Juegos Infantiles NO (6)
                new Vector3(-23.0f, 0.07f, 21.8f), new Vector3(-17.5f, 0.07f, 22.0f),
                new Vector3(-28.8f, 0.07f, 22.8f), new Vector3(-22.8f, 0.04f, 17.5f),
                new Vector3(-20.2f, 0.04f, 31.2f), new Vector3(-25.5f, 0.04f, 31.4f),
                // Zona Piscinas NE (6 - alrededor del borde y tumbonas, nunca dentro del agua)
                new Vector3(14.0f, 0.08f, 18.5f), new Vector3(18.5f, 0.08f, 18.0f),
                new Vector3(23.5f, 0.08f, 17.6f), new Vector3(29.8f, 0.08f, 18.0f),
                new Vector3(31.8f, 0.08f, 28.5f), new Vector3(15.2f, 0.08f, 31.4f),
                // Jardín Circular SO (6)
                new Vector3(-23.0f, 0.07f, -15.5f), new Vector3(-15.5f, 0.07f, -23.0f),
                new Vector3(-30.5f, 0.07f, -23.0f), new Vector3(-23.0f, 0.07f, -30.5f),
                new Vector3(-17.8f, 0.07f, -17.8f), new Vector3(-28.2f, 0.07f, -28.2f),
                // Cancha Deportiva SE (6)
                new Vector3(16.0f, 0.09f, -20.5f), new Vector3(20.2f, 0.09f, -28.0f),
                new Vector3(23.0f, 0.09f, -19.2f), new Vector3(26.8f, 0.09f, -28.4f),
                new Vector3(30.0f, 0.09f, -20.6f), new Vector3(16.2f, 0.09f, -27.6f)
            };

            for (int i = 0; i < allItems.Count; i++)
            {
                TrashItem item = allItems[i];
                if (item == null) continue;

                Vector3 p = i < l4Spots.Length
                    ? l4Spots[i]
                    : new Vector3(Mathf.Cos(i * 1.1f) * 14f, 0.04f, Mathf.Sin(i * 1.1f) * 14f);

                item.transform.position = p;
                PickupFloat pf = item.GetComponent<PickupFloat>();
                if (pf != null) pf.ResetBasePosition();
            }
        }

        private static bool IsInsideLevel4LandmarkZone(float x, float z, float margin)
        {
            float rCentral = Mathf.Sqrt(x * x + z * z);
            if (rCentral < 14.5f + margin) return true; // rotonda y anillo circular
            if (Mathf.Abs(x) < 2.2f + margin || (x < -11f && Mathf.Abs(z) < 2.2f + margin)) return true; // caminos principales
            if (x > 6f - margin && x < 17f + margin && z > 6f - margin && z < 17f + margin && Mathf.Abs(x - z) < 2.5f + margin) return true; // sendero piscina
            if (Mathf.Abs(x - (-23f)) < 9.5f + margin && Mathf.Abs(z - 26f) < 6.0f + margin) return true; // juegos NO
            if (Mathf.Abs(x - (-27f)) < 2.8f + margin && Mathf.Abs(z - 16.5f) < 2.8f + margin) return true; // arenero NO
            if (Mathf.Abs(x - 23f) < 10.6f + margin && Mathf.Abs(z - 24.5f) < 8.0f + margin) return true; // piscinas NE
            if (Vector2.Distance(new Vector2(x, z), new Vector2(-23f, -23f)) < 8.2f + margin) return true; // jardín circular SO
            if (Mathf.Abs(x - 23f) < 11.8f + margin && Mathf.Abs(z - (-24f)) < 8.2f + margin) return true; // cancha SE
            return false;
        }

        private void ClearLevel4Zones(Transform park)
        {
            string[] groupNames = { "Trees", "Bushes", "Rocks", "Flowers", "Grass" };
            for (int g = 0; g < groupNames.Length; g++)
            {
                Transform group = park.Find(groupNames[g]);
                if (group == null) continue;
                for (int i = 0; i < group.childCount; i++)
                {
                    Transform child = group.GetChild(i);
                    if (child == null || !child.gameObject.activeSelf) continue;
                    Vector3 p = child.position;
                    if (IsInsideLevel4LandmarkZone(p.x, p.z, 1.0f))
                    {
                        child.gameObject.SetActive(false);
                    }
                }
            }
        }

        private void EnrichLevel4Complex(Transform park, NatureAssetCatalog catalog)
        {
            BuildLevel4Walkways(catalog);
            BuildLevel4Playground();
            BuildLevel4Pools();
            BuildLevel4RelaxGarden(catalog);
            BuildLevel4SportsCourt();

            if (park != null && catalog != null && catalog.HasTrees)
            {
                Transform treesRoot = EnsureChildGroup(park, "Trees");
                PlantAdditionalTrees(treesRoot, catalog, 32, -35f, 35f, -35f, 35f, 0f, 0.05f, 0.72f);

                Transform bushesRoot = EnsureChildGroup(park, "Bushes");
                PlantAdditionalBushes(bushesRoot, catalog, 24, -35f, 35f, -35f, 35f);
            }
        }

        private void BuildLevel4Walkways(NatureAssetCatalog catalog)
        {
            var walkRoot = new GameObject("Level4WalkwaysAndIslands");
            walkRoot.transform.SetParent(scenicRoot, false);
            RestorationProp rp = walkRoot.AddComponent<RestorationProp>();
            rp.Configure(0.05f, 0.65f, 1f, 1f);

            Color deadStone = UiKit.Hex("#84888A");
            Color cleanStone = UiKit.Hex("#D9CEB4");
            Color deadLawn = UiKit.Hex("#747A6C");
            Color cleanLawn = UiKit.Hex("#56995C");

            // Rotonda central
            Mesh plazaDisc = TrackMesh(LowPolyMeshes.FrustumTris(6.6f, 6.6f, 0.06f, 24), "L4CenterPlaza");
            rp.AddPart(AddMeshPart(walkRoot.transform, "CenterPlaza", plazaDisc, deadStone, Vector3.zero, Quaternion.identity, Vector3.one, false), deadStone, cleanStone);

            // Anillo circular caminable (radio 11.8 m, 24 tramos)
            Mesh ringSlab = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(3.4f, 0.055f, 3.2f), true), "L4RingSlab");
            for (int i = 0; i < 24; i++)
            {
                float deg = i * 15f;
                float rad = deg * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Sin(rad) * 11.8f, 0f, Mathf.Cos(rad) * 11.8f);
                rp.AddPart(AddMeshPart(walkRoot.transform, "Ring_" + i, ringSlab, deadStone, pos, Quaternion.Euler(0f, deg, 0f), Vector3.one, false), deadStone, cleanStone);
            }

            // Caminos radiales Norte, Sur, Oeste y Diagonal NE a Piscinas
            Mesh nsPath = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(3.2f, 0.055f, 25f), true), "L4NSPath");
            Mesh wPath = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(25f, 0.055f, 3.2f), true), "L4WPath");
            Mesh nePath = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(2.8f, 0.055f, 11.0f), true), "L4NEPath");
            Mesh bridgePath = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(2.6f, 0.055f, 4.8f), true), "L4CenterLink");
            rp.AddPart(AddMeshPart(walkRoot.transform, "PathNorth", nsPath, deadStone, new Vector3(0f, 0f, 24.5f), Quaternion.identity, Vector3.one, false), deadStone, cleanStone);
            rp.AddPart(AddMeshPart(walkRoot.transform, "PathSouth", nsPath, deadStone, new Vector3(0f, 0f, -24.5f), Quaternion.identity, Vector3.one, false), deadStone, cleanStone);
            rp.AddPart(AddMeshPart(walkRoot.transform, "PathWest", wPath, deadStone, new Vector3(-24.5f, 0f, 0f), Quaternion.identity, Vector3.one, false), deadStone, cleanStone);
            rp.AddPart(AddMeshPart(walkRoot.transform, "PathPool", nePath, deadStone, new Vector3(11.8f, 0f, 11.8f), Quaternion.Euler(0f, 45f, 0f), Vector3.one, false), deadStone, cleanStone);
            rp.AddPart(AddMeshPart(walkRoot.transform, "CenterToRingN", bridgePath, deadStone, new Vector3(0f, 0f, 8.6f), Quaternion.identity, Vector3.one, false), deadStone, cleanStone);
            rp.AddPart(AddMeshPart(walkRoot.transform, "CenterToRingS", bridgePath, deadStone, new Vector3(0f, 0f, -8.6f), Quaternion.identity, Vector3.one, false), deadStone, cleanStone);
            rp.AddPart(AddMeshPart(walkRoot.transform, "CenterToRingW", bridgePath, deadStone, new Vector3(-8.6f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f), Vector3.one, false), deadStone, cleanStone);
            rp.AddPart(AddMeshPart(walkRoot.transform, "CenterToRingE", bridgePath, deadStone, new Vector3(8.6f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f), Vector3.one, false), deadStone, cleanStone);

            // 4 islas verdes interiores entre la rotonda y el anillo
            Mesh islandMesh = TrackMesh(LowPolyMeshes.FrustumTris(2.6f, 2.6f, 0.08f, 10), "L4IslandBed");
            Vector3[] islands =
            {
                new Vector3(5.8f, 0f, 5.8f),
                new Vector3(-5.8f, 0f, 5.8f),
                new Vector3(-5.8f, 0f, -5.8f),
                new Vector3(5.8f, 0f, -5.8f)
            };
            for (int i = 0; i < islands.Length; i++)
            {
                rp.AddPart(AddMeshPart(walkRoot.transform, "Island_" + i, islandMesh, deadLawn, islands[i], Quaternion.identity, Vector3.one, false), deadLawn, cleanLawn);
                if (catalog != null && catalog.HasTrees)
                {
                    SpawnQuaterniusTree(walkRoot.transform, islands[i], i % 2 == 0, false, 0.08f + i * 0.14f, catalog, "L4IslandTree_" + i, false);
                    SpawnQuaterniusBush(walkRoot.transform, islands[i] + new Vector3(1.1f, 0f, -0.9f), 0.12f + i * 0.10f, catalog, "L4IslandBush_" + i);
                }
            }

            rp.RefreshStagedPair(initialHealth);
        }

        private void BuildLevel4Playground()
        {
            var area = new GameObject("L4ChildrenPlayground");
            area.transform.SetParent(scenicRoot, false);
            area.transform.position = new Vector3(-23f, 0f, 26f);

            RestorationProp rp = area.AddComponent<RestorationProp>();
            rp.Configure(0.05f, 0.65f, 1f, 1f);

            Color deadBg = UiKit.Hex("#7D7A72");
            Color deadDark = UiKit.Hex("#5F5E5B");
            Color sandColor = UiKit.Hex("#E8D19A");
            Color woodColor = UiKit.Hex("#9B6E43");
            Color tealColor = UiKit.Hex("#2E9BA8");
            Color yellowColor = UiKit.Hex("#F4C430");
            Color coralColor = UiKit.Hex("#E65A4C");

            Mesh padMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(18.0f, 0.05f, 11.2f), true), "L4PlayPad");
            rp.AddPart(AddMeshPart(area.transform, "PlayPad", padMesh, deadBg, Vector3.zero, Quaternion.identity, Vector3.one, false), deadBg, sandColor);

            Mesh postMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.16f, 1.75f, 0.16f), true), "L4TowerPost");
            Mesh platMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(1.6f, 0.14f, 1.6f), true), "L4TowerPlat");
            Mesh roofMesh = TrackMesh(LowPolyMeshes.FrustumTris(1.25f, 0f, 0.78f, 4), "L4TowerRoof");
            Mesh bridgeMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(2.6f, 0.14f, 1.15f), true), "L4Bridge");
            Mesh chuteMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.68f, 0.12f, 2.75f), false), "L4SlideChute");

            float[] towerXs = { -4.0f, 0.0f, 4.0f };
            Color[] roofCols = { coralColor, yellowColor, tealColor };
            for (int t = 0; t < towerXs.Length; t++)
            {
                var tower = new GameObject("PlayTower_" + t);
                tower.transform.SetParent(area.transform, false);
                tower.transform.localPosition = new Vector3(towerXs[t], 0f, 0.5f);

                for (int ix = -1; ix <= 1; ix += 2)
                {
                    for (int iz = -1; iz <= 1; iz += 2)
                    {
                        rp.AddPart(AddMeshPart(tower.transform, "Post_" + ix + iz, postMesh, deadDark,
                            new Vector3(ix * 0.65f, 0f, iz * 0.65f), Quaternion.identity, Vector3.one, true), deadDark, woodColor);
                        rp.AddPart(AddMeshPart(tower.transform, "RoofPost_" + ix + iz, postMesh, deadDark,
                            new Vector3(ix * 0.65f, 1.68f, iz * 0.65f), Quaternion.identity, new Vector3(0.75f, 0.62f, 0.75f), true), deadDark, woodColor);
                    }
                }
                rp.AddPart(AddMeshPart(tower.transform, "Deck", platMesh, deadBg, new Vector3(0f, 1.68f, 0f), Quaternion.identity, Vector3.one, true), deadBg, UiKit.Hex("#785230"));
                rp.AddPart(AddMeshPart(tower.transform, "Roof", roofMesh, deadDark, new Vector3(0f, 2.75f, 0f), Quaternion.Euler(0f, 45f, 0f), Vector3.one, true), deadDark, roofCols[t]);

                var col = tower.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, 1.0f, 0f);
                col.size = new Vector3(1.6f, 2.0f, 1.6f);
            }

            // Puentes elevados conectando las 3 torres + 2 toboganes
            rp.AddPart(AddMeshPart(area.transform, "BridgeA", bridgeMesh, deadDark, new Vector3(-2.0f, 1.65f, 0.5f), Quaternion.identity, Vector3.one, true), deadDark, woodColor);
            rp.AddPart(AddMeshPart(area.transform, "BridgeB", bridgeMesh, deadDark, new Vector3(2.0f, 1.65f, 0.5f), Quaternion.identity, Vector3.one, true), deadDark, woodColor);
            rp.AddPart(AddMeshPart(area.transform, "SlideLeft", chuteMesh, deadBg, new Vector3(-5.8f, 0.96f, 0.5f), Quaternion.Euler(34f, 90f, 0f), Vector3.one, true), deadBg, coralColor);
            rp.AddPart(AddMeshPart(area.transform, "SlideFront", chuteMesh, deadBg, new Vector3(0f, 0.96f, -1.35f), Quaternion.Euler(34f, 0f, 0f), Vector3.one, true), deadBg, tealColor);

            // Extensión de columpios animados a la derecha
            Mesh topBarMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(3.2f, 0.16f, 0.16f), true), "L4SwingBar");
            Mesh ropeMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.04f, 1.80f, 0.04f), false), "L4SwingRope");
            Mesh seatMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.60f, 0.08f, 0.28f), false), "L4SwingSeat");
            var swingFrame = new GameObject("L4Swings");
            swingFrame.transform.SetParent(area.transform, false);
            swingFrame.transform.localPosition = new Vector3(6.6f, 0f, 0.5f);
            rp.AddPart(AddMeshPart(swingFrame.transform, "Bar", topBarMesh, deadDark, new Vector3(0f, 2.45f, 0f), Quaternion.identity, Vector3.one, true), deadDark, coralColor);
            rp.AddPart(AddMeshPart(swingFrame.transform, "LegL", postMesh, deadDark, new Vector3(-1.45f, 0f, 0f), Quaternion.identity, new Vector3(1f, 1.45f, 1f), true), deadDark, woodColor);
            rp.AddPart(AddMeshPart(swingFrame.transform, "LegR", postMesh, deadDark, new Vector3(1.45f, 0f, 0f), Quaternion.identity, new Vector3(1f, 1.45f, 1f), true), deadDark, woodColor);
            for (int p = 0; p < 2; p++)
            {
                var pivot = new GameObject("L4SwingPivot_" + p);
                pivot.transform.SetParent(swingFrame.transform, false);
                pivot.transform.localPosition = new Vector3((p == 0 ? -0.7f : 0.7f), 2.48f, 0f);
                rp.AddPart(AddMeshPart(pivot.transform, "RopeL", ropeMesh, deadBg, new Vector3(-0.22f, -0.90f, 0f), Quaternion.identity, Vector3.one, false), deadBg, deadDark);
                rp.AddPart(AddMeshPart(pivot.transform, "RopeR", ropeMesh, deadBg, new Vector3(0.22f, -0.90f, 0f), Quaternion.identity, Vector3.one, false), deadBg, deadDark);
                rp.AddPart(AddMeshPart(pivot.transform, "Seat", seatMesh, deadDark, new Vector3(0f, -1.80f, 0f), Quaternion.identity, Vector3.one, true), deadDark, roofCols[p]);
                swingPivots.Add(pivot.transform);
            }

            // Arenero cuadrado grande separado en (-27, 0, 16.5) según el plano
            var sandbox = new GameObject("L4SquareSandbox");
            sandbox.transform.SetParent(scenicRoot, false);
            sandbox.transform.position = new Vector3(-27f, 0f, 16.5f);
            Mesh sbFrame = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(4.2f, 0.28f, 4.2f), true), "L4SandboxFrame");
            Mesh sbSand = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(3.75f, 0.32f, 3.75f), true), "L4SandboxFill");
            Mesh toyBall = TrackMesh(LowPolyMeshes.IcosphereTris(0.22f, 1, 0.02f, 65), "L4SandToy");
            rp.AddPart(AddMeshPart(sandbox.transform, "Frame", sbFrame, deadDark, Vector3.zero, Quaternion.identity, Vector3.one, false), deadDark, woodColor);
            rp.AddPart(AddMeshPart(sandbox.transform, "Sand", sbSand, deadBg, Vector3.zero, Quaternion.identity, Vector3.one, false), deadBg, UiKit.Hex("#F3DC9E"));
            rp.AddPart(AddMeshPart(sandbox.transform, "BallA", toyBall, deadDark, new Vector3(-0.7f, 0.45f, 0.5f), Quaternion.identity, Vector3.one, false), deadDark, coralColor);
            rp.AddPart(AddMeshPart(sandbox.transform, "BallB", toyBall, deadDark, new Vector3(0.8f, 0.45f, -0.6f), Quaternion.identity, Vector3.one, false), deadDark, tealColor);

            rp.RefreshStagedPair(initialHealth);
        }

        private void BuildLevel4Pools()
        {
            var area = new GameObject("L4RelaxationPools");
            area.transform.SetParent(scenicRoot, false);
            area.transform.position = new Vector3(23f, 0f, 24.5f);

            RestorationProp rp = area.AddComponent<RestorationProp>();
            rp.Configure(0.06f, 0.72f, 1f, 1f);

            Color deadDeck = UiKit.Hex("#838688");
            Color cleanDeck = UiKit.Hex("#E3D9C4");
            Color deadWater = UiKit.Hex("#5B6859");
            Color cleanWater = UiKit.Hex("#32B8E0");
            Color deadTrim = UiKit.Hex("#737678");
            Color whiteTrim = UiKit.Hex("#F5F8FA");
            Color skyUmbrella = UiKit.Hex("#4FAAD9");

            Mesh deckMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(20.0f, 0.055f, 15.0f), true), "L4PoolDeck");
            rp.AddPart(AddMeshPart(area.transform, "Deck", deckMesh, deadDeck, Vector3.zero, Quaternion.identity, Vector3.one, false), deadDeck, cleanDeck);

            // Piscina en forma de riñón / doble lóbulo conectada
            Vector3[] lobeOffsets = { new Vector3(-3.4f, 0.05f, 0.5f), new Vector3(3.2f, 0.05f, -0.7f) };
            float[] lobeRadii = { 4.85f, 4.35f };
            for (int i = 0; i < 2; i++)
            {
                float r = lobeRadii[i];
                Mesh copingMesh = TrackMesh(LowPolyMeshes.FrustumTris(r + 0.50f, r + 0.50f, 0.06f, 20), "L4PoolCoping_" + i);
                Mesh waterMesh = TrackMesh(LowPolyMeshes.FrustumTris(r, r, 0.085f, 20), "L4PoolWater_" + i);
                rp.AddPart(AddMeshPart(area.transform, "Coping_" + i, copingMesh, deadTrim, lobeOffsets[i], Quaternion.identity, Vector3.one, false), deadTrim, whiteTrim);
                rp.AddPart(AddMeshPart(area.transform, "Water_" + i, waterMesh, deadWater, lobeOffsets[i], Quaternion.identity, Vector3.one, false), deadWater, cleanWater);

                // Collider seguro solo dentro del agua profunda para no atravesar el fondo
                var basinGo = new GameObject("PoolGuard_" + i);
                basinGo.transform.SetParent(area.transform, false);
                basinGo.transform.localPosition = lobeOffsets[i];
                var col = basinGo.AddComponent<CapsuleCollider>();
                col.radius = r - 0.55f;
                col.height = 2.0f;
                col.center = new Vector3(0f, 0.8f, 0f);
            }

            // Tumbonas blancas y sombrillas celestes alrededor de la piscina
            Mesh loungerMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.75f, 0.24f, 1.75f), true), "L4SunLounger");
            Mesh loungerBack = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.72f, 0.42f, 0.14f), true), "L4LoungerBack");
            Vector3[] loungerSpots =
            {
                new Vector3(-7.5f, 0.055f, -5.6f), new Vector3(-4.5f, 0.055f, -5.8f),
                new Vector3(-1.5f, 0.055f, -6.0f), new Vector3(1.5f, 0.055f, -6.0f),
                new Vector3(4.5f, 0.055f, -5.8f),  new Vector3(-7.0f, 0.055f, 6.2f),
                new Vector3(-4.0f, 0.055f, 6.4f),  new Vector3(3.2f, 0.055f, 5.6f),
                new Vector3(8.6f, 0.055f, 0.4f),   new Vector3(8.6f, 0.055f, -3.2f)
            };
            float[] loungerYaws = { 18f, 8f, 0f, 0f, -15f, 175f, 185f, 160f, 90f, 90f };
            for (int i = 0; i < loungerSpots.Length; i++)
            {
                var lGo = new GameObject("Lounger_" + i);
                lGo.transform.SetParent(area.transform, false);
                lGo.transform.localPosition = loungerSpots[i];
                lGo.transform.localRotation = Quaternion.Euler(0f, loungerYaws[i], 0f);
                rp.AddPart(AddMeshPart(lGo.transform, "Bed", loungerMesh, deadTrim, Vector3.zero, Quaternion.identity, Vector3.one, true), deadTrim, whiteTrim);
                rp.AddPart(AddMeshPart(lGo.transform, "Back", loungerBack, deadWater, new Vector3(0f, 0.24f, -0.72f), Quaternion.Euler(-22f, 0f, 0f), Vector3.one, false), deadWater, UiKit.Hex("#6ACCEC"));
            }

            Mesh uPoleMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.06f, 2.0f, 0.06f), true), "L4PoolUPole");
            Mesh uTopMesh = TrackMesh(LowPolyMeshes.FrustumTris(1.25f, 0f, 0.46f, 8), "L4PoolUTop");
            Vector3[] parasolSpots =
            {
                new Vector3(-6.0f, 0.055f, -5.7f), new Vector3(3.0f, 0.055f, -5.9f),
                new Vector3(-5.5f, 0.055f, 6.3f),  new Vector3(8.5f, 0.055f, -1.4f),
                new Vector3(4.5f, 0.055f, 5.4f)
            };
            for (int i = 0; i < parasolSpots.Length; i++)
            {
                rp.AddPart(AddMeshPart(area.transform, "ParasolPole_" + i, uPoleMesh, deadTrim, parasolSpots[i], Quaternion.identity, Vector3.one, false), deadTrim, whiteTrim);
                rp.AddPart(AddMeshPart(area.transform, "ParasolTop_" + i, uTopMesh, deadWater, parasolSpots[i] + new Vector3(0f, 1.85f, 0f), Quaternion.identity, Vector3.one, true), deadWater, skyUmbrella);
            }

            rp.RefreshStagedPair(initialHealth);
        }

        private void BuildLevel4RelaxGarden(NatureAssetCatalog catalog)
        {
            var area = new GameObject("L4RelaxationGarden");
            area.transform.SetParent(scenicRoot, false);
            area.transform.position = new Vector3(-23f, 0f, -23f);

            RestorationProp rp = area.AddComponent<RestorationProp>();
            rp.Configure(0.05f, 0.65f, 1f, 1f);

            Color deadStone = UiKit.Hex("#828688");
            Color cleanStone = UiKit.Hex("#DFD4B8");
            Color deadPlanter = UiKit.Hex("#787D72");
            Color cleanPlanter = UiKit.Hex("#3E8F4E");
            Color deadWater = UiKit.Hex("#6B5A3C");
            Color cleanWater = UiKit.Hex("#3BA8DB");

            Mesh plazaMesh = TrackMesh(LowPolyMeshes.FrustumTris(5.6f, 5.6f, 0.06f, 20), "L4GardenPlaza");
            Mesh planterMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(1.25f, 0.34f, 0.50f), true), "L4GardenCurb");
            Mesh basinMesh = TrackMesh(LowPolyMeshes.FrustumTris(1.9f, 1.75f, 0.55f, 14), "L4GardenBasin");
            Mesh waterMesh = TrackMesh(LowPolyMeshes.FrustumTris(1.70f, 1.70f, 0.04f, 14), "L4GardenWater");
            Mesh pillarMesh = TrackMesh(LowPolyMeshes.FrustumTris(0.28f, 0.20f, 1.25f, 8), "L4GardenPillar");

            rp.AddPart(AddMeshPart(area.transform, "Plaza", plazaMesh, deadStone, Vector3.zero, Quaternion.identity, Vector3.one, false), deadStone, cleanStone);
            rp.AddPart(AddMeshPart(area.transform, "Basin", basinMesh, deadStone, new Vector3(0f, 0.06f, 0f), Quaternion.identity, Vector3.one, true), deadStone, UiKit.Hex("#B2B7B8"));
            rp.AddPart(AddMeshPart(area.transform, "GardenBasinLiquid", waterMesh, deadWater, new Vector3(0f, 0.55f, 0f), Quaternion.identity, Vector3.one, false), deadWater, cleanWater);
            rp.AddPart(AddMeshPart(area.transform, "Pillar", pillarMesh, deadStone, new Vector3(0f, 0.06f, 0f), Quaternion.identity, Vector3.one, true), deadStone, UiKit.Hex("#B2B7B8"));

            for (int i = 0; i < 12; i++)
            {
                float rad = i * (360f / 12f) * Mathf.Deg2Rad;
                Vector3 lp = new Vector3(Mathf.Sin(rad) * 3.1f, 0.06f, Mathf.Cos(rad) * 3.1f);
                rp.AddPart(AddMeshPart(area.transform, "Planter_" + i, planterMesh, deadPlanter, lp, Quaternion.Euler(0f, i * 30f, 0f), Vector3.one, false), deadPlanter, cleanPlanter);
                if (catalog != null && catalog.flowers != null && catalog.flowers.Length > 0 && i % 2 == 0)
                {
                    Vector3 wp = area.transform.TransformPoint(lp + new Vector3(0f, 0.32f, 0f));
                    SpawnScaledModel(Pick(catalog.flowers), area.transform, wp, 0.45f);
                }
            }

            // 6 bancas dispuestas en círculo mirando hacia el jardín central
            for (int b = 0; b < 6; b++)
            {
                float deg = b * 60f + 15f;
                float rad = deg * Mathf.Deg2Rad;
                Vector3 bPos = area.transform.position + new Vector3(Mathf.Sin(rad) * 6.2f, 0f, Mathf.Cos(rad) * 6.2f);
                SpawnCanvaBench(area.transform, bPos, deg + 180f, "L4GardenBench_" + b);
            }

            rp.RefreshStagedPair(initialHealth);
        }

        private void BuildLevel4SportsCourt()
        {
            var area = new GameObject("L4SportsCourt");
            area.transform.SetParent(scenicRoot, false);
            area.transform.position = new Vector3(23f, 0f, -24f);

            RestorationProp rp = area.AddComponent<RestorationProp>();
            rp.Configure(0.05f, 0.65f, 1f, 1f);

            Color deadConc = UiKit.Hex("#7D807D");
            Color cleanConc = UiKit.Hex("#C9C3B4");
            Color deadTurf = UiKit.Hex("#6C7667");
            Color cleanTurf = UiKit.Hex("#439B4B");
            Color deadLine = UiKit.Hex("#AEB2AA");
            Color whiteLine = Color.white;

            Mesh apronMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(22.6f, 0.04f, 15.2f), true), "L4CourtApron");
            Mesh turfMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(20.4f, 0.065f, 13.0f), true), "L4CourtTurf");
            rp.AddPart(AddMeshPart(area.transform, "Apron", apronMesh, deadConc, Vector3.zero, Quaternion.identity, Vector3.one, false), deadConc, cleanConc);
            rp.AddPart(AddMeshPart(area.transform, "Turf", turfMesh, deadTurf, new Vector3(0f, 0.01f, 0f), Quaternion.identity, Vector3.one, false), deadTurf, cleanTurf);

            // Líneas blancas pintadas sobre el campo verde
            Mesh lineH = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(19.6f, 0.018f, 0.14f), true), "L4CourtLineH");
            Mesh lineV = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.14f, 0.018f, 12.2f), true), "L4CourtLineV");
            Mesh keyW = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(3.6f, 0.018f, 0.14f), true), "L4CourtKeyW");
            Mesh keyV = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.14f, 0.018f, 4.4f), true), "L4CourtKeyV");
            Mesh circleSeg = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.75f, 0.018f, 0.13f), true), "L4CourtCircleSeg");

            rp.AddPart(AddMeshPart(area.transform, "BorderN", lineH, deadLine, new Vector3(0f, 0.075f, 6.0f), Quaternion.identity, Vector3.one, false), deadLine, whiteLine);
            rp.AddPart(AddMeshPart(area.transform, "BorderS", lineH, deadLine, new Vector3(0f, 0.075f, -6.0f), Quaternion.identity, Vector3.one, false), deadLine, whiteLine);
            rp.AddPart(AddMeshPart(area.transform, "BorderW", lineV, deadLine, new Vector3(-9.75f, 0.075f, 0f), Quaternion.identity, Vector3.one, false), deadLine, whiteLine);
            rp.AddPart(AddMeshPart(area.transform, "BorderE", lineV, deadLine, new Vector3(9.75f, 0.075f, 0f), Quaternion.identity, Vector3.one, false), deadLine, whiteLine);
            rp.AddPart(AddMeshPart(area.transform, "HalfLine", lineV, deadLine, new Vector3(0f, 0.075f, 0f), Quaternion.identity, Vector3.one, false), deadLine, whiteLine);

            for (int c = 0; c < 16; c++)
            {
                float deg = c * 22.5f;
                float rad = deg * Mathf.Deg2Rad;
                rp.AddPart(AddMeshPart(area.transform, "CenterRing_" + c, circleSeg, deadLine,
                    new Vector3(Mathf.Sin(rad) * 1.9f, 0.075f, Mathf.Cos(rad) * 1.9f), Quaternion.Euler(0f, deg, 0f), Vector3.one, false), deadLine, whiteLine);
            }

            float[] sides = { -1f, 1f };
            for (int s = 0; s < 2; s++)
            {
                float sx = sides[s];
                rp.AddPart(AddMeshPart(area.transform, "KeyTop_" + s, keyW, deadLine, new Vector3(sx * 7.95f, 0.075f, 2.2f), Quaternion.identity, Vector3.one, false), deadLine, whiteLine);
                rp.AddPart(AddMeshPart(area.transform, "KeyBot_" + s, keyW, deadLine, new Vector3(sx * 7.95f, 0.075f, -2.2f), Quaternion.identity, Vector3.one, false), deadLine, whiteLine);
                rp.AddPart(AddMeshPart(area.transform, "KeyMid_" + s, keyV, deadLine, new Vector3(sx * 6.15f, 0.075f, 0f), Quaternion.identity, Vector3.one, false), deadLine, whiteLine);
            }

            // 2 Canastas de baloncesto en los extremos Oeste y Este
            Mesh poleMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.16f, 3.2f, 0.16f), true), "L4HoopPole");
            Mesh neckMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.12f, 0.12f, 0.85f), true), "L4HoopNeck");
            Mesh boardMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(1.35f, 0.95f, 0.08f), true), "L4HoopBoard");
            Mesh rimMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.55f, 0.07f, 0.55f), false), "L4HoopRim");

            for (int h = 0; h < 2; h++)
            {
                var hoop = new GameObject("BasketballHoop_" + h);
                hoop.transform.SetParent(area.transform, false);
                hoop.transform.localPosition = new Vector3(h == 0 ? -9.8f : 9.8f, 0f, 0f);
                hoop.transform.localRotation = Quaternion.Euler(0f, h == 0 ? 90f : 270f, 0f);

                rp.AddPart(AddMeshPart(hoop.transform, "Pole", poleMesh, deadLine, Vector3.zero, Quaternion.identity, Vector3.one, true), deadLine, UiKit.Hex("#43494E"));
                rp.AddPart(AddMeshPart(hoop.transform, "Neck", neckMesh, deadLine, new Vector3(0f, 2.85f, 0.42f), Quaternion.identity, Vector3.one, false), deadLine, UiKit.Hex("#43494E"));
                rp.AddPart(AddMeshPart(hoop.transform, "Board", boardMesh, deadLine, new Vector3(0f, 2.60f, 0.85f), Quaternion.identity, Vector3.one, true), deadLine, whiteLine);
                rp.AddPart(AddMeshPart(hoop.transform, "Rim", rimMesh, deadLine, new Vector3(0f, 2.75f, 1.18f), Quaternion.identity, Vector3.one, false), deadLine, UiKit.Hex("#EA6832"));

                var col = hoop.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, 1.4f, 0f);
                col.size = new Vector3(0.45f, 2.8f, 0.45f);
            }

            // Balón de fútbol pateable en el centro de la cancha (encima del césped y = 0.075)
            var ballGo = new GameObject("InteractiveSoccerBall");
            ballGo.transform.SetParent(area.transform, false);
            ballGo.transform.position = new Vector3(23f, 0.415f, -24f);
            Mesh ballMesh = TrackMesh(LowPolyMeshes.IcosphereTris(0.34f, 1, 0.02f, 22), "SoccerBallSphere");
            Mesh patchMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.24f, 0.24f, 0.70f), false), "SoccerBallStripe");
            AddMeshPart(ballGo.transform, "Shell", ballMesh, Color.white, Vector3.zero, Quaternion.identity, Vector3.one, true);
            AddMeshPart(ballGo.transform, "BandA", patchMesh, UiKit.Hex("#25282C"), Vector3.zero, Quaternion.identity, Vector3.one, false);
            AddMeshPart(ballGo.transform, "BandB", patchMesh, UiKit.Hex("#25282C"), Vector3.zero, Quaternion.Euler(0f, 90f, 0f), Vector3.one, false);

            KickableBall kb = ballGo.AddComponent<KickableBall>();
            kb.Configure(new Vector2(13.2f, -30.0f), new Vector2(32.8f, -18.0f), 0.34f);

            rp.RefreshStagedPair(initialHealth);
        }

        private void SpawnScatteredBins(string levelKey)
        {
            GameObject binsRoot = FindRootObject("Bins");
            if (binsRoot == null) return;

            var templates = new Dictionary<WasteType, BinController>();
            BinController[] baseBins = binsRoot.GetComponentsInChildren<BinController>(false);
            for (int i = 0; i < baseBins.Length; i++)
            {
                BinController b = baseBins[i];
                if (b != null && !templates.ContainsKey(b.AcceptedType))
                {
                    templates[b.AcceptedType] = b;
                }
            }
            if (templates.Count == 0) return;

            var container = new GameObject("ScatteredSingleBins");
            container.transform.SetParent(scenicRoot, false);

            var spots = new List<(WasteType type, Vector3 pos, float yaw)>();
            if (levelKey == "Park_Prototype")
            {
                spots.Add((WasteType.Organic, new Vector3(12.0f, 0f, 17.4f), 110f));
                spots.Add((WasteType.Plastic, new Vector3(23.8f, 0f, 19.2f), 200f));
                spots.Add((WasteType.Plastic, new Vector3(-13.0f, 0f, 21.0f), 90f));
                spots.Add((WasteType.Paper, new Vector3(-19.0f, 0f, 18.8f), 180f));
                spots.Add((WasteType.Glass, new Vector3(12.2f, 0f, -10.4f), 260f));
                spots.Add((WasteType.Organic, new Vector3(-4.6f, 0f, -15.8f), 90f));
                spots.Add((WasteType.Paper, new Vector3(4.8f, 0f, 22.8f), 270f));
            }
            else if (levelKey == "Level2_Rio")
            {
                spots.Add((WasteType.Plastic, new Vector3(-3.8f, 0f, -17.6f), 180f));
                spots.Add((WasteType.Glass, new Vector3(15.5f, 0f, -17.6f), 180f));
                spots.Add((WasteType.Hazardous, new Vector3(-17.5f, 0f, -17.6f), 180f));
                spots.Add((WasteType.Organic, new Vector3(4.4f, 0f, -30.2f), 0f));
                spots.Add((WasteType.Paper, new Vector3(-14.2f, 0f, -30.2f), 0f));
            }
            else if (levelKey == "Level3_Mercado")
            {
                spots.Add((WasteType.Organic, new Vector3(-12.6f, 0f, 25.5f), 90f));
                spots.Add((WasteType.Paper, new Vector3(12.6f, 0f, 25.5f), 270f));
                spots.Add((WasteType.Glass, new Vector3(-11.8f, 0f, 32.8f), 120f));
                spots.Add((WasteType.Plastic, new Vector3(11.8f, 0f, 32.8f), 240f));
                spots.Add((WasteType.Hazardous, new Vector3(4.6f, 0f, 16.2f), 270f));
            }
            else if (levelKey == "Level4")
            {
                spots.Add((WasteType.Plastic, new Vector3(10.6f, 0f, -16.8f), 315f));
                spots.Add((WasteType.Organic, new Vector3(12.8f, 0f, 18.2f), 220f));
                spots.Add((WasteType.Paper, new Vector3(-13.2f, 0f, 19.8f), 135f));
                spots.Add((WasteType.Glass, new Vector3(-16.2f, 0f, -16.2f), 45f));
                spots.Add((WasteType.Hazardous, new Vector3(-9.5f, 0f, 5.2f), 120f));
            }

            for (int i = 0; i < spots.Count; i++)
            {
                var entry = spots[i];
                if (!templates.TryGetValue(entry.type, out BinController template) || template == null) continue;

                Vector3 pos = entry.pos;
                if (IsNearAny(pos, blockedTrash, 1.5f))
                {
                    pos += new Vector3(1.6f, 0f, 0f);
                }

                GameObject clone = Instantiate(template.gameObject, container.transform);
                clone.name = "ScatteredBin_" + entry.type + "_" + i;
                clone.transform.position = new Vector3(pos.x, template.transform.position.y, pos.z);
                clone.transform.rotation = Quaternion.Euler(0f, entry.yaw, 0f);
                blockedBins.Add(pos);
            }
        }

        private void CollectProtectedZones(Transform park)
        {
            blockedTrash.Clear();
            blockedBins.Clear();
            blockedProps.Clear();
            blockedTrees.Clear();
            blockedBushes.Clear();
            blockedNpcs.Clear();

            TrashItem[] trashItems = FindObjectsByType<TrashItem>();
            for (int i = 0; i < trashItems.Length; i++)
            {
                if (trashItems[i] != null) blockedTrash.Add(trashItems[i].transform.position);
            }

            BinController[] bins = FindObjectsByType<BinController>();
            for (int i = 0; i < bins.Length; i++)
            {
                if (bins[i] != null) blockedBins.Add(bins[i].transform.position);
            }

            NpcTalker[] npcs = FindObjectsByType<NpcTalker>();
            for (int i = 0; i < npcs.Length; i++)
            {
                if (npcs[i] != null) blockedNpcs.Add(npcs[i].transform.position);
            }

            PlayerController pc = FindAnyObjectByType<PlayerController>();
            if (pc != null) blockedNpcs.Add(pc.transform.position);
            blockedNpcs.Add(Vector3.zero);

            if (park == null) return;

            CollectChildPositions(park.Find("Trees"), blockedTrees);
            CollectChildPositions(park.Find("Bushes"), blockedBushes);
            CollectChildPositions(park.Find("Benches"), blockedProps);
            CollectChildPositions(park.Find("Lamps"), blockedProps);
        }

        private static void CollectChildPositions(Transform parent, List<Vector3> dst)
        {
            if (parent == null) return;
            for (int i = 0; i < parent.childCount; i++)
            {
                dst.Add(parent.GetChild(i).position);
            }
        }

        private bool TryFindClearSpot(
            float minX,
            float maxX,
            float minZ,
            float maxZ,
            float treeSpacing,
            float trashSpacing,
            bool isTree,
            out Vector3 result)
        {
            for (int attempt = 0; attempt < 36; attempt++)
            {
                float x = Rand(minX, maxX);
                float z = Rand(minZ, maxZ);
                Vector3 candidate = new Vector3(x, 0f, z);

                if (Mathf.Abs(x) < 3.6f || Mathf.Abs(z) < 3.6f) continue; // caminos principales
                if (Vector2.Distance(new Vector2(x, z), new Vector2(0f, 28f)) < 7.6f) continue; // fuente y plaza
                if (Vector2.Distance(new Vector2(x, z), new Vector2(16f, -12f)) < 6.4f) continue; // estanque
                string sceneName = SceneManager.GetActiveScene().name;
                bool isLevel4 = LevelCatalog.IsLevel4Active;
                if (sceneName == "Level2_Rio" && z >= -29.8f && z <= -18.2f) continue; // río
                if (sceneName == "Level3_Mercado" && Vector2.Distance(new Vector2(x, z), new Vector2(0f, 28f)) < 13.5f) continue; // puestos
                if (isLevel4 && IsInsideLevel4LandmarkZone(x, z, 1.8f)) continue;
                if (!isLevel4 && sceneName == "Park_Prototype")
                {
                    if (Mathf.Abs(x - PlaygroundCenter.x) < PlaygroundHalfSize.x + 1.4f
                        && Mathf.Abs(z - PlaygroundCenter.y) < PlaygroundHalfSize.y + 1.4f) continue;
                    if (Mathf.Abs(x - ShopsCenter.x) < ShopsHalfSize.x + 1.4f
                        && Mathf.Abs(z - ShopsCenter.y) < ShopsHalfSize.y + 1.4f) continue;
                }

                if (IsNearAny(candidate, blockedNpcs, 4.4f)) continue;
                if (IsNearAny(candidate, blockedBins, 4.2f)) continue;
                if (IsNearAny(candidate, blockedTrash, trashSpacing)) continue;
                if (IsNearAny(candidate, blockedProps, 2.2f)) continue;
                if (IsNearAny(candidate, blockedTrees, isTree ? treeSpacing : 1.7f)) continue;
                if (!isTree && IsNearAny(candidate, blockedBushes, 1.8f)) continue;

                result = candidate;
                return true;
            }

            result = Vector3.zero;
            return false;
        }

        private bool IsFurnitureSpotClear(Vector3 candidate, float radius)
        {
            return !IsNearAny(candidate, blockedTrash, radius)
                   && !IsNearAny(candidate, blockedProps, radius)
                   && !IsNearAny(candidate, blockedBins, 2.5f);
        }

        private static bool IsNearAny(Vector3 candidate, List<Vector3> points, float minDist)
        {
            float sqr = minDist * minDist;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 d = candidate - points[i];
                d.y = 0f;
                if (d.sqrMagnitude < sqr) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ UTILIDADES DE MALLA, TEXTURA Y ESCALADO

        private GameObject SpawnScaledModel(GameObject prefab, Transform parent, Vector3 worldPos, float targetHeight)
        {
            GameObject instance = Instantiate(prefab, parent);
            instance.transform.position = worldPos;
            instance.transform.rotation = Quaternion.Euler(0f, Rand(0f, 360f), 0f);
            instance.transform.localScale = Vector3.one;

            Bounds b = MeasureRenderers(instance);
            if (b.size.y > 0.001f)
            {
                float s = Mathf.Clamp(targetHeight / b.size.y, 0.05f, 20f);
                instance.transform.localScale = Vector3.one * s;
                b = MeasureRenderers(instance);
                instance.transform.position += Vector3.up * (worldPos.y - b.min.y);
            }
            return instance;
        }

        private Texture2D BuildStripedTexture(string texName, Color colorA, Color colorB)
        {
            const int w = 128;
            const int h = 16;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = texName,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Repeat
            };

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool firstHalf = x < (w / 2);
                    tex.SetPixel(x, y, firstHalf ? colorA : colorB);
                }
            }
            tex.Apply();
            ownedTextures.Add(tex);
            return tex;
        }

        private Material CreateTexturedLitMaterial(string matName, Texture2D mainTex, float smoothness)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (shader == null) shader = Shader.Find("Sprites/Default");

            var mat = new Material(shader) { name = matName };
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", mainTex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            mat.enableInstancing = true;
            ownedMaterials.Add(mat);
            return mat;
        }

        private Mesh CreateBoxWithPlanarStripesMesh(Vector3 size, bool pivotBottom, float stripeRepeats)
        {
            List<Vector3> verts = LowPolyMeshes.BoxTris(size, pivotBottom);
            Mesh mesh = LowPolyMeshes.ToMesh(verts, "StripedAwningBox");

            var uvs = new Vector2[verts.Count];
            float invW = 1f / Mathf.Max(0.01f, size.x);
            float invD = 1f / Mathf.Max(0.01f, size.z);
            for (int i = 0; i < verts.Count; i++)
            {
                float u = (verts[i].x * invW + 0.5f) * stripeRepeats;
                float v = verts[i].z * invD + 0.5f;
                uvs[i] = new Vector2(u, v);
            }
            mesh.SetUVs(0, uvs);
            ownedMeshes.Add(mesh);
            return mesh;
        }

        private Mesh TrackMesh(List<Vector3> tris, string meshName)
        {
            Mesh mesh = LowPolyMeshes.ToMesh(tris, meshName);
            ownedMeshes.Add(mesh);
            return mesh;
        }

        private void AddStaticMeshPart(Transform parent, string partName, List<Vector3> tris, Material mat, Vector3 localPos, bool castShadows)
        {
            Mesh mesh = TrackMesh(tris, partName + "_" + createdCount++);
            AddMeshPart(parent, partName, mesh, mat, localPos, Quaternion.identity, Vector3.one, castShadows);
        }

        private static MeshRenderer AddMeshPart(
            Transform parent,
            string partName,
            Mesh mesh,
            Color color,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 localScale,
            bool castShadows)
        {
            return AddMeshPart(parent, partName, mesh, EcoFx.LitColor(color, 0.14f), localPos, localRot, localScale, castShadows);
        }

        private static MeshRenderer AddMeshPart(
            Transform parent,
            string partName,
            Mesh mesh,
            Material material,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 localScale,
            bool castShadows)
        {
            var go = new GameObject(partName, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;

            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return mr;
        }

        private static Bounds MeasureRenderers(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                if (renderers[i] != null) b.Encapsulate(renderers[i].bounds);
            }
            return b;
        }

        private static GameObject[] CombineArrays(GameObject[] a, GameObject[] b)
        {
            int lenA = a != null ? a.Length : 0;
            int lenB = b != null ? b.Length : 0;
            if (lenA == 0 && lenB == 0) return Array.Empty<GameObject>();
            var merged = new GameObject[lenA + lenB];
            if (lenA > 0) Array.Copy(a, 0, merged, 0, lenA);
            if (lenB > 0) Array.Copy(b, 0, merged, lenA, lenB);
            return merged;
        }

        private static Transform EnsureChildGroup(Transform parent, string childName)
        {
            Transform existing = parent.Find(childName);
            if (existing != null) return existing;
            var go = new GameObject(childName);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static List<Transform> SnapshotChildren(Transform root)
        {
            var list = new List<Transform>(root.childCount);
            for (int i = 0; i < root.childCount; i++) list.Add(root.GetChild(i));
            return list;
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

        private GameObject Pick(GameObject[] pool) => pool[rng.Next(pool.Length)];
        private float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);
    }
}
