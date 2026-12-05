using EcoGenesis.Interaction;
using EcoGenesis.Player;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EcoGenesis.Core
{
    /// <summary>
    /// Radar y Brújula de Residuos de Alta Precisión (Smart Eco-Tracker):
    /// - Activo desde el primer residuo mientras se juega.
    /// - Muestra una flecha grande, gruesa y brillante que rota 360° apuntando en tiempo real al residuo más cercano.
    /// - Muestra la distancia exacta en metros con pulso visual.
    /// </summary>
    public class TrashCompassRadar : MonoBehaviour
    {
        private Canvas canvas;
        private CanvasGroup canvasGroup;
        private RectTransform radarPanel;
        private Image arrowImage;
        private RectTransform arrowRect;
        private Image dialBg;
        private TextMeshProUGUI titleText;
        private TextMeshProUGUI distanceText;

        private Camera mainCamera;
        private PlayerController player;
        private GameMenu menu;
        private TrashItem[] items;
        private TrashItem closestTrash;
        private float closestDistance;
        private int remainingTrashCount;

        private float sampleTimer;
        private float currentAngle;
        private float angleVelocity;
        private static Sprite thickArrowSprite;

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
            if (FindFirstObjectByType<TrashCompassRadar>() != null) return;
            var go = new GameObject("TrashCompassRadar");
            go.AddComponent<TrashCompassRadar>();
        }

        private void Awake()
        {
            BuildUi();
        }

        private void Start()
        {
            menu = FindAnyObjectByType<GameMenu>();
            player = FindAnyObjectByType<PlayerController>();
            items = FindObjectsByType<TrashItem>(FindObjectsInactive.Include);
        }

        private void BuildUi()
        {
            var go = new GameObject("TrashCompassCanvas", typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);

            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 22;

            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Panel contenedor del Radar en la parte superior central
            Image panel = FieldGuideUI.Block(go.transform, "RadarPanel", new Vector2(.5f, 1f),
                new Vector2(0f, -24f), new Vector2(310f, 72f), FieldGuideUI.Pine);
            radarPanel = panel.rectTransform;
            FieldGuideUI.Block(radarPanel, "Filete", new Vector2(0f, 1f), Vector2.zero, new Vector2(4f, 72f), FieldGuideUI.Brass);

            canvasGroup = panel.gameObject.AddComponent<CanvasGroup>();
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;

            // Esfera de la brújula (más grande y notoria)
            dialBg = UiKit.MakeCircle(
                radarPanel,
                "CompassDial",
                new Vector2(0f, 0.5f),
                new Vector2(10f, 0f),
                new Vector2(58f, 58f),
                FieldGuideUI.Brass
            );

            // Borde exterior del dial
            UiKit.MakeCircle(
                dialBg.transform,
                "DialRing",
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(54f, 54f),
                FieldGuideUI.Ink
            );
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f;
                var tick = FieldGuideUI.Block(dialBg.transform, "Graduación", FieldGuideUI.Center,
                    new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * 23f, new Vector2(1.7f, i % 3 == 0 ? 6f : 3f), FieldGuideUI.Ivory);
                tick.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -i * 30f);
            }

            // Flecha grande, gruesa y de alto contraste
            if (thickArrowSprite == null) thickArrowSprite = BuildThickArrowSprite();
            var arrowGO = new GameObject("ThickArrow", typeof(RectTransform), typeof(Image));
            arrowGO.transform.SetParent(dialBg.transform, false);
            arrowRect = arrowGO.GetComponent<RectTransform>();
            arrowRect.sizeDelta = new Vector2(40f, 40f); // Flecha grande y visible
            arrowImage = arrowGO.GetComponent<Image>();
            arrowImage.sprite = thickArrowSprite;
            arrowImage.color = FieldGuideUI.Brass;

            // Título superior
            titleText = UiKit.MakeLabel(
                radarPanel,
                "RADAR  /  RUMBO",
                16f,
                FieldGuideUI.Brass,
                TextAlignmentOptions.Left,
                new Vector2(0f, 0.5f),
                new Vector2(80f, 14f),
                new Vector2(222f, 22f),
                FontStyles.Bold
            );

            // Texto de distancia y residuos
            distanceText = UiKit.MakeLabel(
                radarPanel,
                "-- m",
                20f,
                UiKit.Cream,
                TextAlignmentOptions.Left,
                new Vector2(0f, 0.5f),
                new Vector2(80f, -13f),
                new Vector2(222f, 26f),
                FontStyles.Bold
            );
        }

        private void Update()
        {
            if (menu != null && !menu.IsPlaying)
            {
                canvasGroup.alpha = 0f;
                sampleTimer = 0f;
                return;
            }
            if (mainCamera == null || !mainCamera.gameObject.activeInHierarchy)
            {
                mainCamera = Camera.main;
            }

            if (player == null)
            {
                player = FindFirstObjectByType<PlayerController>();
                if (player == null)
                {
                    canvasGroup.alpha = 0f;
                    return;
                }
            }

            // Muestreo periódico de residuos
            sampleTimer -= Time.unscaledDeltaTime;
            if (sampleTimer <= 0f || (closestTrash != null && !closestTrash.isActiveAndEnabled))
            {
                sampleTimer = 0.12f;
                BuscarResiduoMasCercano();
            }

            ActualizarBrujula();
        }

        private void BuscarResiduoMasCercano()
        {
            Vector3 playerPos = player.transform.position;

            closestTrash = null;
            closestDistance = float.MaxValue;
            remainingTrashCount = 0;

            foreach (var item in items)
            {
                if (item == null || !item.isActiveAndEnabled) continue;

                remainingTrashCount++;
                float d = Vector3.Distance(playerPos, item.transform.position);
                if (d < closestDistance)
                {
                    closestDistance = d;
                    closestTrash = item;
                }
            }

        }

        private void ActualizarBrujula()
        {
            if (mainCamera == null) return;

            // Si ya no queda ningún residuo en el suelo
            if (remainingTrashCount == 0 || closestTrash == null)
            {
                canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, 0.9f, 4f * Time.unscaledDeltaTime);
                titleText.text = "RASTREO  /  COMPLETO";
                titleText.color = FieldGuideUI.Brass;
                distanceText.text = "Deposita en los tachos";
                arrowImage.color = UiKit.Gold;
                arrowRect.localRotation = Quaternion.Euler(0f, 0f, 0f);
                return;
            }

            // Mostrar el panel suavemente
            canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, 1f, 4f * Time.unscaledDeltaTime);

            // Calcular dirección en 360° relativa a la vista de la cámara
            Vector3 playerPos = player.transform.position;
            Vector3 dir = closestTrash.transform.position - playerPos;
            dir.y = 0f;

            if (dir.sqrMagnitude > 0.01f)
            {
                dir.Normalize();

                Vector3 camForward = mainCamera.transform.forward;
                camForward.y = 0f;
                camForward.Normalize();

                Vector3 camRight = mainCamera.transform.right;
                camRight.y = 0f;
                camRight.Normalize();

                float fwdDot = Vector3.Dot(camForward, dir);
                float rightDot = Vector3.Dot(camRight, dir);

                float targetAngle = Mathf.Atan2(rightDot, fwdDot) * Mathf.Rad2Deg;
                currentAngle = Mathf.SmoothDampAngle(currentAngle, -targetAngle, ref angleVelocity, 0.06f);
                arrowRect.localRotation = Quaternion.Euler(0f, 0f, currentAngle);
            }

            // Distancia y efectos visuales
            int distMeters = Mathf.RoundToInt(closestDistance);

            // Pulso sutil de la flecha
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 4.5f) * 0.08f;
            arrowRect.localScale = Vector3.one * pulse;

            if (closestDistance <= 3.2f)
            {
                titleText.text = "RADAR  /  MUY CERCA";
                titleText.color = UiKit.GreenLight;
                distanceText.text = $"{distMeters} m   ·   Restan {remainingTrashCount}";
                arrowImage.color = UiKit.GreenLight;
            }
            else
            {
                titleText.text = "RADAR  /  RUMBO";
                titleText.color = FieldGuideUI.Brass;
                distanceText.text = $"{distMeters} m   ·   Restan {remainingTrashCount}";
                arrowImage.color = FieldGuideUI.Brass;
            }
        }

        private static Sprite BuildThickArrowSprite()
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float nx = (x + 0.5f) / n * 2f - 1f; // -1 .. 1
                    float ny = (y + 0.5f) / n * 2f - 1f; // -1 .. 1

                    // Cabeza de flecha ancha y triangular
                    bool isArrowHead = ny >= -0.1f && ny <= 0.85f && Mathf.Abs(nx) <= (0.85f - ny) * 0.88f;

                    // Cuerpo / Tallo grueso de la flecha
                    bool isArrowShaft = ny >= -0.72f && ny <= 0.05f && Mathf.Abs(nx) <= 0.24f;

                    bool inside = isArrowHead || isArrowShaft;

                    // Borde / Bisel para contraste máximo
                    float alpha = inside ? 1f : 0f;
                    Color col = inside ? Color.white : Color.clear;

                    tex.SetPixel(x, y, col);
                }
            }

            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }
    }
}
