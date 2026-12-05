using System.Collections.Generic;
using EcoGenesis.Data;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EcoGenesis.Core
{
    /// <summary>
    /// Tarjeta educativa breve con datos reales de reciclaje al clasificar correctamente los residuos.
    /// Aparece en la primera clasificación de cada categoría y luego cada 3 aciertos sin estorbar el juego.
    /// </summary>
    public class EcoFactPopup : MonoBehaviour
    {
        private const float DisplayDuration = 10.5f;

        private static readonly Dictionary<WasteType, string[]> Facts = new Dictionary<WasteType, string[]>
        {
            {
                WasteType.Plastic, new[]
                {
                    "Una botella de plástico tarda hasta 450 años en degradarse en ríos y suelos.",
                    "Reciclar 1 tonelada de plástico ahorra miles de litros de petróleo y agua."
                }
            },
            {
                WasteType.Organic, new[]
                {
                    "Más de la mitad de los residuos en Huancayo son orgánicos y pueden volverse compost.",
                    "Convertir cáscaras y restos en abono reduce gases dañinos en los botaderos."
                }
            },
            {
                WasteType.Paper, new[]
                {
                    "Cada tonelada de papel reciclado salva alrededor de 17 árboles adultos.",
                    "Reciclar cartón y periódico consume 60% menos energía que fabricar papel nuevo."
                }
            },
            {
                WasteType.Glass, new[]
                {
                    "El vidrio es 100% reciclable infinitas veces sin perder nunca su calidad.",
                    "Una botella de vidrio abandonada puede tardar más de 4,000 años en desintegrarse."
                }
            },
            {
                WasteType.Hazardous, new[]
                {
                    "Una sola pila usada puede contaminar hasta 167,000 litros de agua potable.",
                    "Separar pilas y baterías evita que metales pesados lleguen al río Mantaro."
                }
            }
        };

        private CanvasGroup group;
        private RectTransform cardRect;
        private Image iconImage;
        private TextMeshProUGUI headerText;
        private TextMeshProUGUI factText;
        private LevelManager levelManager;

        private readonly HashSet<WasteType> shownFirst = new HashSet<WasteType>();
        private readonly Dictionary<WasteType, int> factIndex = new Dictionary<WasteType, int>();
        private int correctCount;
        private float showTimer;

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
            if (FindAnyObjectByType<EcoFactPopup>() != null) return;
            var go = new GameObject("EcoFactPopup");
            go.AddComponent<EcoFactPopup>();
        }

        private void Awake()
        {
            BuildUi();
        }

        private void Start()
        {
            levelManager = FindAnyObjectByType<LevelManager>();
        }

        private void OnEnable() => GameEvents.TrashSorted += OnTrashSorted;
        private void OnDisable() => GameEvents.TrashSorted -= OnTrashSorted;

        private void BuildUi()
        {
            Canvas canvas = UiKit.MakeCanvas("EcoFactCanvas", 16);
            canvas.transform.SetParent(transform, false);

            Image panel = UiKit.MakeBorderedPanel(
                canvas.transform,
                "EcoFactCard",
                new Vector2(0.5f, 1f),
                new Vector2(0f, -124f),
                new Vector2(640f, 88f),
                UiKit.CardGlass,
                UiKit.Gold,
                2f
            );
            cardRect = panel.rectTransform;

            group = panel.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;

            RectTransform iconRt = UiKit.Rect(cardRect, "Icon", new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(54f, 54f));
            iconImage = iconRt.gameObject.AddComponent<Image>();
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;

            headerText = UiKit.MakeLabel(
                cardRect,
                "DATO ECOLÓGICO",
                15f,
                UiKit.Gold,
                TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f),
                new Vector2(88f, -12f),
                new Vector2(530f, 22f),
                FontStyles.Bold
            );

            factText = UiKit.MakeLabel(
                cardRect,
                "",
                17f,
                UiKit.Cream,
                TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f),
                new Vector2(88f, -35f),
                new Vector2(532f, 44f),
                FontStyles.Normal
            );
            factText.textWrappingMode = TextWrappingModes.Normal;
        }

        private void OnTrashSorted(TrashData data, bool correct)
        {
            if (!correct || data == null) return;

            correctCount++;
            bool firstTime = shownFirst.Add(data.wasteType);
            if (!firstTime && correctCount % 3 != 0) return;

            if (!Facts.TryGetValue(data.wasteType, out string[] pool) || pool.Length == 0) return;
            factIndex.TryGetValue(data.wasteType, out int idx);
            string fact = pool[idx % pool.Length];
            factIndex[data.wasteType] = idx + 1;

            iconImage.sprite = data.icon != null ? data.icon : WasteIconFactory.GetSprite(data.wasteType);
            headerText.text = "DATO ECOLÓGICO · " + data.wasteType.DisplayName().ToUpperInvariant();
            factText.text = fact;
            showTimer = DisplayDuration;
        }

        private void Update()
        {
            if (levelManager == null) levelManager = FindAnyObjectByType<LevelManager>();

            if (Time.timeScale <= 0f || (levelManager != null && levelManager.IsDone))
            {
                showTimer = 0f;
            }

            if (showTimer > 0f)
            {
                showTimer -= Time.deltaTime;
                float fadeOut = Mathf.Clamp01(showTimer / 0.60f);
                float fadeIn = Mathf.Clamp01((DisplayDuration - showTimer) / 0.30f);
                group.alpha = Mathf.Min(fadeIn, fadeOut);
                cardRect.anchoredPosition = new Vector2(0f, Mathf.Lerp(-108f, -124f, fadeIn));
            }
            else
            {
                group.alpha = Mathf.MoveTowards(group.alpha, 0f, 8f * Time.unscaledDeltaTime);
            }
        }
    }
}
