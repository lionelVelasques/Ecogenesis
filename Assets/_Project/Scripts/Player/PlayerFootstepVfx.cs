using UnityEngine;
using UnityEngine.SceneManagement;

namespace EcoGenesis.Player
{
    /// <summary>
    /// Sistema de partículas de polvo y huellas dinámicas:
    /// - Alterna pisadas sobre el suelo según la distancia recorrida caminando o corriendo.
    /// - Genera una ráfaga de polvo circular cuando el jugador aterriza tras un salto.
    /// - Auto-instanciable al cargar cualquier escena (cero configuración manual).
    /// </summary>
    public class PlayerFootstepVfx : MonoBehaviour
    {
        private PlayerController player;
        private CharacterController controller;
        private ParticleSystem particleSystemRef;
        private static Texture2D dustTexture;

        private Material dustMaterial;
        private float airTime;
        private float strideProgress;
        private float footSide = 1f;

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
            if (FindFirstObjectByType<PlayerFootstepVfx>() != null) return;
            var go = new GameObject("PlayerFootstepVfx");
            go.AddComponent<PlayerFootstepVfx>();
        }

        private void Awake()
        {
            BuildParticleSystem();
        }

        private void Start()
        {
            player = FindFirstObjectByType<PlayerController>();
            if (player != null) controller = player.GetComponent<CharacterController>();
        }

        private void BuildParticleSystem()
        {
            particleSystemRef = gameObject.AddComponent<ParticleSystem>();
            particleSystemRef.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = particleSystemRef.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 80;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.32f);
            main.startColor = new Color(0.85f, 0.82f, 0.72f, 0.40f); // Polvo cálido suave
            main.gravityModifier = -0.05f; // Flota suavemente hacia arriba

            var emission = particleSystemRef.emission;
            emission.enabled = false; // Emisión controlada por código

            var shape = particleSystemRef.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.25f;

            var sizeOverLife = particleSystemRef.sizeOverLifetime;
            sizeOverLife.enabled = true;
            AnimationCurve curve = new AnimationCurve();
            curve.AddKey(0f, 0.4f);
            curve.AddKey(0.3f, 1f);
            curve.AddKey(1f, 1.4f);
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, curve);

            var colorOverLife = particleSystemRef.colorOverLifetime;
            colorOverLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.88f, 0.85f, 0.75f), 0f), new GradientColorKey(new Color(0.75f, 0.85f, 0.72f), 1f) },
                new[] { new GradientAlphaKey(0.5f, 0f), new GradientAlphaKey(0.35f, 0.4f), new GradientAlphaKey(0f, 1f) }
            );
            colorOverLife.color = grad;

            // Material suave
            var renderer = particleSystemRef.GetComponent<ParticleSystemRenderer>();
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                dustMaterial = new Material(shader);
                if (dustTexture == null) dustTexture = CreateSoftCircleTexture();
                dustMaterial.mainTexture = dustTexture;
                renderer.sharedMaterial = dustMaterial;
            }
        }

        private void OnDestroy()
        {
            if (dustMaterial != null) Destroy(dustMaterial);
        }

        private void LateUpdate()
        {
            if (player == null)
            {
                player = FindFirstObjectByType<PlayerController>();
                if (player != null) controller = player.GetComponent<CharacterController>();
                if (player == null) return;
            }

            if (controller == null || Time.deltaTime <= 0f) return;
            if (!controller.isGrounded)
            {
                airTime += Time.deltaTime;
                strideProgress = 0f;
                return;
            }

            Vector3 feet = controller.bounds.center;
            feet.y = controller.bounds.min.y;
            if (airTime > 0.15f) EmitirPolvoAterrizaje(GroundPoint(feet));
            airTime = 0f;
            Vector3 motion = Vector3.ProjectOnPlane(controller.velocity, Vector3.up);
            float speed = motion.magnitude;
            if (speed < 0.15f)
            {
                strideProgress = 0f;
                return;
            }
            float intensity = Mathf.Clamp01(speed / 6f);
            strideProgress += speed * Time.deltaTime / Mathf.Lerp(0.65f, 1.45f, intensity);
            if (strideProgress >= 1f)
            {
                strideProgress %= 1f;
                Vector3 step = feet + player.transform.right * (0.13f * footSide) - motion.normalized * 0.12f;
                EmitirPolvoPasos(GroundPoint(step), motion.normalized, intensity);
                footSide = -footSide;
            }
        }

        private static Vector3 GroundPoint(Vector3 foot)
        {
            if (Physics.Raycast(foot + Vector3.up * .25f, Vector3.down, out var hit, .6f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return hit.point + hit.normal * .035f;
            return foot + Vector3.up * .035f;
        }

        private void EmitirPolvoPasos(Vector3 pos, Vector3 heading, float intensity)
        {
            int count = intensity > .7f ? 5 : 3;
            for (int i = 0; i < count; i++)
            {
                Vector2 spread = Random.insideUnitCircle;
                Vector3 drift = new Vector3(spread.x, 0f, spread.y);
                particleSystemRef.Emit(new ParticleSystem.EmitParams {
                    position = pos + drift * .06f,
                    velocity = drift * .25f - heading * (.18f + intensity * .4f) + Vector3.up * Random.Range(.12f, .3f),
                    startSize = Random.Range(.13f, .22f) * (1f + intensity * .5f),
                    startColor = new Color(.85f, .78f, .66f, .4f + intensity * .25f)
                }, 1);
            }
        }

        private void EmitirPolvoAterrizaje(Vector3 pos)
        {
            Vector3 groundCenter = pos + Vector3.up * 0.05f;
            int count = 10;
            for (int i = 0; i < count; i++)
            {
                float angle = (i / (float)count) * Mathf.PI * 2f;
                Vector3 outward = new Vector3(Mathf.Cos(angle), 0.2f, Mathf.Sin(angle));
                var emitParams = new ParticleSystem.EmitParams
                {
                    position = groundCenter + outward * 0.15f,
                    velocity = outward * Random.Range(0.6f, 1.2f) + Vector3.up * 0.35f,
                    startSize = Random.Range(0.22f, 0.35f),
                    startColor = new Color(0.88f, 0.85f, 0.72f, 0.55f)
                };
                particleSystemRef.Emit(emitParams, 1);
            }
        }

        private static Texture2D CreateSoftCircleTexture()
        {
            const int n = 32;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float nx = (x + 0.5f) / n * 2f - 1f;
                    float ny = (y + 0.5f) / n * 2f - 1f;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);
                    float alpha = Mathf.Clamp01(1f - dist);
                    alpha = Mathf.SmoothStep(0f, 1f, alpha);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply();
            return tex;
        }
    }
}
