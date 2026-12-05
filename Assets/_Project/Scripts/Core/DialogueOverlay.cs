using System.Collections.Generic;
using EcoGenesis.Missions;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EcoGenesis.Core
{
    /// <summary>
    /// Cuadro de diálogo estilo RPG en la parte inferior con retrato ilustrado y efecto máquina de escribir
    /// para Elena y Mateo, además de un signo [!] dorado flotando sobre Elena cuando tiene misión disponible.
    /// </summary>
    public class DialogueOverlay : MonoBehaviour
    {
        private const int PortraitSize = 96;

        private static DialogueOverlay instance;
        private static readonly Dictionary<string, Sprite> portraits = new Dictionary<string, Sprite>();

        private CanvasGroup dialogGroup;
        private Image panelBorder;
        private Image portraitImage;
        private Image portraitFrame;
        private TextMeshProUGUI speakerText;
        private TextMeshProUGUI bodyText;
        private TextMeshProUGUI hintText;

        private MissionGiver elenaGiver;
        private Transform elenaTransform;
        private float elenaHeightOffset = 2.15f;
        private CanvasGroup markerGroup;
        private RectTransform markerRect;
        private LevelManager levelManager;

        private bool isShowing;
        private string fullLine = "";
        private float visibleCharsFloat;
        private int totalChars;
        private float autoCloseTimer;
        private int openedFrame = -1;

        public static bool IsOpen => instance != null && instance.isShowing;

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
            if (FindAnyObjectByType<DialogueOverlay>() != null) return;
            var go = new GameObject("DialogueOverlay");
            go.AddComponent<DialogueOverlay>();
        }

        public static void Show(string speaker, string role, string line, Color accentColor)
        {
            EnsureInstance();
            if (instance != null) instance.OpenDialogue(speaker, role, line, accentColor);
        }

        private void Awake()
        {
            instance = this;
            BuildDialogueUi();
            BuildElenaMarker();
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        private void Start()
        {
            levelManager = FindAnyObjectByType<LevelManager>();

            GameObject elenaGo = GameObject.Find("NPC_Elena");
            if (elenaGo != null)
            {
                elenaTransform = elenaGo.transform;
                elenaGiver = elenaGo.GetComponent<MissionGiver>();

                Renderer[] rs = elenaGo.GetComponentsInChildren<Renderer>(true);
                if (rs != null && rs.Length > 0)
                {
                    Bounds b = rs[0].bounds;
                    for (int i = 1; i < rs.Length; i++)
                    {
                        if (rs[i] != null) b.Encapsulate(rs[i].bounds);
                    }
                    elenaHeightOffset = Mathf.Max(1.6f, (b.max.y - elenaTransform.position.y) + 0.55f);
                }
            }
        }

        private void BuildDialogueUi()
        {
            Canvas canvas = UiKit.MakeCanvas("DialogueCanvas", 30);
            canvas.transform.SetParent(transform, false);

            panelBorder = UiKit.MakeBorderedPanel(
                canvas.transform,
                "DialoguePanel",
                new Vector2(0.5f, 0f),
                new Vector2(0f, 34f),
                new Vector2(840f, 152f),
                UiKit.PanelSolid,
                UiKit.GreenLight,
                2.5f
            );

            dialogGroup = panelBorder.gameObject.AddComponent<CanvasGroup>();
            dialogGroup.alpha = 0f;
            dialogGroup.blocksRaycasts = false;
            dialogGroup.interactable = false;

            // Marco del retrato a la izquierda
            portraitFrame = UiKit.MakeBorderedPanel(
                panelBorder.transform,
                "PortraitFrame",
                new Vector2(0f, 0.5f),
                new Vector2(22f, 0f),
                new Vector2(108f, 108f),
                new Color(0.08f, 0.16f, 0.12f, 1f),
                UiKit.GreenLight,
                2f
            );

            RectTransform pRt = UiKit.Rect(portraitFrame.transform, "Portrait", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 96f));
            portraitImage = pRt.gameObject.AddComponent<Image>();
            portraitImage.preserveAspect = true;
            portraitImage.raycastTarget = false;

            speakerText = UiKit.MakeLabel(
                panelBorder.transform,
                "ELENA  ·  GUÍA AMBIENTAL",
                19f,
                UiKit.GreenLight,
                TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f),
                new Vector2(152f, -18f),
                new Vector2(660f, 28f),
                FontStyles.Bold
            );

            bodyText = UiKit.MakeLabel(
                panelBorder.transform,
                "",
                22f,
                UiKit.Cream,
                TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f),
                new Vector2(152f, -48f),
                new Vector2(660f, 72f),
                FontStyles.Normal
            );
            bodyText.textWrappingMode = TextWrappingModes.Normal;

            hintText = UiKit.MakeLabel(
                panelBorder.transform,
                "[E / Clic] Continuar",
                15f,
                UiKit.Soft,
                TextAlignmentOptions.BottomRight,
                new Vector2(1f, 0f),
                new Vector2(-24f, 14f),
                new Vector2(240f, 24f),
                FontStyles.Bold
            );
        }

        private void BuildElenaMarker()
        {
            var go = new GameObject("ElenaQuestMarker", typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);

            var c = go.GetComponent<Canvas>();
            c.renderMode = RenderMode.WorldSpace;
            c.sortingOrder = 14;

            markerRect = go.GetComponent<RectTransform>();
            markerRect.sizeDelta = new Vector2(72f, 72f);
            markerRect.localScale = Vector3.one * 0.0085f;

            markerGroup = go.AddComponent<CanvasGroup>();
            markerGroup.alpha = 0f;
            markerGroup.blocksRaycasts = false;
            markerGroup.interactable = false;

            UiKit.MakeCircle(markerRect, "Outer", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(66f, 66f), UiKit.Ink);
            UiKit.MakeCircle(markerRect, "Fill", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56f, 56f), UiKit.Gold);
            UiKit.MakeLabel(markerRect, "!", 38f, UiKit.Ink, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(56f, 56f), FontStyles.Bold);
        }

        private void OpenDialogue(string speaker, string role, string line, Color accentColor)
        {
            isShowing = true;
            openedFrame = Time.frameCount;
            fullLine = line ?? string.Empty;
            totalChars = fullLine.Length;
            visibleCharsFloat = 0f;
            autoCloseTimer = 6.5f;

            string safeSpeaker = string.IsNullOrEmpty(speaker) ? "EcoGenesis" : speaker;
            string header = string.IsNullOrEmpty(role)
                ? safeSpeaker.ToUpperInvariant()
                : safeSpeaker.ToUpperInvariant() + "  ·  " + role;

            speakerText.text = header;
            speakerText.color = accentColor;
            panelBorder.color = accentColor;
            portraitFrame.color = accentColor;
            portraitImage.sprite = GetPortraitSprite(safeSpeaker);

            bodyText.text = fullLine;
            bodyText.maxVisibleCharacters = 0;
            hintText.text = "[E / Clic] Completar";
        }

        private void Update()
        {
            if (levelManager == null) levelManager = FindAnyObjectByType<LevelManager>();

            bool gameActive = Time.timeScale > 0f && (levelManager == null || (levelManager.Running && !levelManager.IsDone));
            if (!gameActive) isShowing = false;

            dialogGroup.alpha = Mathf.MoveTowards(dialogGroup.alpha, isShowing ? 1f : 0f, 8f * Time.unscaledDeltaTime);

            if (!isShowing) return;

            bool finishedTyping = bodyText.maxVisibleCharacters >= totalChars;
            if (!finishedTyping)
            {
                visibleCharsFloat += 52f * Time.deltaTime;
                int count = Mathf.Min(totalChars, Mathf.FloorToInt(visibleCharsFloat));
                bodyText.maxVisibleCharacters = count;
                if (count >= totalChars)
                {
                    hintText.text = "[E / Clic] Cerrar";
                }
            }
            else
            {
                autoCloseTimer -= Time.deltaTime;
                if (autoCloseTimer <= 0f)
                {
                    isShowing = false;
                    return;
                }
            }

            if (Time.frameCount > openedFrame && ContinuePressed())
            {
                if (!finishedTyping)
                {
                    visibleCharsFloat = totalChars;
                    bodyText.maxVisibleCharacters = totalChars;
                    hintText.text = "[E / Clic] Cerrar";
                }
                else
                {
                    isShowing = false;
                }
            }
        }

        private void LateUpdate()
        {
            if (markerRect == null) return;

            bool showMarker = elenaTransform != null
                              && elenaGiver != null
                              && elenaGiver.HasAvailableMission()
                              && !isShowing
                              && Time.timeScale > 0f
                              && (levelManager == null || (levelManager.Running && !levelManager.IsDone));

            markerGroup.alpha = Mathf.MoveTowards(markerGroup.alpha, showMarker ? 1f : 0f, 6f * Time.unscaledDeltaTime);
            if (markerGroup.alpha <= 0.01f || elenaTransform == null) return;

            float bob = Mathf.Sin(Time.time * 3.8f) * 0.08f;
            float pulse = 1f + 0.06f * Mathf.Sin(Time.time * 4.5f);
            markerRect.position = elenaTransform.position + Vector3.up * (elenaHeightOffset + bob);
            markerRect.localScale = Vector3.one * (0.0085f * pulse);

            Camera cam = Camera.main;
            if (cam != null) markerRect.forward = cam.transform.forward;
        }

        private static bool ContinuePressed()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) return true;

            Mouse mouse = Mouse.current;
            return mouse != null && mouse.leftButton.wasPressedThisFrame;
        }

        // ------------------------------------------------------------------ RETRATOS PROCEDURALES SDF

        private static Sprite GetPortraitSprite(string speaker)
        {
            string lower = (speaker ?? string.Empty).ToLowerInvariant();
            string key = lower.Contains("elena") ? "elena" : (lower.Contains("mateo") ? "mateo" : "default");

            if (portraits.TryGetValue(key, out Sprite cached) && cached != null) return cached;

            var tex = new Texture2D(PortraitSize, PortraitSize, TextureFormat.RGBA32, false)
            {
                name = "Portrait_" + key,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color[] pixels = new Color[PortraitSize * PortraitSize];
            for (int y = 0; y < PortraitSize; y++)
            {
                float ny = (y + 0.5f) / PortraitSize * 2f - 1f;
                for (int x = 0; x < PortraitSize; x++)
                {
                    float nx = (x + 0.5f) / PortraitSize * 2f - 1f;
                    Vector2 p = new Vector2(nx, ny);
                    pixels[y * PortraitSize + x] = key == "elena"
                        ? SampleElenaPortrait(p)
                        : (key == "mateo" ? SampleMateoPortrait(p) : SampleDefaultPortrait(p));
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();

            Sprite sp = Sprite.Create(tex, new Rect(0, 0, PortraitSize, PortraitSize), new Vector2(0.5f, 0.5f), 100f);
            portraits[key] = sp;
            return sp;
        }

        private static Color SampleElenaPortrait(Vector2 p)
        {
            Color col = UiKit.Hex("#1A3A2B");
            // Fondo circular cielo suave
            col = BlendOver(col, UiKit.Hex("#285A43"), Mask(p.magnitude - 0.92f));

            // Hombros y pañuelo verde
            float dShoulders = SdCircle(p - new Vector2(0f, -0.95f), 0.68f);
            col = BlendOver(col, UiKit.Hex("#2E7D54"), Mask(dShoulders));
            float dScarf = SdRoundedBox(p - new Vector2(0f, -0.50f), new Vector2(0.32f, 0.14f), 0.08f);
            col = BlendOver(col, UiKit.Hex("#58C478"), Mask(dScarf));

            // Cabello largo castaño detrás
            float dHairBack = SdCircle(p - new Vector2(0f, 0.05f), 0.56f);
            col = BlendOver(col, UiKit.Hex("#4A2F21"), Mask(dHairBack));

            // Cara cálida
            float dFace = SdCircle(p - new Vector2(0f, 0.04f), 0.42f);
            col = BlendOver(col, UiKit.Hex("#F2C29B"), Mask(dFace));

            // Bandana / flequillo verde y cabello superior
            float dHairTop = SdCircle(p - new Vector2(-0.08f, 0.36f), 0.36f);
            float dHairSide = SdCircle(p - new Vector2(0.24f, 0.28f), 0.25f);
            col = BlendOver(col, UiKit.Hex("#4A2F21"), Mask(Mathf.Min(dHairTop, dHairSide)) * Mask(dFace - 0.04f));

            float dHeadband = SdSegment(p, new Vector2(-0.38f, 0.25f), new Vector2(0.38f, 0.25f), 0.055f);
            col = BlendOver(col, UiKit.Hex("#58C478"), Mask(dHeadband) * Mask(dFace - 0.02f));

            // Ojos y sonrisa
            float dEyeL = SdCircle(p - new Vector2(-0.14f, 0.03f), 0.055f);
            float dEyeR = SdCircle(p - new Vector2(0.14f, 0.03f), 0.055f);
            col = BlendOver(col, UiKit.Hex("#1A1A1A"), Mask(Mathf.Min(dEyeL, dEyeR)));

            float dGlintL = SdCircle(p - new Vector2(-0.155f, 0.048f), 0.018f);
            float dGlintR = SdCircle(p - new Vector2(0.125f, 0.048f), 0.018f);
            col = BlendOver(col, Color.white, Mask(Mathf.Min(dGlintL, dGlintR)));

            float dSmile = Mathf.Abs(SdCircle(p - new Vector2(0f, -0.04f), 0.16f)) - 0.024f;
            if (p.y > -0.11f || Mathf.Abs(p.x) > 0.14f) dSmile = 1f;
            col = BlendOver(col, UiKit.Hex("#B85D4C"), Mask(dSmile));

            return col;
        }

        private static Color SampleMateoPortrait(Vector2 p)
        {
            Color col = UiKit.Hex("#28361E");
            col = BlendOver(col, UiKit.Hex("#3B552E"), Mask(p.magnitude - 0.92f));

            // Overol verde de jardinero y camisa crema
            float dShoulders = SdCircle(p - new Vector2(0f, -0.95f), 0.70f);
            col = BlendOver(col, UiKit.Hex("#D9C598"), Mask(dShoulders));
            float dOveralls = SdRoundedBox(p - new Vector2(0f, -0.78f), new Vector2(0.46f, 0.36f), 0.12f);
            col = BlendOver(col, UiKit.Hex("#3D7A47"), Mask(dOveralls));

            // Cara bronceada
            float dFace = SdCircle(p - new Vector2(0f, -0.02f), 0.42f);
            col = BlendOver(col, UiKit.Hex("#DDA57C"), Mask(dFace));

            // Ojos y sonrisa
            float dEyeL = SdCircle(p - new Vector2(-0.14f, -0.04f), 0.055f);
            float dEyeR = SdCircle(p - new Vector2(0.14f, -0.04f), 0.055f);
            col = BlendOver(col, UiKit.Hex("#1A1A1A"), Mask(Mathf.Min(dEyeL, dEyeR)));

            float dSmile = Mathf.Abs(SdCircle(p - new Vector2(0f, -0.10f), 0.16f)) - 0.025f;
            if (p.y > -0.17f || Mathf.Abs(p.x) > 0.14f) dSmile = 1f;
            col = BlendOver(col, UiKit.Hex("#7D402C"), Mask(dSmile));

            // Sombrero de paja de jardinero + cinta verde
            float dCrown = SdRoundedBox(p - new Vector2(0f, 0.42f), new Vector2(0.36f, 0.24f), 0.12f);
            float dBand = SdBox(p - new Vector2(0f, 0.27f), new Vector2(0.36f, 0.055f));
            float dBrim = SdRoundedBox(p - new Vector2(0f, 0.22f), new Vector2(0.68f, 0.07f), 0.035f);
            col = BlendOver(col, UiKit.Hex("#E3B958"), Mask(dCrown));
            col = BlendOver(col, UiKit.Hex("#428E4F"), Mask(dBand));
            col = BlendOver(col, UiKit.Hex("#F0CA6C"), Mask(dBrim));

            return col;
        }

        private static Color SampleDefaultPortrait(Vector2 p)
        {
            Color col = UiKit.Hex("#1A3A2B");
            col = BlendOver(col, UiKit.Hex("#285A43"), Mask(p.magnitude - 0.92f));
            float dLeaf = SdSegment(p, new Vector2(-0.28f, -0.28f), new Vector2(0.28f, 0.30f), 0.22f);
            col = BlendOver(col, UiKit.GreenLight, Mask(dLeaf));
            float dVein = SdSegment(p, new Vector2(-0.34f, -0.34f), new Vector2(0.16f, 0.18f), 0.03f);
            col = BlendOver(col, UiKit.Hex("#1A3A2B"), Mask(dVein));
            return col;
        }

        private static float Mask(float d) => Mathf.Clamp01(0.5f - d / (2.5f / PortraitSize));

        private static Color BlendOver(Color dst, Color src, float alphaMask)
        {
            float a = src.a * Mathf.Clamp01(alphaMask);
            if (a <= 0.001f) return dst;
            return Color.Lerp(dst, src, a);
        }

        private static float SdCircle(Vector2 p, float r) => p.magnitude - r;

        private static float SdBox(Vector2 p, Vector2 halfSize)
        {
            Vector2 d = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - halfSize;
            return Mathf.Min(Mathf.Max(d.x, d.y), 0f) + new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f)).magnitude;
        }

        private static float SdRoundedBox(Vector2 p, Vector2 halfSize, float radius)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x) - halfSize.x + radius, Mathf.Abs(p.y) - halfSize.y + radius);
            return Mathf.Min(Mathf.Max(q.x, q.y), 0f) + new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude - radius;
        }

        private static float SdSegment(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            Vector2 pa = p - a;
            Vector2 ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(0.0001f, Vector2.Dot(ba, ba)));
            return (pa - ba * h).magnitude - r;
        }
    }
}
