using EcoGenesis.Core;
using EcoGenesis.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EcoGenesis.Environment
{
    /// <summary>
    /// Neblina de contaminación: nubes bajas grisáceas que flotan alrededor del jugador y se disipan
    /// a medida que la naturaleza se recupera. Con el parque sano desaparece por completo.
    /// Complementa la niebla global (que solo cambia de color) con volumen y movimiento reales.
    /// </summary>
    public class SmogHaze : MonoBehaviour
    {
        [SerializeField] private float maxRate = 11f;
        [SerializeField, Range(0.02f, 0.3f)] private float maxAlpha = 0.16f;

        private ParticleSystem ps;
        private PlayerController player;
        private float health;
        private float pollution;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Spawn();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Spawn();

        private static void Spawn()
        {
            if (FindAnyObjectByType<SmogHaze>() != null) return;
            new GameObject("SmogHaze").AddComponent<SmogHaze>();
        }

        private void OnEnable() => GameEvents.HealthChanged += OnHealthChanged;
        private void OnDisable() => GameEvents.HealthChanged -= OnHealthChanged;
        private void OnHealthChanged(float h) => health = h;

        private void Start()
        {
            ps = gameObject.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 140;
            main.startLifetime = new ParticleSystem.MinMaxCurve(10f, 14f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(5f, 9f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.52f, 0.47f, 0.4f, 1f), new Color(0.4f, 0.4f, 0.38f, 1f));

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(55f, 2.5f, 55f);

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.15f, 0.45f); // deriva con el viento
            vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.15f;
            noise.scrollSpeed = 0.1f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(maxAlpha, 0.25f), new GradientAlphaKey(maxAlpha, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);

            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.sharedMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = MakePuffTexture() };
        }

        private void Update()
        {
            if (ps == null) return;
            if (player == null)
            {
                player = FindAnyObjectByType<PlayerController>();
                if (player == null) return;
            }

            // Sigue al jugador a media altura; las partículas ya emitidas quedan en el mundo.
            transform.position = player.transform.position + Vector3.up * 1.6f;

            float target = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.85f, health));
            pollution = Mathf.MoveTowards(pollution, target, Time.deltaTime * 0.25f);

            var emission = ps.emission;
            emission.rateOverTime = maxRate * pollution;
        }

        private static Texture2D MakePuffTexture()
        {
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float lump = 0.85f + 0.15f * Mathf.Sin(dx * 7f + dy * 5f) * Mathf.Cos(dy * 6f - dx * 3f);
                    float a = Mathf.Pow(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(1f - d)), 1.4f) * lump;
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            t.Apply();
            return t;
        }
    }
}
