using System.Collections.Generic;
using EcoGenesis.Core;
using EcoGenesis.Data;
using EcoGenesis.Interaction;
using EcoGenesis.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EcoGenesis.Environment
{
    /// <summary>
    /// Da vida inmediata y vistosa a la restauración ambiental:
    /// 1) Cada residuo recogido hace brotar al instante flores, pasto y destellos verdes justo donde estaba la basura.
    /// 2) Niveles 1 y 2 reciben brotes tempranos, flores sobre los arbustos, copas floridas y flores silvestres
    ///    al estilo del Nivel 3 para que cada acción se note desde el primer minuto.
    /// 3) Al clasificar bien un residuo, las plantas cercanas que están creciendo brillan con destellos vivos.
    /// </summary>
    public class LivingBloomRestoration : MonoBehaviour
    {
        private sealed class GrowingPatch
        {
            public Transform root;
            public Vector3 targetScale;
            public float elapsed;
            public float duration;
            public float baseYaw;
            public float swayPhase;
        }

        private sealed class SwayNode
        {
            public Transform target;
            public float baseYaw;
            public float phase;
        }

        private static readonly Color[] FlowerColors =
        {
            UiKit.Hex("#F58BB0"), // rosa cerezo
            UiKit.Hex("#F7D44C"), // amarillo vivo
            UiKit.Hex("#7DBBF5"), // azul cielo
            UiKit.Hex("#FA8A66"), // coral cálido
            UiKit.Hex("#FFF7E8"), // blanco crema
            UiKit.Hex("#C79BF2")  // lavanda
        };

        private static readonly Color[] LeafGreens =
        {
            UiKit.Hex("#42A84E"),
            UiKit.Hex("#5BC459"),
            UiKit.Hex("#358E47")
        };

        private static Mesh grassTuftMesh;
        private static Mesh stemMesh;
        private static Mesh petalRingMesh;
        private static Mesh flowerCenterMesh;
        private static Mesh blossomClusterMesh;
        private static Mesh shrubMesh;

        private readonly List<GrowingPatch> animatingPatches = new List<GrowingPatch>();
        private readonly List<SwayNode> swayingPlants = new List<SwayNode>();
        private readonly List<RestorationProp> trackableProps = new List<RestorationProp>();

        private Transform bloomRoot;
        private Transform playerTransform;
        private EnvironmentalManager environment;
        private int pickupCounter;
        private System.Random rng;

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
            if (FindAnyObjectByType<LivingBloomRestoration>() != null) return;
            var go = new GameObject("LivingBloomRestoration");
            go.AddComponent<LivingBloomRestoration>();
        }

        private void Awake()
        {
            EnsureMeshes();
            var rootGo = new GameObject("LivingBloomRoot");
            rootGo.transform.SetParent(transform, false);
            bloomRoot = rootGo.transform;
        }

        private void OnEnable()
        {
            GameEvents.TrashCollected += OnTrashCollected;
            GameEvents.TrashSorted += OnTrashSorted;
        }

        private void OnDisable()
        {
            GameEvents.TrashCollected -= OnTrashCollected;
            GameEvents.TrashSorted -= OnTrashSorted;
        }

        private void Start()
        {
            environment = FindAnyObjectByType<EnvironmentalManager>();
            PlayerController pc = FindAnyObjectByType<PlayerController>();
            playerTransform = pc != null ? pc.transform : null;

            string sceneName = SceneManager.GetActiveScene().name;
            rng = new System.Random(sceneName.GetHashCode() ^ 7331);

            float currentHealth = environment != null ? environment.Health01 : 0.05f;

            if (sceneName == "Park_Prototype" || sceneName == "Level2_Rio")
            {
                EnhanceLevelVegetation(currentHealth);
            }

            RestorationProp[] allProps = FindObjectsByType<RestorationProp>();
            for (int i = 0; i < allProps.Length; i++)
            {
                if (allProps[i] != null) trackableProps.Add(allProps[i]);
            }
        }

        // ------------------------------------------------------------------ BROTE INMEDIATO AL RECOGER

        private void OnTrashCollected(TrashData data)
        {
            pickupCounter++;
            Vector3 rawSpot = TrashItem.LastCollectedPosition;
            if (rawSpot == Vector3.zero && playerTransform != null)
                rawSpot = playerTransform.position;

            Vector3 groundPos = SnapToGround(rawSpot);
            SpawnPickupBloom(groundPos, pickupCounter % 3 == 0);

            EcoFx.Sparkle(groundPos + Vector3.up * 0.28f, new Color(0.45f, 1f, 0.55f), 14, 0.45f);
            EcoFx.LeafBurst(groundPos + Vector3.up * 0.22f, 10);
        }

        private void SpawnPickupBloom(Vector3 groundPos, bool includeMiniShrub)
        {
            var patchGo = new GameObject("PickupBloom_" + pickupCounter);
            Transform patch = patchGo.transform;
            patch.SetParent(bloomRoot, false);
            patch.position = groundPos;

            float baseYaw = Random.Range(0f, 360f);
            patch.rotation = Quaternion.Euler(0f, baseYaw, 0f);
            patch.localScale = Vector3.one * 0.01f;

            // 1. Mata de pasto verde vivo en el centro
            Color green = LeafGreens[Random.Range(0, LeafGreens.Length)];
            CreateMeshPart("GrassTuft", patch, grassTuftMesh, Vector3.zero, Quaternion.identity,
                Vector3.one * Random.Range(0.75f, 1.05f), green);

            // 2. Dos o tres flores de colores alrededor
            int flowerCount = Random.Range(2, 4);
            for (int i = 0; i < flowerCount; i++)
            {
                float angle = (i * (360f / flowerCount) + Random.Range(-25f, 25f)) * Mathf.Deg2Rad;
                float dist = Random.Range(0.14f, 0.34f);
                Vector3 fPos = new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);
                Color fColor = FlowerColors[Random.Range(0, FlowerColors.Length)];
                CreateWildflower(patch, fPos, Random.Range(0.85f, 1.25f), fColor, green);
            }

            // 3. Cada 3 recogidas, un mini arbusto florido al lado
            if (includeMiniShrub)
            {
                Vector3 shrubOffset = new Vector3(Random.Range(-0.4f, 0.4f), 0f, Random.Range(-0.4f, 0.4f));
                if (shrubOffset.sqrMagnitude < 0.08f) shrubOffset = new Vector3(0.32f, 0f, 0.18f);

                GameObject shrub = CreateMeshPart("MiniShrub", patch, shrubMesh, shrubOffset,
                    Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), Vector3.one * Random.Range(0.55f, 0.78f),
                    LeafGreens[0]);
                Color bColor = FlowerColors[Random.Range(0, FlowerColors.Length)];
                CreateMeshPart("MiniShrubBlossom", shrub.transform, blossomClusterMesh,
                    new Vector3(0f, 0.36f, 0f), Quaternion.identity, Vector3.one * 0.6f, bColor);
            }

            float phase = Random.Range(0f, Mathf.PI * 2f);
            animatingPatches.Add(new GrowingPatch
            {
                root = patch,
                targetScale = Vector3.one,
                elapsed = 0f,
                duration = 0.65f,
                baseYaw = baseYaw,
                swayPhase = phase
            });
        }

        // ------------------------------------------------------------------ PARIDAD NIVEL 1 Y 2 CON NIVEL 3

        private void EnhanceLevelVegetation(float currentHealth)
        {
            // A) Remapear props que nacían muy tarde (0.25+) para que broten desde el inicio
            RestorationProp[] existing = FindObjectsByType<RestorationProp>();
            var sprouts = new List<RestorationProp>();
            for (int i = 0; i < existing.Length; i++)
            {
                RestorationProp p = existing[i];
                if (p == null) continue;
                if (p.PollutedScale <= 0.01f && p.CleanScale > 0.5f && p.StartAt >= 0.22f)
                {
                    sprouts.Add(p);
                }
            }

            Shuffle(sprouts);
            for (int i = 0; i < sprouts.Count; i++)
            {
                float ratio = sprouts.Count > 1 ? (float)i / (sprouts.Count - 1) : 0f;
                float newStart = Mathf.Lerp(0.06f, 0.76f, ratio);
                float newFull = Mathf.Min(1f, newStart + 0.22f);
                sprouts[i].RemapRange(newStart, newFull, currentHealth);
            }

            GameObject park = FindRootObject("Park");
            if (park == null) return;

            // B) Flores sobre los arbustos existentes (como los Bush_Common_Flowers del Nivel 3)
            Transform bushesRoot = park.transform.Find("Bushes");
            if (bushesRoot != null)
            {
                AddBlossomsToBushes(bushesRoot, currentHealth);
            }

            // C) Flores en las copas de ~45% de los árboles del parque
            Transform treesRoot = park.transform.Find("Trees");
            if (treesRoot != null)
            {
                AddBlossomsToTrees(treesRoot, currentHealth);
            }

            // D) ~45 flores silvestres y matas extra cerca de las flores y pasto ya colocados
            AddExtraWildflowers(park.transform.Find("Flowers"), park.transform.Find("Grass"), currentHealth);
        }

        private void AddBlossomsToBushes(Transform bushesRoot, float currentHealth)
        {
            int count = bushesRoot.childCount;
            for (int i = 0; i < count; i++)
            {
                Transform bush = bushesRoot.GetChild(i);
                if (bush.name.StartsWith("Nature")) continue;
                if (!TryGetBounds(bush, out Bounds b)) continue;

                RestorationProp bushProp = bush.GetComponent<RestorationProp>();
                float cleanMult = bushProp != null && bushProp.CleanScale > 0.1f ? bushProp.CleanScale : 1f;
                float height = b.size.y * cleanMult;
                float rad = Mathf.Min(b.extents.x, b.extents.z) * cleanMult;

                var holder = new GameObject("BushBloom_" + i);
                holder.transform.SetParent(bloomRoot, false);
                holder.transform.position = new Vector3(b.center.x, b.min.y + height * 0.78f, b.center.z);
                holder.transform.rotation = Quaternion.Euler(0f, Rand(0f, 360f), 0f);

                Color c = FlowerColors[rng.Next(FlowerColors.Length)];
                int puffs = 3 + rng.Next(2);
                for (int p = 0; p < puffs; p++)
                {
                    float a = p * (Mathf.PI * 2f / puffs) + Rand(-0.3f, 0.3f);
                    float r = rad * Rand(0.28f, 0.52f);
                    Vector3 localPos = new Vector3(Mathf.Cos(a) * r, Rand(-0.08f, 0.12f) * height, Mathf.Sin(a) * r);
                    CreateMeshPart("Blossom", holder.transform, blossomClusterMesh, localPos,
                        Quaternion.Euler(Rand(-12f, 12f), Rand(0f, 360f), Rand(-12f, 12f)),
                        Vector3.one * Rand(0.55f, 0.85f), c);
                }

                float start = Mathf.Lerp(0.10f, 0.78f, count > 1 ? (float)i / (count - 1) : 0f);
                WireRestorationProp(holder, start, Mathf.Min(1f, start + 0.24f), currentHealth);
            }
        }

        private void AddBlossomsToTrees(Transform treesRoot, float currentHealth)
        {
            int count = treesRoot.childCount;
            for (int i = 0; i < count; i++)
            {
                if (i % 2 != 0) continue; // ~45-50% de árboles reciben flores en la copa
                Transform tree = treesRoot.GetChild(i);
                if (tree.name.StartsWith("Nature")) continue;
                if (!TryGetBounds(tree, out Bounds b)) continue;

                RestorationProp treeProp = tree.GetComponent<RestorationProp>();
                float cleanMult = treeProp != null && treeProp.CleanScale > 0.1f ? treeProp.CleanScale : 1f;
                float height = b.size.y * cleanMult;
                float rad = Mathf.Min(b.extents.x, b.extents.z) * cleanMult * 0.55f;

                var holder = new GameObject("TreeBlossom_" + i);
                holder.transform.SetParent(bloomRoot, false);
                holder.transform.position = new Vector3(b.center.x, b.min.y + height * 0.76f, b.center.z);
                holder.transform.rotation = Quaternion.Euler(0f, Rand(0f, 360f), 0f);

                // Tono primaveral (rosa cerezo, crema o dorado suave)
                Color treeTint = FlowerColors[rng.Next(3) == 0 ? 1 : (rng.Next(2) == 0 ? 0 : 4)];
                int clusters = 4 + rng.Next(2);
                for (int c = 0; c < clusters; c++)
                {
                    float a = c * (Mathf.PI * 2f / clusters) + Rand(-0.35f, 0.35f);
                    float r = rad * Rand(0.38f, 0.72f);
                    float y = height * Rand(-0.10f, 0.12f);
                    CreateMeshPart("CanopyBlossom", holder.transform, blossomClusterMesh,
                        new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r),
                        Quaternion.Euler(Rand(-15f, 15f), Rand(0f, 360f), Rand(-15f, 15f)),
                        Vector3.one * Rand(0.85f, 1.35f), treeTint);
                }

                float start = Mathf.Lerp(0.18f, 0.84f, count > 1 ? (float)i / (count - 1) : 0f);
                WireRestorationProp(holder, start, Mathf.Min(1f, start + 0.26f), currentHealth);
            }
        }

        private void AddExtraWildflowers(Transform flowersRoot, Transform grassRoot, float currentHealth)
        {
            var anchors = new List<Vector3>();
            if (flowersRoot != null)
            {
                for (int i = 0; i < flowersRoot.childCount; i++)
                    anchors.Add(flowersRoot.GetChild(i).position);
            }
            if (grassRoot != null)
            {
                for (int i = 0; i < grassRoot.childCount; i++)
                    anchors.Add(grassRoot.GetChild(i).position);
            }
            if (anchors.Count == 0) return;

            const int extraCount = 45;
            for (int i = 0; i < extraCount; i++)
            {
                Vector3 anchor = anchors[rng.Next(anchors.Count)];
                float angle = Rand(0f, Mathf.PI * 2f);
                float dist = Rand(0.75f, 1.75f);
                Vector3 candidate = anchor + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);
                Vector3 pos = SnapToGround(candidate);

                var clump = new GameObject("WildflowerClump_" + i);
                clump.transform.SetParent(bloomRoot, false);
                clump.transform.position = pos;
                clump.transform.rotation = Quaternion.Euler(0f, Rand(0f, 360f), 0f);

                Color green = LeafGreens[rng.Next(LeafGreens.Length)];
                CreateMeshPart("Tuft", clump.transform, grassTuftMesh, Vector3.zero, Quaternion.identity,
                    Vector3.one * Rand(0.65f, 0.95f), green);

                int flowers = 2 + rng.Next(2);
                Color flowerColor = FlowerColors[rng.Next(FlowerColors.Length)];
                for (int f = 0; f < flowers; f++)
                {
                    float fa = f * (Mathf.PI * 2f / flowers) + Rand(-0.3f, 0.3f);
                    float fr = Rand(0.10f, 0.26f);
                    CreateWildflower(clump.transform, new Vector3(Mathf.Cos(fa) * fr, 0f, Mathf.Sin(fa) * fr),
                        Rand(0.8f, 1.25f), flowerColor, green);
                }

                float start = Mathf.Lerp(0.07f, 0.85f, (float)i / (extraCount - 1));
                WireRestorationProp(clump, start, Mathf.Min(1f, start + 0.20f), currentHealth);
            }
        }

        private void WireRestorationProp(GameObject go, float start, float full, float currentHealth)
        {
            RestorationProp prop = go.AddComponent<RestorationProp>();
            prop.Configure(start, full, 0f, 1f);
            prop.RemapRange(start, full, currentHealth);
            trackableProps.Add(prop);
        }

        // ------------------------------------------------------------------ DESTELLOS AL CLASIFICAR

        private void OnTrashSorted(TrashData data, bool correct)
        {
            if (!correct || playerTransform == null) return;

            float curH = environment != null ? environment.Health01 : 0.5f;
            int sparked = 0;
            for (int i = 0; i < trackableProps.Count && sparked < 6; i++)
            {
                RestorationProp p = trackableProps[i];
                if (p == null || !p.gameObject.activeInHierarchy) continue;
                if (p.CleanScale <= p.PollutedScale || p.StartAt > curH + 0.12f) continue;

                float d = Vector3.Distance(playerTransform.position, p.transform.position);
                if (d <= 24f)
                {
                    EcoFx.Sparkle(p.transform.position + Vector3.up * 0.5f, new Color(0.55f, 1f, 0.55f), 8, 0.5f);
                    sparked++;
                }
            }
        }

        // ------------------------------------------------------------------ ANIMACIÓN EN UPDATE

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = animatingPatches.Count - 1; i >= 0; i--)
            {
                GrowingPatch p = animatingPatches[i];
                if (p.root == null)
                {
                    animatingPatches.RemoveAt(i);
                    continue;
                }

                p.elapsed += dt;
                float u = Mathf.Clamp01(p.elapsed / p.duration);
                // Curva con rebote elástico suave (0 -> 1.24 -> 1.0)
                float s = u < 0.7f
                    ? Mathf.Lerp(0.01f, 1.24f, EaseOutCubic(u / 0.7f))
                    : Mathf.Lerp(1.24f, 1.0f, (u - 0.7f) / 0.3f);

                p.root.localScale = p.targetScale * s;
                if (u >= 1f)
                {
                    p.root.localScale = p.targetScale;
                    swayingPlants.Add(new SwayNode
                    {
                        target = p.root,
                        baseYaw = p.baseYaw,
                        phase = p.swayPhase
                    });
                    animatingPatches.RemoveAt(i);
                }
            }

            float time = Time.time;
            for (int i = swayingPlants.Count - 1; i >= 0; i--)
            {
                SwayNode node = swayingPlants[i];
                if (node.target == null)
                {
                    swayingPlants.RemoveAt(i);
                    continue;
                }
                float rx = Mathf.Sin(time * 2.1f + node.phase) * 4f;
                float rz = Mathf.Cos(time * 1.7f + node.phase) * 3f;
                node.target.localRotation = Quaternion.Euler(rx, node.baseYaw, rz);
            }
        }

        // ------------------------------------------------------------------ CONSTRUCCIÓN PROCEDURAL DE PLANTAS

        private static GameObject CreateWildflower(Transform parent, Vector3 localPos, float scale, Color petalColor, Color stemColor)
        {
            var go = new GameObject("Flower");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(Random.Range(-6f, 6f), Random.Range(0f, 360f), Random.Range(-6f, 6f));
            go.transform.localScale = Vector3.one * scale;

            CreateMeshPart("Stem", go.transform, stemMesh, Vector3.zero, Quaternion.identity, Vector3.one, stemColor);
            CreateMeshPart("Petals", go.transform, petalRingMesh, new Vector3(0f, 0.28f, 0f), Quaternion.identity, Vector3.one, petalColor);
            CreateMeshPart("Center", go.transform, flowerCenterMesh, new Vector3(0f, 0.30f, 0f), Quaternion.identity, Vector3.one, UiKit.Gold);
            return go;
        }

        private static GameObject CreateMeshPart(string partName, Transform parent, Mesh mesh, Vector3 pos, Quaternion rot, Vector3 scale, Color color)
        {
            var go = new GameObject(partName, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;

            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = EcoFx.LitColor(color, 0.14f);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        private static void EnsureMeshes()
        {
            if (grassTuftMesh == null)
            {
                var tris = new List<Vector3>();
                for (int i = 0; i < 6; i++)
                {
                    float a = i * Mathf.PI * 2f / 6f + (i % 2) * 0.22f;
                    Quaternion q = Quaternion.Euler(22f + (i % 2) * 10f, a * Mathf.Rad2Deg, 0f);
                    Vector3 offset = new Vector3(Mathf.Cos(a) * 0.05f, 0f, Mathf.Sin(a) * 0.05f);
                    AddTransformed(tris, LowPolyMeshes.FrustumTris(0.032f, 0.004f, 0.24f + (i % 2) * 0.06f, 4), offset, q);
                }
                grassTuftMesh = LowPolyMeshes.ToMesh(tris, "LivingGrassTuft");
            }

            if (stemMesh == null)
            {
                stemMesh = LowPolyMeshes.ToMesh(LowPolyMeshes.FrustumTris(0.016f, 0.012f, 0.28f, 5), "LivingStem");
            }

            if (petalRingMesh == null)
            {
                var tris = new List<Vector3>();
                for (int i = 0; i < 5; i++)
                {
                    float a = i * (360f / 5f);
                    Quaternion q = Quaternion.Euler(0f, a, 0f) * Quaternion.Euler(68f, 0f, 0f);
                    Vector3 p = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, 0.035f);
                    AddTransformed(tris, LowPolyMeshes.BoxTris(new Vector3(0.065f, 0.09f, 0.018f), true), p, q);
                }
                petalRingMesh = LowPolyMeshes.ToMesh(tris, "LivingPetals");
            }

            if (flowerCenterMesh == null)
            {
                flowerCenterMesh = LowPolyMeshes.ToMesh(LowPolyMeshes.IcosphereTris(0.042f, 0, 0.05f, 7), "LivingFlowerCenter");
            }

            if (blossomClusterMesh == null)
            {
                var tris = new List<Vector3>();
                AddTransformed(tris, LowPolyMeshes.IcosphereTris(0.14f, 1, 0.14f, 11), new Vector3(0f, 0.04f, 0f), Quaternion.identity);
                AddTransformed(tris, LowPolyMeshes.IcosphereTris(0.11f, 1, 0.15f, 23), new Vector3(0.10f, 0f, 0.05f), Quaternion.identity);
                AddTransformed(tris, LowPolyMeshes.IcosphereTris(0.10f, 1, 0.15f, 37), new Vector3(-0.08f, 0.01f, -0.07f), Quaternion.identity);
                blossomClusterMesh = LowPolyMeshes.ToMesh(tris, "LivingBlossomCluster");
            }

            if (shrubMesh == null)
            {
                var tris = new List<Vector3>();
                AddTransformed(tris, LowPolyMeshes.IcosphereTris(0.28f, 1, 0.18f, 41), new Vector3(0f, 0.22f, 0f), Quaternion.identity);
                AddTransformed(tris, LowPolyMeshes.IcosphereTris(0.20f, 1, 0.18f, 53), new Vector3(0.14f, 0.16f, 0.08f), Quaternion.identity);
                AddTransformed(tris, LowPolyMeshes.IcosphereTris(0.18f, 1, 0.18f, 67), new Vector3(-0.14f, 0.15f, -0.06f), Quaternion.identity);
                shrubMesh = LowPolyMeshes.ToMesh(tris, "LivingMiniShrub");
            }
        }

        private static void AddTransformed(List<Vector3> dst, List<Vector3> src, Vector3 offset, Quaternion rot)
        {
            for (int i = 0; i < src.Count; i++)
            {
                dst.Add(rot * src[i] + offset);
            }
        }

        // ------------------------------------------------------------------ UTILIDADES DE ESCENA

        private static Vector3 SnapToGround(Vector3 pos)
        {
            Vector3 origin = new Vector3(pos.x, pos.y + 3f, pos.z);
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 10f, ~0, QueryTriggerInteraction.Ignore);

            bool hasGroundHit = false;
            float bestY = pos.y;
            float fallbackY = pos.y;
            bool hasFallback = false;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null) continue;
                if (col.CompareTag("Player") || col.GetComponentInParent<PlayerController>() != null) continue;
                if (col.GetComponentInParent<TrashItem>() != null || col.GetComponentInParent<BinController>() != null) continue;
                if (col.GetComponentInParent<NpcTalker>() != null) continue;

                string n = col.gameObject.name;
                bool isFloor = col is TerrainCollider
                               || n.Contains("Ground") || n.Contains("Terrain")
                               || n.Contains("Floor") || n.Contains("Park")
                               || col.bounds.size.x >= 4f;

                if (isFloor)
                {
                    if (!hasGroundHit || hits[i].point.y > bestY)
                    {
                        hasGroundHit = true;
                        bestY = hits[i].point.y;
                    }
                }
                else if (!hasFallback || hits[i].point.y < fallbackY)
                {
                    hasFallback = true;
                    fallbackY = hits[i].point.y;
                }
            }

            float finalY = hasGroundHit ? bestY : (hasFallback ? Mathf.Min(pos.y, fallbackY) : Mathf.Max(0f, pos.y));
            return new Vector3(pos.x, finalY, pos.z);
        }

        private static bool TryGetBounds(Transform root, out Bounds bounds)
        {
            Renderer[] rs = root.GetComponentsInChildren<Renderer>(true);
            if (rs == null || rs.Length == 0)
            {
                bounds = new Bounds(root.position, Vector3.one);
                return false;
            }
            bounds = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++)
            {
                if (rs[i] != null) bounds.Encapsulate(rs[i].bounds);
            }
            return true;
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

        private void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }

        private float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        private static float EaseOutCubic(float t)
        {
            float inv = 1f - t;
            return 1f - inv * inv * inv;
        }
    }
}
