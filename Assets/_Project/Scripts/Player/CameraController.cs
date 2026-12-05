using UnityEngine;
using UnityEngine.InputSystem;

namespace EcoGenesis.Player
{
    /// <summary>
    /// Cámara conmutadora entre Tercera Persona (órbita) y Primera Persona.
    /// Presiona la tecla [V] o [C] (o haz clic en el botón en pantalla) para alternar.
    /// En Primera Persona, el brazo y herramienta permanecen visibles para ver las animaciones de recoger y depositar.
    /// </summary>
    public class CameraController : MonoBehaviour
    {
        public static CameraController Instance { get; private set; }

        [Header("Objetivo")]
        [SerializeField] private Transform target;
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private Vector3 pivotOffset = new Vector3(0f, 1.6f, 0f);

        [Header("Órbita (Tercera Persona)")]
        [SerializeField] private float distance = 4.5f;
        [SerializeField] private float minDistance = 0.8f;
        [SerializeField] private float sensitivity = 0.12f;
        [SerializeField] private float minPitch = -15f;
        [SerializeField] private float maxPitch = 60f;
        [SerializeField] private float startPitch = 18f;

        [Header("Modo Primera Persona")]
        [SerializeField] private bool isFirstPerson = false;
        [SerializeField] private Vector3 firstPersonEyeOffset = new Vector3(0f, 0.46f, 0.14f);
        [SerializeField] private float fpMinPitch = -75f;
        [SerializeField] private float fpMaxPitch = 75f;
        [SerializeField] private bool showOnScreenButton = true;

        [Header("Colisión")]
        [SerializeField] private LayerMask collisionMask = ~0;
        [SerializeField] private float collisionRadius = 0.25f;
        [SerializeField] private float zoomOutSmoothing = 6f;

        [Header("Cursor")]
        [SerializeField] private bool lockCursor = true;

        private float yaw;
        private float pitch;
        private float currentDistance;
        private Renderer[] targetRenderers;
        private bool renderersCached;
        private float fpDipTimer;
        private Camera cam;
        private float baseFov = 60f;
        private float fovPunchTimer;
        private float shakeTimer;

        public bool IsFirstPerson => isFirstPerson;

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            EcoGenesis.Core.GameEvents.TrashCollected += OnFpTrashCollected;
            EcoGenesis.Core.GameEvents.TrashSorted += OnCameraTrashSorted;
            EcoGenesis.Core.GameSettings.Changed += ApplySettings;
        }

        private void OnDisable()
        {
            EcoGenesis.Core.GameEvents.TrashCollected -= OnFpTrashCollected;
            EcoGenesis.Core.GameEvents.TrashSorted -= OnCameraTrashSorted;
            EcoGenesis.Core.GameSettings.Changed -= ApplySettings;
            if (cam != null) cam.fieldOfView = baseFov;
        }

        private void OnFpTrashCollected(EcoGenesis.Data.TrashData data)
        {
            if (isFirstPerson) fpDipTimer = 0.35f;
        }

        private void OnCameraTrashSorted(EcoGenesis.Data.TrashData data, bool correct)
        {
            if (correct) fovPunchTimer = 0.28f;
            else shakeTimer = 0.20f;
        }

        private void ApplySettings()
        {
            sensitivity = EcoGenesis.Core.GameSettings.MouseSensitivity;
            if (isFirstPerson != EcoGenesis.Core.GameSettings.PreferFirstPerson)
            {
                SetFirstPerson(EcoGenesis.Core.GameSettings.PreferFirstPerson);
            }
        }

        private void Start()
        {
            cam = GetComponent<Camera>();
            if (cam != null) baseFov = cam.fieldOfView;
            if (input == null && target != null) input = target.GetComponent<PlayerInputReader>();
            CalibrateFirstPersonEyeHeight();
            yaw = target != null ? target.eulerAngles.y : transform.eulerAngles.y;
            pitch = startPitch;
            currentDistance = distance;
            sensitivity = EcoGenesis.Core.GameSettings.MouseSensitivity;
            if (EcoGenesis.Core.GameSettings.PreferFirstPerson) isFirstPerson = true;
            SetCursorLocked(lockCursor);
            CacheTargetRenderers();
            ApplyFirstPersonVisuals(isFirstPerson);
        }

        private void LateUpdate()
        {
            if (target == null || input == null) return;

            HandleCursor();
            HandleViewToggleInput();

            Vector2 look = Cursor.lockState == CursorLockMode.Locked ? input.Look : Vector2.zero;
            yaw += look.x * sensitivity;

            float currentMinPitch = isFirstPerson ? fpMinPitch : minPitch;
            float currentMaxPitch = isFirstPerson ? fpMaxPitch : maxPitch;
            pitch = Mathf.Clamp(pitch - look.y * sensitivity, currentMinPitch, currentMaxPitch);

            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);

