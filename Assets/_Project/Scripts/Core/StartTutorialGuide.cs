using EcoGenesis.Audio;
using EcoGenesis.Data;
using EcoGenesis.Player;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EcoGenesis.Core
{
    /// <summary>
    /// Guía rápida interactiva al iniciar la partida: enseña movimiento, recoger con [E],
    /// reciclar en el tacho correcto y cambiar de cámara con [V]. Se oculta al terminar o con [Tab].
    /// </summary>
    public class StartTutorialGuide : MonoBehaviour
    {
        private static bool fullTutorialDone;

        private CanvasGroup cardGroup;
        private Image borderImage;
        private Image keyBadge;
        private TextMeshProUGUI stepHeaderText;
        private TextMeshProUGUI skipHintText;
        private TextMeshProUGUI keyBadgeText;
        private TextMeshProUGUI instructionText;
        private RectTransform progressFill;
        private Image progressFillImage;

        private PlayerInputReader input;
        private LevelManager levelManager;

        private int stepIndex;
        private bool showingReminder;
        private bool finished;
        private float startDelayTimer = 2.4f;
        private float stepTimer;
        private float moveAccumulated;
        private float flashTimer;
        private float reminderTimer;
        private bool step1Collected;
        private bool step2Sorted;
        private bool step3CameraSwitched;
        private bool trackedFpState;

        private static readonly string[] StepKeys = { "WASD", "E", "E", "V", "OK" };
        private static readonly string[] StepTexts =
        {
            "Muévete con WASD y mantén Shift para correr.",
            "Acércate a un residuo y pulsa [E] para recogerlo.",
            "Llévalo al tacho que brille en VERDE y pulsa [E]. (Q/R cambia)",
            "Pulsa [V] para alternar entre cámara en 1ª y 3ª persona.",
            "¡Listo! Limpia todo el mapa y supera el récord de tiempo."
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            fullTutorialDone = false;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureInstance();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnsureInstance();

        private static void EnsureInstance()
        {
            if (FindAnyObjectByType<StartTutorialGuide>() != null) return;
            var go = new GameObject("StartTutorialGuide");
            go.AddComponent<StartTutorialGuide>();
        }

        private void Awake()
        {
            BuildUi();
        }

        private void Start()
        {
            input = FindAnyObjectByType<PlayerInputReader>();
            levelManager = FindAnyObjectByType<LevelManager>();
            trackedFpState = CameraController.Instance != null && CameraController.Instance.IsFirstPerson;

            if (fullTutorialDone)
            {
                showingReminder = true;
                reminderTimer = 5f;
                ApplyReminderVisuals();
            }
            else
            {
                stepIndex = 0;
                ApplyStepVisuals();
            }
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

        private void OnTrashCollected(TrashData data)
        {
            if (!showingReminder && !finished && stepIndex == 1 && flashTimer <= 0f)
                step1Collected = true;
        }

        private void OnTrashSorted(TrashData data, bool correct)
        {
            if (!showingReminder && !finished && stepIndex == 2 && correct && flashTimer <= 0f)
                step2Sorted = true;
        }

        private void BuildUi()
        {
            Canvas canvas = UiKit.MakeCanvas("TutorialCanvas", 18);
            canvas.transform.SetParent(transform, false);

            Image panel = UiKit.MakeBorderedPanel(
                canvas.transform,
                "TutorialCard",
                new Vector2(1f, 0f),
                new Vector2(-30f, 76f),
                new Vector2(420f, 126f),
                UiKit.CardGlass,
                UiKit.GreenLight,
                2.5f
            );
            borderImage = panel;

            cardGroup = panel.gameObject.AddComponent<CanvasGroup>();
            cardGroup.alpha = 0f;
            cardGroup.blocksRaycasts = false;
            cardGroup.interactable = false;

            stepHeaderText = UiKit.MakeLabel(
                panel.transform,
                "GUÍA RÁPIDA · PASO 1/5",
                15f,
                UiKit.GreenLight,
                TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f),
                new Vector2(20f, -12f),
                new Vector2(260f, 22f),
                FontStyles.Bold
            );

            skipHintText = UiKit.MakeLabel(
                panel.transform,
                "[Tab] Omitir",
                14f,
                UiKit.Soft,
                TextAlignmentOptions.TopRight,
                new Vector2(1f, 1f),
                new Vector2(-20f, -12f),
                new Vector2(120f, 22f),
                FontStyles.Bold
            );

            keyBadge = UiKit.MakePanel(
                panel.transform,
                "KeyBadge",
                new Vector2(0f, 0.5f),
                new Vector2(20f, -2f),
                new Vector2(56f, 44f),
                UiKit.Blue
            );
            keyBadge.raycastTarget = false;

            keyBadgeText = UiKit.MakeLabel(
                keyBadge.transform,
                "WASD",
                15f,
                Color.white,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(54f, 42f),
                FontStyles.Bold
            );
            keyBadgeText.textWrappingMode = TextWrappingModes.NoWrap;

            instructionText = UiKit.MakeLabel(
                panel.transform,
                "",
                18f,
                UiKit.Cream,
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 0.5f),
                new Vector2(88f, -2f),
                new Vector2(314f, 54f),
                FontStyles.Bold
            );
            instructionText.textWrappingMode = TextWrappingModes.Normal;

            progressFill = UiKit.MakeBar(
                panel.transform,
                "TutorialProgress",
                new Vector2(0.5f, 0f),
                new Vector2(0f, 12f),
                new Vector2(380f, 6f),
                new Color(0f, 0f, 0f, 0.48f),
                UiKit.GreenLight,
                out progressFillImage
            );
        }

        private void Update()
        {
            if (input == null) input = FindAnyObjectByType<PlayerInputReader>();
            if (levelManager == null) levelManager = FindAnyObjectByType<LevelManager>();

            bool canPlay = Time.timeScale > 0f
                           && input != null && input.InputEnabled
                           && levelManager != null && levelManager.Running && !levelManager.IsDone;

            if (!canPlay)
            {
                cardGroup.alpha = Mathf.MoveTowards(cardGroup.alpha, 0f, 8f * Time.unscaledDeltaTime);
                return;
            }

            if (startDelayTimer > 0f)
            {
                startDelayTimer -= Time.deltaTime;
                cardGroup.alpha = Mathf.MoveTowards(cardGroup.alpha, 0f, 6f * Time.unscaledDeltaTime);
                return;
            }

            HandleHotkeys();

            if (finished && !showingReminder)
            {
                cardGroup.alpha = Mathf.MoveTowards(cardGroup.alpha, 0f, 4f * Time.deltaTime);
                return;
            }

            cardGroup.alpha = Mathf.MoveTowards(cardGroup.alpha, 1f, 6f * Time.deltaTime);

            if (showingReminder)
            {
                reminderTimer -= Time.deltaTime;
                UiKit.SetBar(progressFill, Mathf.Clamp01(reminderTimer / 6f));
                if (reminderTimer <= 0f)
                {
                    showingReminder = false;
                    finished = true;
                }
                return;
            }

            UpdateTutorialSteps();
        }

        private void HandleHotkeys()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.tabKey.wasPressedThisFrame)
            {
                if (!finished || showingReminder)
                {
                    showingReminder = false;
                    finished = true;
                    fullTutorialDone = true;
                    flashTimer = 0f;
                    AudioDirector.PlayUiClick();
                }
                return;
            }

            if (kb.hKey.wasPressedThisFrame)
            {
                if (showingReminder)
                {
                    showingReminder = false;
                    finished = true;
                }
                else
                {
                    showingReminder = true;
                    finished = false;
                    flashTimer = 0f;
                    reminderTimer = 6f;
                    ApplyReminderVisuals();
                    AudioDirector.PlayUiClick();
                }
            }
        }

        private void UpdateTutorialSteps()
        {
            if (flashTimer > 0f)
            {
                flashTimer -= Time.deltaTime;
                if (flashTimer <= 0f)
                {
                    AdvanceStep();
                }
                return;
            }

            stepTimer += Time.deltaTime;
            bool completeStep = false;

            switch (stepIndex)
            {
                case 0:
                    if (input.Move.sqrMagnitude > 0.05f) moveAccumulated += Time.deltaTime;
                    if (moveAccumulated >= 1.2f || stepTimer >= 12f) completeStep = true;
                    break;

                case 1:
                    if (step1Collected || stepTimer >= 25f) completeStep = true;
                    break;

                case 2:
                    if (step2Sorted || stepTimer >= 30f) completeStep = true;
                    break;

                case 3:
                    bool currentFp = CameraController.Instance != null && CameraController.Instance.IsFirstPerson;
                    bool cameraKey = Keyboard.current != null &&
                                     (Keyboard.current.vKey.wasPressedThisFrame || Keyboard.current.cKey.wasPressedThisFrame);
                    if (cameraKey || currentFp != trackedFpState) step3CameraSwitched = true;
                    if (step3CameraSwitched || stepTimer >= 14f) completeStep = true;
                    break;

                case 4:
                    if (stepTimer >= 4.5f)
                    {
                        fullTutorialDone = true;
                        finished = true;
                    }
                    break;
            }

            if (completeStep)
            {
                StartStepFlash();
            }
        }

        private void StartStepFlash()
        {
            flashTimer = 0.45f;
            if (keyBadge != null) keyBadge.color = UiKit.GreenVibrant;
            if (borderImage != null) borderImage.color = UiKit.Gold;
            if (progressFillImage != null) progressFillImage.color = UiKit.Gold;
            AudioDirector.PlayUiClick();
        }

        private void AdvanceStep()
        {
            stepIndex++;
            stepTimer = 0f;
            step1Collected = false;
            step2Sorted = false;
            step3CameraSwitched = false;
            trackedFpState = CameraController.Instance != null && CameraController.Instance.IsFirstPerson;

            if (stepIndex >= StepTexts.Length)
            {
                fullTutorialDone = true;
                finished = true;
                return;
            }

            ApplyStepVisuals();
        }

        private void ApplyStepVisuals()
        {
            int total = StepTexts.Length;
            stepHeaderText.text = "GUÍA RÁPIDA · PASO " + (stepIndex + 1) + "/" + total;
            skipHintText.text = "[Tab] Omitir";

            string key = StepKeys[stepIndex];
            keyBadgeText.text = key;
            keyBadgeText.fontSize = key.Length > 2 ? 15f : 22f;
            keyBadge.color = stepIndex == total - 1 ? UiKit.GreenVibrant : UiKit.Blue;

            borderImage.color = UiKit.GreenLight;
            instructionText.text = StepTexts[stepIndex];
            progressFillImage.color = UiKit.GreenLight;
            UiKit.SetBar(progressFill, (float)(stepIndex + 1) / total);
        }

        private void ApplyReminderVisuals()
        {
            stepHeaderText.text = "CONTROLES DEL JUEGO";
            skipHintText.text = "[H] Ocultar";
            keyBadgeText.text = "H";
            keyBadgeText.fontSize = 22f;
            keyBadge.color = UiKit.Blue;
            borderImage.color = UiKit.CardBorder;
            instructionText.text = "Controles: [E] Recoger/Reciclar · [Q/R] Cambiar · [V] Cámara · [H] Ayuda";
            progressFillImage.color = UiKit.Blue;
            UiKit.SetBar(progressFill, 1f);
        }
    }
}
