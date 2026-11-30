using System.Collections.Generic;
using EcoGenesis.Audio;
using EcoGenesis.Interaction;
using EcoGenesis.Player;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EcoGenesis.Core
{
    /// <summary>
    /// Mini-mapa circular estilo radar (heading-up según hacia dónde miras) en la esquina superior izquierda:
    /// - Muestra los residuos activos, los 5 contenedores con su color, un aro verde pulsante en el tacho correcto y a Elena.
    /// - Se alterna con la tecla [M].
    /// </summary>
    public class EcoMinimap : MonoBehaviour
    {
        private const float RadarRange = 42f;
        private const float MaxRadius = 74f;

        private sealed class TrashBlip
        {
            public TrashItem item;
            public RectTransform rect;
        }

        private sealed class BinBlip
        {
            public BinController bin;
            public RectTransform rect;
        }

        private static Sprite thinRingSprite;
        private static Sprite playerArrowSprite;

        private CanvasGroup group;
        private RectTransform blipsRoot;
        private RectTransform northRect;
        private RectTransform matchRingRect;
        private Image matchRingImage;

        private readonly List<TrashBlip> trashBlips = new List<TrashBlip>();
        private readonly List<BinBlip> binBlips = new List<BinBlip>();
        private Transform elenaTransform;
        private RectTransform elenaRect;

        private PlayerController player;
        private PlayerInputReader input;
        private PlayerInventory inventory;
        private LevelManager levelManager;
        private Camera mainCam;
        private bool userHidden;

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
            if (FindAnyObjectByType<EcoMinimap>() != null) return;
            var go = new GameObject("EcoMinimap");
            go.AddComponent<EcoMinimap>();
        }

        private void Awake()
        {
            EnsureSprites();
            BuildUi();
        }

        private void Start()
        {
            player = FindAnyObjectByType<PlayerController>();
            input = FindAnyObjectByType<PlayerInputReader>();
            inventory = FindAnyObjectByType<PlayerInventory>();
            levelManager = FindAnyObjectByType<LevelManager>();
            mainCam = Camera.main;

            PopulateBlips();
        }

        private void BuildUi()
        {
            Canvas canvas = UiKit.MakeCanvas("MinimapCanvas", 12);
            canvas.transform.SetParent(transform, false);

            RectTransform root = UiKit.Rect(canvas.transform, "MinimapRoot", new Vector2(0f, 1f), new Vector2(30f, -270f), new Vector2(188f, 188f));
            group = root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;

            // Marco y fondo circular del radar
            UiKit.MakeCircle(root, "OuterBorder", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(188f, 188f), UiKit.CardBorder);
            UiKit.MakeCircle(root, "Backdrop", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(180f, 180f), new Color(0.03f, 0.09f, 0.06f, 0.88f));

            // Anillo intermedio y líneas guía
            Image midRing = CreateCustomImage(root, "RangeRing", thinRingSprite, Vector2.zero, new Vector2(116f, 116f), new Color(0.55f, 0.90f, 0.65f, 0.16f));
            midRing.raycastTarget = false;
            UiKit.MakePanel(root, "CrossH", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(156f, 1.5f), new Color(1f, 1f, 1f, 0.10f)).raycastTarget = false;
            UiKit.MakePanel(root, "CrossV", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1.5f, 156f), new Color(1f, 1f, 1f, 0.10f)).raycastTarget = false;

            // Contenedor dinámico de puntos
            blipsRoot = UiKit.Rect(root, "Blips", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(180f, 180f));

            // Anillo resaltador para el tacho que coincide con el residuo en mano
            Image ringImg = CreateCustomImage(blipsRoot, "MatchBinRing", thinRingSprite, Vector2.zero, new Vector2(22f, 22f), new Color(0.22f, 1f, 0.45f, 1f));
            matchRingImage = ringImg;
            matchRingRect = ringImg.rectTransform;
            matchRingRect.gameObject.SetActive(false);

            // Indicador Norte orbital en el borde
            TextMeshProUGUI nLabel = UiKit.MakeLabel(root, "N", 14f, UiKit.Gold, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 78f), new Vector2(24f, 20f), FontStyles.Bold);
            northRect = nLabel.rectTransform;

            // Flecha del jugador fija al centro (apuntando hacia adelante)
            CreateCustomImage(root, "PlayerArrow", playerArrowSprite, Vector2.zero, new Vector2(16f, 18f), UiKit.Cream);

            // Etiqueta compacta debajo
            UiKit.MakeLabel(root, "[M] Mapa", 13f, UiKit.Soft, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f), new Vector2(0f, -18f), new Vector2(120f, 20f), FontStyles.Bold);
        }

        private void PopulateBlips()
        {
            TrashItem[] items = FindObjectsByType<TrashItem>();
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] == null) continue;
                Image dot = UiKit.MakeCircle(blipsRoot, "TrashBlip_" + i, new Vector2(0.5f, 0.5f), Vector2.zero,
                    new Vector2(7f, 7f), new Color(0.48f, 0.96f, 0.88f, 0.94f));
                trashBlips.Add(new TrashBlip { item = items[i], rect = dot.rectTransform });
            }

            BinController[] bins = FindObjectsByType<BinController>();
            for (int i = 0; i < bins.Length; i++)
            {
                if (bins[i] == null) continue;
                Color c = ColorForWaste(bins[i].AcceptedType);
                Image dot = UiKit.MakeCircle(blipsRoot, "BinBlip_" + i, new Vector2(0.5f, 0.5f), Vector2.zero,
                    new Vector2(12f, 12f), c);
                binBlips.Add(new BinBlip { bin = bins[i], rect = dot.rectTransform });
            }

            GameObject elena = GameObject.Find("NPC_Elena");
            if (elena != null)
            {
                elenaTransform = elena.transform;
                Image dot = UiKit.MakeCircle(blipsRoot, "ElenaBlip", new Vector2(0.5f, 0.5f), Vector2.zero,
                    new Vector2(11f, 11f), UiKit.Gold);
                elenaRect = dot.rectTransform;
            }
        }

        private void Update()
        {
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (input == null) input = FindAnyObjectByType<PlayerInputReader>();
            if (levelManager == null) levelManager = FindAnyObjectByType<LevelManager>();
            if (inventory == null) inventory = FindAnyObjectByType<PlayerInventory>();
            if (mainCam == null || !mainCam.gameObject.activeInHierarchy) mainCam = Camera.main;

            bool gameplayActive = Time.timeScale > 0f
                                  && player != null
                                  && input != null && input.InputEnabled
                                  && levelManager != null && levelManager.Running && !levelManager.IsDone;

            if (gameplayActive && Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame)
            {
                userHidden = !userHidden;
                AudioDirector.PlayUiClick();
            }

            bool show = gameplayActive && !userHidden;
            group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, 8f * Time.unscaledDeltaTime);
            if (group.alpha <= 0.01f || player == null) return;

            Vector3 fwd = mainCam != null ? mainCam.transform.forward : player.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            Vector3 playerPos = player.transform.position;

            // Posicionar la letra Norte en el borde del radar
            float nX = Vector3.Dot(Vector3.forward, right);
            float nY = Vector3.Dot(Vector3.forward, fwd);
            northRect.anchoredPosition = new Vector2(nX, nY).normalized * 78f;

            // Actualizar puntos de basura
            for (int i = 0; i < trashBlips.Count; i++)
            {
                TrashBlip b = trashBlips[i];
                bool active = b.item != null && b.item.gameObject.activeInHierarchy;
                b.rect.gameObject.SetActive(active);
                if (active)
                {
                    b.rect.anchoredPosition = WorldToRadar(b.item.transform.position - playerPos, right, fwd);
                }
            }

            // Actualizar contenedores y el aro verde del tacho MÁS CERCANO que coincide con la basura en mano
            WasteType? held = inventory != null && inventory.Selected != null ? (WasteType?)inventory.Selected.wasteType : null;
            bool foundMatch = false;
            float bestSqr = float.MaxValue;
            Vector2 bestPos = Vector2.zero;

            for (int i = 0; i < binBlips.Count; i++)
            {
                BinBlip bb = binBlips[i];
                if (bb.bin == null) continue;
                Vector3 delta = bb.bin.transform.position - playerPos;
                Vector2 pos = WorldToRadar(delta, right, fwd);
                bb.rect.anchoredPosition = pos;

                if (held.HasValue && bb.bin.AcceptedType == held.Value)
                {
                    float sqr = delta.x * delta.x + delta.z * delta.z;
                    if (sqr < bestSqr)
                    {
                        bestSqr = sqr;
                        bestPos = pos;
                        foundMatch = true;
                    }
                }
            }

            if (foundMatch)
            {
                matchRingRect.gameObject.SetActive(true);
                matchRingRect.anchoredPosition = bestPos;
                float pulse = 1f + 0.16f * Mathf.Sin(Time.time * 5.2f);
                matchRingRect.localScale = Vector3.one * pulse;
                matchRingImage.color = new Color(0.22f, 1f, 0.45f, 0.75f + 0.25f * Mathf.Sin(Time.time * 5.2f));
            }
            else
            {
                matchRingRect.gameObject.SetActive(false);
            }

            // Posicionar a Elena
            if (elenaRect != null && elenaTransform != null)
            {
                elenaRect.anchoredPosition = WorldToRadar(elenaTransform.position - playerPos, right, fwd);
            }
        }

        private static Vector2 WorldToRadar(Vector3 delta, Vector3 right, Vector3 fwd)
        {
            delta.y = 0f;
            float x = Vector3.Dot(delta, right) / RadarRange * MaxRadius;
            float y = Vector3.Dot(delta, fwd) / RadarRange * MaxRadius;
            Vector2 v = new Vector2(x, y);
            if (v.sqrMagnitude > MaxRadius * MaxRadius) v = v.normalized * MaxRadius;
            return v;
        }

        private static Color ColorForWaste(WasteType type)
        {
            switch (type)
            {
                case WasteType.Plastic: return new Color(0.95f, 0.95f, 0.95f, 1f);
                case WasteType.Organic: return UiKit.Hex("#A06D46");
                case WasteType.Paper: return UiKit.Hex("#4A91D6");
                case WasteType.Glass: return UiKit.Hex("#46B862");
                case WasteType.Hazardous: return UiKit.Hex("#E0463A");
                default: return Color.white;
            }
        }

        private static Image CreateCustomImage(Transform parent, string name, Sprite sprite, Vector2 pos, Vector2 size, Color color)
        {
            RectTransform rt = UiKit.Rect(parent, name, new Vector2(0.5f, 0.5f), pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static void EnsureSprites()
        {
            if (thinRingSprite == null)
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
                        float d = Mathf.Abs(r - 0.84f);
                        float a = Mathf.Clamp01(1f - d / 0.11f);
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                }
                tex.Apply();
                thinRingSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
            }

            if (playerArrowSprite == null)
            {
                const int n = 48;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < n; y++)
                {
                    float ny = (y + 0.5f) / n * 2f - 1f;
                    for (int x = 0; x < n; x++)
                    {
                        float nx = (x + 0.5f) / n * 2f - 1f;
                        float halfWidth = Mathf.Lerp(0.75f, 0.02f, Mathf.InverseLerp(-0.7f, 0.85f, ny));
                        bool insideBase = ny >= -0.7f && ny <= 0.85f && Mathf.Abs(nx) <= halfWidth;
                        bool notch = ny < -0.42f && Mathf.Abs(nx) < (0.35f * Mathf.InverseLerp(-0.42f, -0.7f, ny));
                        float a = insideBase && !notch ? 1f : 0f;
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                }
                tex.Apply();
                playerArrowSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
            }
        }
    }
}
