using EcoGenesis.Core;
using EcoGenesis.Data;
using UnityEngine;

namespace EcoGenesis.Player
{
    /// <summary>
    /// Animación procedural realista para el personaje:
    /// - Caminar y correr natural con balanceo de extremidades.
    /// - Recolección realista con vara/manos (inclinación humana sutil de 12°, sin picotear como pollo).
    /// - Animación de tirar la basura al contenedor ecológico (brazo alzado y soltado hacia el tacho).
    /// - Brazo y herramienta visibles y animados tanto en 3ª persona como en 1ª persona.
    /// </summary>
    public class ProceduralCharacterAnimator : MonoBehaviour
    {
        [Header("Estructura del Personaje")]
        [SerializeField] private Transform body;
        [SerializeField] private Transform leftArm;
        [SerializeField] private Transform rightArm;
        [SerializeField] private Transform leftLeg;
        [SerializeField] private Transform rightLeg;

        [Header("Locomoción")]
        [SerializeField] private float swingAngle = 40f;
        [SerializeField] private float stepFrequency = 8.5f;

        [Header("Herramienta y Postura")]
        [SerializeField] private bool usePickerStick = true;
        [SerializeField] private float pickupDuration = 0.40f;
        [SerializeField] private float disposeDuration = 0.48f;

        private PlayerController controller;
        private Vector3 bodyBase;
        private Quaternion bodyBaseRot;
        private Vector3 rightArmBasePos;
        private Quaternion rightArmBaseRot;
        private float phase;
        private float pickupTimer;
        private float disposeTimer;
        private GameObject pickerStick;
        private bool hasSpawnedDropParticle;

        public void Configure(Transform bodyPivot, Transform leftArmPivot, Transform rightArmPivot,
            Transform leftLegPivot, Transform rightLegPivot)
        {
            body = bodyPivot;
            leftArm = leftArmPivot;
            rightArm = rightArmPivot;
            leftLeg = leftLegPivot;
            rightLeg = rightLegPivot;
        }

        private void Awake()
        {
            controller = GetComponentInParent<PlayerController>();
            if (body != null)
            {
                bodyBase = body.localPosition;
                bodyBaseRot = body.localRotation;
            }
            if (rightArm != null)
            {
                rightArmBasePos = rightArm.localPosition;
                rightArmBaseRot = rightArm.localRotation;
            }
        }