            if (isFirstPerson)
            {
                float fpDip = 0f;
                if (fpDipTimer > 0f)
                {
                    fpDipTimer -= Time.deltaTime;
                    float progress = 1f - Mathf.Clamp01(fpDipTimer / 0.35f);
                    fpDip = Mathf.Sin(progress * Mathf.PI);
                }

                // Primera Persona: cámara a la altura de los ojos con ligera inclinación sutil al recoger
                Quaternion fpRot = Quaternion.Euler(pitch + fpDip * 4f, yaw, 0f);
                Vector3 eyePos = target.position + target.rotation * firstPersonEyeOffset - Vector3.up * (fpDip * 0.06f);
                transform.SetPositionAndRotation(eyePos, fpRot);

                // En primera persona el personaje rota en Y junto con la cámara
                target.rotation = Quaternion.Euler(0f, yaw, 0f);
            }
            else
            {
                // Tercera Persona: órbita suave con prevención de colisiones
                Vector3 pivot = target.position + pivotOffset;
                Vector3 back = rotation * Vector3.back;

                float allowed = distance;
                if (Physics.SphereCast(pivot, collisionRadius, back, out RaycastHit hit, distance,
                        collisionMask, QueryTriggerInteraction.Ignore))
                {
                    allowed = Mathf.Max(minDistance, hit.distance);
                }

                currentDistance = allowed < currentDistance
                    ? allowed
                    : Mathf.Lerp(currentDistance, allowed, 1f - Mathf.Exp(-zoomOutSmoothing * Time.deltaTime));

                transform.SetPositionAndRotation(pivot + back * currentDistance, rotation);
            }

            if (fovPunchTimer > 0f && cam != null)
            {
                fovPunchTimer = Mathf.Max(0f, fovPunchTimer - Time.deltaTime);
                float pulse = fovPunchTimer > 0f
                    ? Mathf.Sin((1f - Mathf.Clamp01(fovPunchTimer / 0.28f)) * Mathf.PI)
                    : 0f;
                cam.fieldOfView = baseFov + 2.2f * pulse;
            }

            if (shakeTimer > 0f)
            {
                shakeTimer = Mathf.Max(0f, shakeTimer - Time.deltaTime);
                float amount = 0.06f * (shakeTimer / 0.20f);
                transform.position += transform.right * (Mathf.Sin(Time.time * 55f) * amount);
            }
        }

        private void HandleViewToggleInput()
        {
            if (Keyboard.current != null)
            {
                if (Keyboard.current.vKey.wasPressedThisFrame || Keyboard.current.cKey.wasPressedThisFrame)
                {
                    ToggleView();
                    return;
                }
            }

            if (Mouse.current != null)
            {
                if (Mouse.current.middleButton.wasPressedThisFrame)
                {
                    ToggleView();
                }
            }
        }

        public void ToggleView()
        {
            SetFirstPerson(!isFirstPerson);
        }

        public void SetFirstPerson(bool firstPerson)
        {
            isFirstPerson = firstPerson;
            if (!renderersCached) CacheTargetRenderers();
            ApplyFirstPersonVisuals(isFirstPerson);
        }

        private void CacheTargetRenderers()
        {
            if (target != null)
            {
                targetRenderers = target.GetComponentsInChildren<Renderer>(true);
                renderersCached = true;
            }
        }

        private void CalibrateFirstPersonEyeHeight()
        {
            if (target == null) return;

            Transform head = target.Find("Model/Body/Head");
            if (head != null)
            {
                float headLocalY = target.InverseTransformPoint(head.position).y;
                if (Mathf.Abs(firstPersonEyeOffset.y - headLocalY) > 0.25f)
                {
                    firstPersonEyeOffset = new Vector3(firstPersonEyeOffset.x, headLocalY, 0.14f);
                }
                return;
            }

            Transform model = target.Find("Model");
            if (model != null && model.localPosition.y < -0.5f && firstPersonEyeOffset.y > 0.9f)
            {
                firstPersonEyeOffset = new Vector3(firstPersonEyeOffset.x, 0.46f, 0.14f);
            }
        }

        public void RefreshRenderers()
        {
            renderersCached = false;
            CacheTargetRenderers();
            ApplyFirstPersonVisuals(isFirstPerson);
        }

        private void ApplyFirstPersonVisuals(bool firstPerson)
        {
            if (targetRenderers == null) return;

            for (int i = 0; i < targetRenderers.Length; i++)
            {
                Renderer r = targetRenderers[i];
                if (r == null) continue;

                // El brazo derecho (ArmR) y la vara/pinza recolectora permanecen VISIBLES en 1ª persona
                // para que el jugador vea su mano y herramienta al caminar, recoger y tirar al tacho.
                bool isArmOrTool = r.name.Contains("ArmR") || 
                                   r.name.Contains("Stick") || 
                                   r.name.Contains("Picker") || 
                                   r.name.Contains("Pincer") ||
                                   (r.transform.parent != null && r.transform.parent.name.Contains("ArmR"));

                r.shadowCastingMode = (firstPerson && !isArmOrTool)
                    ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly
                    : UnityEngine.Rendering.ShadowCastingMode.On;
            }
        }

        private void HandleCursor()
        {
            if (!lockCursor) return;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                SetCursorLocked(false);
            else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame
                     && Cursor.lockState != CursorLockMode.Locked)
                SetCursorLocked(true);
        }

        private static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void OnGUI()
        {
            if (!showOnScreenButton || !Application.isPlaying || Time.timeScale <= 0f) return;

            int w = 210;
            int h = 34;
            int x = Screen.width - w - 20;
            int y = Screen.height - h - 20;

            GUI.color = new Color(0.05f, 0.1f, 0.18f, 0.85f);
            GUI.Box(new Rect(x - 2, y - 2, w + 4, h + 4), GUIContent.none);

            GUI.color = Color.white;
            string text = isFirstPerson ? "[V] Vista: 1a Persona" : "[V] Vista: 3a Persona";

            GUIStyle style = new GUIStyle(GUI.skin.button)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 12,
                alignment = TextAnchor.MiddleCenter
            };
            style.normal.textColor = isFirstPerson
                ? new Color(0.2f, 1f, 0.6f)
                : new Color(0.35f, 0.85f, 1f);

            if (GUI.Button(new Rect(x, y, w, h), text, style))
            {
                ToggleView();
            }
        }
    }
}
