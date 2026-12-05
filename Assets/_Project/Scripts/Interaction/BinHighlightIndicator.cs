using System.Collections.Generic;
using EcoGenesis.Core;
using EcoGenesis.Data;
using EcoGenesis.Player;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace EcoGenesis.Interaction
{
    /// <summary>
    /// Resalta automáticamente los contenedores de reciclaje sin tapar su color real:
    /// - Anillo verde en el suelo + haz de luz sobre la tapa si coincide con el residuo en mano.
    /// - Anillo rojo en el suelo como advertencia si NO coincide.
    /// - Reacción animada (pop + hojas / sacudida) al depositar.
    /// </summary>
    public class BinHighlightIndicator : MonoBehaviour
    {
        private sealed class BinVisual
        {
            public BinController controller;
            public Transform binTransform;
            public Vector3 baseLocalPos;
            public Vector3 baseLocalScale;
            public Vector3 groundCenter;
            public Vector3 topWorldPos;

            public Transform ringTransform;
            public Material ringMaterial;
            public Material beamMaterial;

            public float popTimer;
            public float shakeTimer;
        }

        private static Texture2D ringTexture;
        private static Texture2D beamTexture;

        private readonly List<BinVisual> bins = new List<BinVisual>();
        private PlayerInventory inventory;
        private Transform playerTransform;
        private WasteType? heldType;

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
            if (FindAnyObjectByType<BinHighlightIndicator>() != null) return;
            var go = new GameObject("BinHighlightIndicator");
            go.AddComponent<BinHighlightIndicator>();
        }

        private void OnEnable()
        {
            GameEvents.InventoryChanged += OnInventoryChanged;
            GameEvents.TrashSorted += OnTrashSorted;
        }

        private void OnDisable()
        {
            GameEvents.InventoryChanged -= OnInventoryChanged;
            GameEvents.TrashSorted -= OnTrashSorted;
        }

        private void OnDestroy()
        {
            for (int i = 0; i < bins.Count; i++)
            {
                if (bins[i].ringMaterial != null) Destroy(bins[i].ringMaterial);
                if (bins[i].beamMaterial != null) Destroy(bins[i].beamMaterial);
            }
        }

        private void Start()
        {
            inventory = FindAnyObjectByType<PlayerInventory>();
            PlayerController pc = FindAnyObjectByType<PlayerController>();
            playerTransform = pc != null ? pc.transform : (inventory != null ? inventory.transform : null);

            if (inventory != null)
            {
                heldType = inventory.Selected != null ? (WasteType?)inventory.Selected.wasteType : null;
            }

            SetupBins();
        }

        private void SetupBins()
        {
            bins.Clear();
            BinController[] found = FindObjectsByType<BinController>();
            if (found == null || found.Length == 0) return;

            EnsureTextures();

            foreach (BinController bin in found)
            {
                if (bin == null) continue;

                Renderer[] renderers = bin.GetComponentsInChildren<Renderer>(true);
                if (renderers == null || renderers.Length == 0) continue;

                Bounds bounds = renderers[0].bounds;
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] != null) bounds.Encapsulate(renderers[i].bounds);
                }

                Vector3 groundPos = new Vector3(bounds.center.x, bounds.min.y + 0.04f, bounds.center.z);
                Vector3 topPos = new Vector3(bounds.center.x, bounds.max.y + 0.2f, bounds.center.z);

                Material ringMat = BuildUnlitMaterial(ringTexture, new Color(0.18f, 1f, 0.42f, 0f));
                Material beamMat = BuildUnlitMaterial(beamTexture, new Color(0.18f, 1f, 0.42f, 0f));

                GameObject ringGo = CreateQuad("BinGlowRing", groundPos, Quaternion.Euler(90f, 0f, 0f), new Vector3(2.22f, 2.22f, 1f), ringMat);
                CreateBeamCross(bounds, beamMat);
                AttachBinIcons(bin);

                bins.Add(new BinVisual
                {
                    controller = bin,
                    binTransform = bin.transform,
                    baseLocalPos = bin.transform.localPosition,
                    baseLocalScale = bin.transform.localScale,
                    groundCenter = groundPos,
                    topWorldPos = topPos,
                    ringTransform = ringGo.transform,
                    ringMaterial = ringMat,
                    beamMaterial = beamMat
                });
            }
        }

        private GameObject CreateQuad(string quadName, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = quadName;
            q.transform.SetParent(transform, false);
            q.transform.position = pos;
            q.transform.rotation = rot;
            q.transform.localScale = scale;

            Collider col = q.GetComponent<Collider>();
            if (col != null) Destroy(col);

            Renderer r = q.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return q;
        }

        private void CreateBeamCross(Bounds bounds, Material beamMat)
        {
            float height = 2.2f;
            float width = 0.90f;
            Vector3 center = new Vector3(bounds.center.x, bounds.max.y + 0.12f + height * 0.5f, bounds.center.z);
            Vector3 scale = new Vector3(width, height, 1f);

            float[] yAngles = { 0f, 180f, 90f, 270f };
            for (int i = 0; i < yAngles.Length; i++)
            {
                CreateQuad("BinLightBeam_" + i, center, Quaternion.Euler(0f, yAngles[i], 0f), scale, beamMat);
            }
        }

        private static void AttachBinIcons(BinController bin)
        {
            if (bin.transform.Find("BinIconFront") != null) return;

            Transform sym = bin.transform.Find("Symbol");
            if (sym != null) sym.gameObject.SetActive(false);

            Transform plate = bin.transform.Find("Plate");
            float iconY = plate != null ? plate.localPosition.y + 0.21f : 0.01f;
            float frontZ = plate != null ? plate.localPosition.z - 0.016f : -0.326f;

            Material iconMat = WasteIconFactory.GetWorldMaterial(bin.AcceptedType);
            Material backPlateMat = EcoFx.LitColor(UiKit.Cream, 0.1f);

            CreateAttachedQuad(bin.transform, "BinIconFront", new Vector3(0f, iconY, frontZ),
                Quaternion.identity, new Vector3(0.36f, 0.36f, 1f), iconMat);
            CreateAttachedQuad(bin.transform, "BinBackPlate", new Vector3(0f, iconY, 0.305f),
                Quaternion.Euler(0f, 180f, 0f), new Vector3(0.42f, 0.42f, 1f), backPlateMat);
            CreateAttachedQuad(bin.transform, "BinIconBack", new Vector3(0f, iconY, 0.311f),
                Quaternion.Euler(0f, 180f, 0f), new Vector3(0.36f, 0.36f, 1f), iconMat);
        }

        private static void CreateAttachedQuad(Transform parent, string quadName, Vector3 localPos,
            Quaternion localRot, Vector3 localScale, Material mat)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = quadName;
            q.transform.SetParent(parent, false);
            q.transform.localPosition = localPos;
            q.transform.localRotation = localRot;
            q.transform.localScale = localScale;

            Collider col = q.GetComponent<Collider>();
            if (col != null) Destroy(col);

            Renderer r = q.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        private void OnInventoryChanged(PlayerInventory inv)
        {
            inventory = inv;
            heldType = inv != null && inv.Selected != null ? (WasteType?)inv.Selected.wasteType : null;
        }

        private void OnTrashSorted(TrashData data, bool correct)
        {
            BinVisual nearest = FindNearestBin(5.5f);
            if (nearest == null) return;

            if (correct)
            {
                nearest.popTimer = 0.34f;
                EcoFx.LeafBurst(nearest.topWorldPos, 24);
                EcoFx.Sparkle(nearest.topWorldPos, new Color(0.25f, 1f, 0.5f), 18, 0.5f);
            }
            else
            {
                nearest.shakeTimer = 0.24f;
                EcoFx.Sparkle(nearest.topWorldPos, new Color(1f, 0.25f, 0.2f), 12, 0.4f);
            }
        }

        private BinVisual FindNearestBin(float maxRange)
        {
            Vector3 refPos = playerTransform != null ? playerTransform.position : Vector3.zero;
            BinVisual best = null;
            float bestDist = maxRange;

            for (int i = 0; i < bins.Count; i++)
            {
                BinVisual b = bins[i];
                if (b.binTransform == null) continue;
                float d = Vector3.Distance(refPos, b.binTransform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = b;
                }
            }
            return best;
        }

        private void Update()
        {
            if (bins.Count == 0) return;

            float time = Time.time;
            float dt = Time.deltaTime;
            bool hasItem = heldType.HasValue;

            for (int i = 0; i < bins.Count; i++)
            {
                BinVisual b = bins[i];
                if (b.controller == null) continue;

                bool isMatch = hasItem && b.controller.AcceptedType == heldType.Value;
                bool isMismatch = hasItem && !isMatch;

                float proximity = 1f;
                if (isMismatch && playerTransform != null)
                {
                    float dist = Vector3.Distance(playerTransform.position, b.groundCenter);
                    proximity = Mathf.Lerp(1f, 0.45f, Mathf.InverseLerp(8f, 18f, dist));
                }

                // Anillo en el suelo y haz luminoso sobre la tapa (mantiene intacto el color real del tacho)
                Color targetRing = new Color(0.18f, 1f, 0.42f, 0f);
                Color targetBeam = new Color(0.18f, 1f, 0.42f, 0f);
                float ringScale = 2.08f;

                if (isMatch)
                {
                    targetRing = new Color(0.18f, 1f, 0.42f, 0.92f);
                    float beamAlpha = 0.28f + 0.10f * Mathf.Sin(time * 3.6f);
                    targetBeam = new Color(0.18f, 1f, 0.42f, beamAlpha);
                    ringScale = 2.22f + 0.16f * Mathf.Sin(time * 4.8f);
                }
                else if (isMismatch)
                {
                    targetRing = new Color(1f, 0.20f, 0.16f, 0.80f * proximity);
                    targetBeam = new Color(1f, 0.20f, 0.16f, 0f);
                    ringScale = 2.10f + 0.06f * Mathf.Sin(time * 6.5f);
                }

                b.ringMaterial.color = Color.Lerp(b.ringMaterial.color, targetRing, 1f - Mathf.Exp(-10f * dt));
                b.beamMaterial.color = Color.Lerp(b.beamMaterial.color, targetBeam, 1f - Mathf.Exp(-10f * dt));

                if (b.ringTransform != null)
                {
                    b.ringTransform.localScale = new Vector3(ringScale, ringScale, 1f);
                    if (isMatch) b.ringTransform.Rotate(0f, 0f, 36f * dt, Space.Self);
                }

                // Animación de acierto (pop) o error (sacudida)
                if (b.popTimer > 0f)
                {
                    b.popTimer = Mathf.Max(0f, b.popTimer - dt);
                    if (b.popTimer > 0f)
                    {
                        float p = Mathf.Sin((1f - b.popTimer / 0.34f) * Mathf.PI);
                        b.binTransform.localScale = new Vector3(
                            b.baseLocalScale.x * (1f - 0.06f * p),
                            b.baseLocalScale.y * (1f + 0.15f * p),
                            b.baseLocalScale.z * (1f - 0.06f * p)
                        );
                    }
                    else
                    {
                        b.binTransform.localScale = b.baseLocalScale;
                    }
                }

                if (b.shakeTimer > 0f)
                {
                    b.shakeTimer = Mathf.Max(0f, b.shakeTimer - dt);
                    if (b.shakeTimer > 0f)
                    {
                        float amp = 0.06f * (b.shakeTimer / 0.24f);
                        b.binTransform.localPosition = b.baseLocalPos + Vector3.right * (Mathf.Sin(time * 60f) * amp);
                    }
                    else
                    {
                        b.binTransform.localPosition = b.baseLocalPos;
                    }
                }
            }
        }

        private static Material BuildUnlitMaterial(Texture2D tex, Color color)
        {
            Shader shader = Shader.Find("Sprites/Default");
            var mat = new Material(shader) { mainTexture = tex, color = color };
            return mat;
        }

        private static void EnsureTextures()
        {
            if (ringTexture == null) ringTexture = BuildRingTexture();
            if (beamTexture == null) beamTexture = BuildBeamTexture();
        }

        private static Texture2D BuildRingTexture()
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f;
                    float dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ringDist = Mathf.Abs(r - 0.78f);
                    float a = Mathf.Clamp01(1f - ringDist / 0.18f);
                    a = a * a * (3f - 2f * a);
                    if (r > 0.98f) a = 0f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildBeamTexture()
        {
            const int w = 16;
            const int h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float verticalAlpha = Mathf.Clamp01(v / 0.14f) * Mathf.Pow(1f - v, 1.4f);
                for (int x = 0; x < w; x++)
                {
                    float u = Mathf.Abs((x + 0.5f) / w * 2f - 1f);
                    float horizAlpha = Mathf.Clamp01(1f - u);
                    horizAlpha = horizAlpha * horizAlpha;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, verticalAlpha * horizAlpha));
                }
            }
            tex.Apply();
            return tex;
        }
    }
}