        private void Start()
        {
            if (usePickerStick)
            {
                CreatePickerStick();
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
            TriggerPickupAnimation();
        }

        private void OnTrashSorted(TrashData data, bool correct)
        {
            TriggerDisposeAnimation();
        }

        /// <summary>
        /// Animación realista de agacharse ligeramente y recoger con la vara.
        /// </summary>
        public void TriggerPickupAnimation()
        {
            pickupTimer = pickupDuration;
        }

        /// <summary>
        /// Animación de alzar la mano y soltar la basura dentro del contenedor.
        /// </summary>
        public void TriggerDisposeAnimation()
        {
            disposeTimer = disposeDuration;
            hasSpawnedDropParticle = false;
        }

        private void Update()
        {
            float speed = controller != null ? Mathf.Clamp01(controller.Speed01 * 1.5f) : 0f;
            phase += Time.deltaTime * stepFrequency * Mathf.Lerp(0.6f, 1.4f, speed);

            float swing = Mathf.Sin(phase) * swingAngle * speed;
            float idle = Mathf.Sin(Time.time * 1.5f) * 2.5f * (1f - speed);

            bool isFirstPerson = CameraController.Instance != null && CameraController.Instance.IsFirstPerson;

            // 1. Curva de recolección (0 -> 1 -> 0)
            float pickupBlend = 0f;
            if (pickupTimer > 0f)
            {
                pickupTimer -= Time.deltaTime;
                float progress = 1f - Mathf.Clamp01(pickupTimer / pickupDuration);
                pickupBlend = Mathf.Sin(progress * Mathf.PI);
            }

            // 2. Curva de botar al tacho (0 -> 1 -> 0)
            float disposeBlend = 0f;
            if (disposeTimer > 0f)
            {
                disposeTimer -= Time.deltaTime;
                float progress = 1f - Mathf.Clamp01(disposeTimer / disposeDuration);
                disposeBlend = Mathf.Sin(progress * Mathf.PI);

                // Soltar objeto al tacho a mitad de animación
                if (!hasSpawnedDropParticle && progress >= 0.45f)
                {
                    hasSpawnedDropParticle = true;
                    SpawnTrashDropEffect();
                }
            }

            // === BRAZO DERECHO (Herramienta / Recolección / Tacho) ===
            if (rightArm != null)
            {
                // Posición base de balanceo al caminar
                float baseArmAngle = -swing - idle;

                // En 1ra persona mantenemos el brazo ligeramente visible en la esquina inferior
                if (isFirstPerson)
                {
                    baseArmAngle = Mathf.Lerp(18f, baseArmAngle * 0.3f, speed);
                }

                // Mezcla con recogida realista (se extiende adelante y abajo 45°)
                float targetAngle = baseArmAngle;
                if (pickupBlend > 0.001f)
                {
                    targetAngle = Mathf.Lerp(baseArmAngle, 52f, pickupBlend);
                }
                // Mezcla con botar al tacho (se alza hacia adelante y arriba -40°)
                else if (disposeBlend > 0.001f)
                {
                    float flick = (disposeTimer < disposeDuration * 0.5f) ? 14f : 0f;
                    targetAngle = Mathf.Lerp(baseArmAngle, -38f + flick, disposeBlend);
                }

                // Aplicar rotación y leve traslación hacia adelante para que se vea claro en 1ra persona
                Vector3 armOffset = Vector3.zero;
                if (isFirstPerson)
                {
                    armOffset = Vector3.forward * (0.08f + pickupBlend * 0.16f + disposeBlend * 0.20f)
                                + Vector3.up * (disposeBlend * 0.08f - pickupBlend * 0.05f);
                }

                rightArm.localPosition = rightArmBasePos + armOffset;
                rightArm.localRotation = Quaternion.Euler(targetAngle, isFirstPerson ? -8f : 0f, 0f);
            }

            // === BRAZO IZQUIERDO ===
            if (leftArm != null)
            {
                float leftArmAngle = swing + idle;
                if (pickupBlend > 0.001f)
                {
                    leftArmAngle = Mathf.Lerp(leftArmAngle, 12f, pickupBlend);
                }
                else if (disposeBlend > 0.001f)
                {
                    leftArmAngle = Mathf.Lerp(leftArmAngle, 8f, disposeBlend);
                }
                Rotate(leftArm, leftArmAngle);
            }

            // === PIERNAS (Flexión humana sutil) ===
            if (leftLeg != null && rightLeg != null)
            {
                float leftLegAngle = Mathf.Lerp(-swing, -8f, pickupBlend);
                float rightLegAngle = Mathf.Lerp(swing, 6f, pickupBlend);
                Rotate(leftLeg, leftLegAngle);
                Rotate(rightLeg, rightLegAngle);
            }

            // === TORSO / CUERPO (Inclinación humana natural de 12°, NO de 48°) ===
            if (body != null)
            {
                float bob = Mathf.Abs(Mathf.Sin(phase)) * 0.04f * speed + Mathf.Sin(Time.time * 2f) * 0.006f * (1f - speed);
                
                // Leve flexión de rodillas y avance suave al recoger
                float humanBend = pickupBlend * 12f + disposeBlend * 7f;
                float humanDrop = pickupBlend * 0.09f;

                Vector3 targetPos = bodyBase + Vector3.up * bob 
                                    - Vector3.up * humanDrop 
                                    + Vector3.forward * (pickupBlend * 0.06f);

                body.localPosition = targetPos;
                body.localRotation = bodyBaseRot * Quaternion.Euler(humanBend, 0f, 0f);
            }
        }

        private static void Rotate(Transform pivot, float angleX)
        {
            if (pivot != null) pivot.localRotation = Quaternion.Euler(angleX, 0f, 0f);
        }

        private void CreatePickerStick()
        {
            if (pickerStick != null || rightArm == null) return;

            // Vara / Bastón recolector ecológico sujeto a la mano derecha
            pickerStick = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pickerStick.name = "TrashPickerStick";

            var col = pickerStick.GetComponent<Collider>();
            if (col != null) Destroy(col);

            pickerStick.transform.SetParent(rightArm, false);
            pickerStick.transform.localPosition = new Vector3(0.06f, -0.42f, 0.22f);
            pickerStick.transform.localRotation = Quaternion.Euler(75f, 0f, 0f);
            pickerStick.transform.localScale = new Vector3(0.035f, 0.42f, 0.035f);

            // Pinza en la punta del recolector
            var pincer = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pincer.name = "PincerTip";
            var pcol = pincer.GetComponent<Collider>();
            if (pcol != null) Destroy(pcol);

            pincer.transform.SetParent(pickerStick.transform, false);
            pincer.transform.localPosition = new Vector3(0f, 0.98f, 0f);
            pincer.transform.localScale = new Vector3(2.2f, 0.18f, 1.4f);

            var rend = pickerStick.GetComponent<Renderer>();
            if (rend != null) rend.material.color = new Color(0.15f, 0.75f, 0.95f); // Celeste brillante

            var prend = pincer.GetComponent<Renderer>();
            if (prend != null) prend.material.color = new Color(1f, 0.65f, 0.1f); // Naranja pinza

            // Notificar a la cámara para que mantenga visible el brazo y la herramienta en 1ra persona
            if (CameraController.Instance != null)
            {
                CameraController.Instance.RefreshRenderers();
            }
        }

        private void SpawnTrashDropEffect()
        {
            // Pequeño residuo visual que cae hacia el tacho de basura
            Vector3 dropOrigin = rightArm != null ? rightArm.position + rightArm.forward * 0.4f : transform.position + Vector3.up;
            GameObject drop = GameObject.CreatePrimitive(PrimitiveType.Cube);
            drop.name = "DroppedTrash";
            drop.transform.position = dropOrigin;
            drop.transform.localScale = new Vector3(0.12f, 0.12f, 0.12f);

            var rend = drop.GetComponent<Renderer>();
            if (rend != null) rend.material.color = new Color(0.9f, 0.85f, 0.3f); // Amarillo reciclaje

            var col = drop.GetComponent<Collider>();
            if (col != null) col.isTrigger = true;

            var rb = drop.AddComponent<Rigidbody>();
            rb.mass = 0.1f;
            rb.linearVelocity = (transform.forward * 1.2f + Vector3.down * 0.5f);

            Destroy(drop, 1.0f);
        }
    }
}
