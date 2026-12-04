using System.Collections;
using EcoGenesis.Audio;
using EcoGenesis.Environment;
using EcoGenesis.Interaction;
using EcoGenesis.Player;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EcoGenesis.Core
{
    /// <summary>
    /// Pantalla de Victoria y Celebración de Fin de Nivel (Level Victory Overlay):
    /// - Se activa automáticamente cuando se limpia el parque o se alcanza el 100% de salud ambiental.
    /// - Muestra un panel modal con confeti, 3 estrellas doradas animadas (⭐⭐⭐) y estadísticas de partida.
    /// - Incluye botón interactivo directo para avanzar al "Nivel 2: Ribera del Mantaro" o reiniciar.
    /// - Auto-instanciable al cargar cualquier escena (cero configuración manual).
    /// </summary>
    public class VictoryScreenOverlay : MonoBehaviour
    {
        private Canvas canvas;
        private CanvasGroup canvasGroup;
        private RectTransform panelRect;
        private TextMeshProUGUI titleLabel;
        private TextMeshProUGUI statsLabel;
        private readonly Image[] starImages = new Image[3];
        private Button nextLevelBtn;
        private Button replayBtn;
        private Button menuBtn;

        private EnvironmentalManager environment;
        private ScoreManager score;
        private PlayerInventory inventory;
        private LevelManager levelManager;
        private LevelManager.LevelResult pendingResult;
        private int initialTrashCount;
        private bool hasWon;
        private float checkTimer;
        private float gameTime;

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
            if (FindAnyObjectByType<VictoryScreenOverlay>() != null) return;
            var go = new GameObject("VictoryScreenOverlay");
            go.AddComponent<VictoryScreenOverlay>();
        }

        private void Awake()
        {
            BuildVictoryUi();
        }

        private void Start()
        {
            environment = FindAnyObjectByType<EnvironmentalManager>();
            score = FindAnyObjectByType<ScoreManager>();
            inventory = FindAnyObjectByType<PlayerInventory>();
            levelManager = FindAnyObjectByType<LevelManager>();
            initialTrashCount = FindObjectsByType<TrashItem>().Length;
        }

        private void OnEnable() => LevelManager.Completed += OnLevelManagerCompleted;
        private void OnDisable() => LevelManager.Completed -= OnLevelManagerCompleted;

        private void BuildVictoryUi()
        {
            var go = new GameObject("VictoryCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);

            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90; // Por encima de todo el HUD

            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGroup = go.AddComponent<CanvasGroup>();
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;

            // Fondo semitransparente oscuro
            Image backdrop = UiKit.MakePanel(
                go.transform,
                "Backdrop",
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(2400f, 1400f),
                new Color(0.02f, 0.05f, 0.04f, 0.82f)
            );

            // Ventana modal de victoria
            Image modal = UiKit.MakeBorderedPanel(
                go.transform,
                "VictoryModal",
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(680f, 575f),
                new Color(0.04f, 0.11f, 0.08f, 0.98f),
                UiKit.GreenLight,
                3f
            );
            panelRect = modal.rectTransform;

            // Insignia superior
            UiKit.MakeLabel(
                panelRect,
                "¡RESTAURACIÓN ECOLÓGICA COMPLETADA!",
                18f,
                UiKit.GreenLight,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f),
                new Vector2(0f, -34f),
                new Vector2(620f, 28f),
                FontStyles.Bold
            );

            // Título principal
            titleLabel = UiKit.MakeLabel(
                panelRect,
                "¡PARQUE CENTRAL RECUPERADO!",
                34f,
                UiKit.Cream,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f),
                new Vector2(0f, -76f),
                new Vector2(620f, 48f),
                FontStyles.Bold
            );

            // Contenedor de las 3 estrellas doradas
            var starsContainer = new GameObject("StarsContainer", typeof(RectTransform));
            starsContainer.transform.SetParent(panelRect, false);
            var starsRect = starsContainer.GetComponent<RectTransform>();
            starsRect.anchoredPosition = new Vector2(0f, 88f);
            starsRect.sizeDelta = new Vector2(260f, 70f);

            for (int i = 0; i < 3; i++)
            {
                float posX = (i - 1) * 80f;
                starImages[i] = UiKit.MakeIcon(
                    starsRect,
                    UiKit.IconStar,
                    new Vector2(0.5f, 0.5f),
                    new Vector2(posX, 0f),
                    new Vector2(58f, 58f),
                    new Color(1f, 1f, 1f, 0.18f)
                );
            }

            // Panel de estadísticas de limpieza
            Image statsBox = UiKit.MakeBorderedPanel(
                panelRect,
                "StatsBox",
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -20f),
                new Vector2(580f, 132f),
                new Color(0.02f, 0.06f, 0.04f, 0.9f),
                new Color(0.2f, 0.6f, 0.4f, 0.4f),
                1.5f
            );

            statsLabel = UiKit.MakeLabel(
                statsBox.transform,
                "Residuos clasificados: 100%\nPrecisión: 95% · Puntos: 150 Pts",
                20f,
                UiKit.Cream,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(550f, 114f),
                FontStyles.Normal
            );

            // Botón: Siguiente Nivel
            nextLevelBtn = UiKit.MakeButton(
                panelRect,
                "Siguiente Nivel: Ribera del Mantaro >>",
                new Vector2(0.5f, 0f),
                new Vector2(0f, 142f),
                new Vector2(480f, 52f),
                AvanzarSiguienteNivel,
                UiKit.GreenVibrant
            );

            // Botón: Repetir nivel
            replayBtn = UiKit.MakeButton(
                panelRect,
                "Volver a Jugar",
                new Vector2(0.5f, 0f),
                new Vector2(0f, 88f),
                new Vector2(480f, 44f),
                ReiniciarNivel,
                new Color(0.12f, 0.22f, 0.17f, 0.95f)
            );

            // Botón: Menú principal
            menuBtn = UiKit.MakeButton(
                panelRect,
                "Volver al Menú Principal",
                new Vector2(0.5f, 0f),
                new Vector2(0f, 32f),
                new Vector2(480f, 44f),
                VolverAlMenu,
                UiKit.ButtonSecondary
            );
        }

        private void Update()
        {
            if (hasWon) return;
            if (levelManager != null)
            {
                if (!levelManager.Running) return;
                // LevelManager dispara OnLevelManagerCompleted al recoger y clasificar todo.
                return;
            }

            gameTime += Time.unscaledDeltaTime;

            checkTimer -= Time.deltaTime;
            if (checkTimer > 0f) return;
            checkTimer = 0.5f;

            int remainingTrash = FindObjectsByType<TrashItem>().Length;
            bool mochilaVacia = inventory == null || inventory.Items.Count == 0;

            if (initialTrashCount > 0 && remainingTrash == 0 && mochilaVacia)
            {
                TriggerVictory(3);
            }
        }

        private void OnLevelManagerCompleted(LevelManager.LevelResult result)
        {
            if (hasWon) return;
            pendingResult = result;
            TriggerVictory(result.stars);
        }

        public void TriggerVictory(int starsCount)
        {
            if (hasWon) return;
            hasWon = true;

            // Desbloquear cursor para interactuar con botones
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            // Desactivar movimiento del personaje
            var input = FindAnyObjectByType<PlayerInputReader>();
            if (input != null) input.InputEnabled = false;

            // Título dinámico y estadísticas con récord de tiempo
            string activeScene = SceneManager.GetActiveScene().name;
            int levelIndex = LevelCatalog.ActiveIndex(activeScene);
            titleLabel.text = levelIndex >= 0
                ? "¡" + LevelCatalog.Levels[levelIndex].title.ToUpperInvariant() + " RECUPERADO!"
                : "¡NIVEL RECUPERADO!";

            int puntos = score != null ? score.Points : 120;
            float accuracy = score != null ? Mathf.RoundToInt(score.Accuracy01 * 100f) : 100f;
            float finalTime = pendingResult != null
                ? pendingResult.seconds
                : (levelManager != null && levelManager.Elapsed > 0.1f ? levelManager.Elapsed : gameTime);
            bool isNewRecord = pendingResult != null
                ? pendingResult.newRecord
                : (levelIndex >= 0 && LevelCatalog.SaveBestTime(levelIndex, finalTime));
            float best = levelIndex >= 0 ? LevelCatalog.BestTime(levelIndex) : finalTime;

            string recordLine = isNewRecord
                ? "<color=#F2C14E>¡NUEVO RÉCORD DEL NIVEL!</color>"
                : (best > 0f ? "Mejor marca: " + LevelCatalog.FormatTime(best) : "Primera marca guardada");

            statsLabel.text = $"<b>Residuos:</b> 100%   |   <b>Precisión:</b> {accuracy}%\n" +
                              $"<b>Puntos Eco:</b> {puntos} Pts   |   <b>Tiempo:</b> {LevelCatalog.FormatTime(finalTime)}\n" +
                              $"{recordLine}";

            // Verificar si existe siguiente nivel
            int nextIdx = LevelCatalog.NextLevelIndex(levelIndex);
            bool hasNext = nextIdx >= 0;

            if (hasNext)
            {
                string nextTitle = LevelCatalog.Levels[nextIdx].title;
                var btnText = nextLevelBtn.GetComponentInChildren<TextMeshProUGUI>();
                if (btnText != null) btnText.text = $"Siguiente: {nextTitle} >>";
                nextLevelBtn.gameObject.SetActive(true);
            }
            else
            {
                nextLevelBtn.gameObject.SetActive(false);
            }

            SpawnVictoryConfetti();
            AudioDirector.PlayUiClick();
            StartCoroutine(AnimarVictoria(starsCount));
        }

        private static void SpawnVictoryConfetti()
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            var go = new GameObject("VictoryConfetti");
            go.transform.position = cam.transform.position + cam.transform.forward * 4.5f + cam.transform.up * 1.4f;

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.useUnscaledTime = true;
            main.loop = false;
            main.duration = 2.5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 7.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.20f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.45f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 120;

            var colorGrad = new Gradient();
            colorGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(UiKit.Gold, 0f),
                    new GradientColorKey(UiKit.GreenLight, 0.22f),
                    new GradientColorKey(new Color(0.35f, 0.85f, 1f), 0.45f),
                    new GradientColorKey(new Color(1f, 0.52f, 0.42f), 0.68f),
                    new GradientColorKey(new Color(0.95f, 0.45f, 0.85f), 0.85f),
                    new GradientColorKey(Color.white, 1f)
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) }
            );
            main.startColor = new ParticleSystem.MinMaxGradient(colorGrad);

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 75) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.8f;

            var spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-6f, 6f);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                var mat = new Material(shader) { mainTexture = Texture2D.whiteTexture };
                renderer.material = mat;
                Destroy(mat, 4.6f);
            }

            ps.Play();
            Destroy(go, 4.5f);
        }

        private IEnumerator AnimarVictoria(int starsCount)
        {
            canvasGroup.blocksRaycasts = true;
            canvasGroup.interactable = true;

            // Pop de entrada del panel
            panelRect.localScale = Vector3.one * 0.75f;
            float t = 0f;
            while (t < 0.45f)
            {
                t += Time.unscaledDeltaTime;
                float progress = Mathf.Clamp01(t / 0.45f);
                float ease = 1f - Mathf.Pow(1f - progress, 3f);
                canvasGroup.alpha = ease;
                panelRect.localScale = Vector3.Lerp(Vector3.one * 0.75f, Vector3.one, ease);
                yield return null;
            }

            // Animar las estrellas una por una con sonido y brillo dorado
            for (int i = 0; i < starsCount; i++)
            {
                yield return new WaitForSecondsRealtime(0.25f);
                starImages[i].color = UiKit.Gold;
                starImages[i].rectTransform.localScale = Vector3.one * 1.4f;

                float st = 0f;
                while (st < 0.2f)
                {
                    st += Time.unscaledDeltaTime;
                    starImages[i].rectTransform.localScale = Vector3.Lerp(Vector3.one * 1.4f, Vector3.one, st / 0.2f);
                    yield return null;
                }
            }
        }

        private void AvanzarSiguienteNivel()
        {
            Time.timeScale = 1f;
            PlayerPrefs.SetInt("eco_autostart", 1);
            PlayerPrefs.SetInt("eco_loadsave", 0);
            string activeScene = SceneManager.GetActiveScene().name;
            int levelIndex = LevelCatalog.ActiveIndex(activeScene);
            int nextIdx = LevelCatalog.NextLevelIndex(levelIndex);
            if (nextIdx >= 0)
            {
                LevelCatalog.SetActiveLevelIndex(nextIdx);
                SceneManager.LoadScene(LevelCatalog.Levels[nextIdx].scene);
            }
            else
            {
                VolverAlMenu();
            }
        }

        private void ReiniciarNivel()
        {
            Time.timeScale = 1f;
            PlayerPrefs.SetInt("eco_autostart", 1);
            PlayerPrefs.SetInt("eco_loadsave", 0);
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        private void VolverAlMenu()
        {
            Time.timeScale = 1f;
            PlayerPrefs.SetInt("eco_autostart", 0);
            PlayerPrefs.SetInt("eco_loadsave", 0);
            LevelCatalog.SetActiveLevelIndex(0);
            SceneManager.LoadScene("Park_Prototype");
        }
    }
}
