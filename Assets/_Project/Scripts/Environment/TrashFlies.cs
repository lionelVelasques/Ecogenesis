using System.Collections.Generic;
using EcoGenesis.Core;
using EcoGenesis.Interaction;
using EcoGenesis.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EcoGenesis.Environment
{
    /// <summary>
    /// Moscas que zumban alrededor de la basura sin recoger: cuenta la historia visualmente (basura = suciedad)
    /// y desaparecen en cuanto la recoges. Con el parque más sano hay menos moscas. Incluye zumbido 3D al acercarte.
    /// Solo simula las basuras cercanas al jugador, así que no pesa.
    /// </summary>
    public class TrashFlies : MonoBehaviour
    {
        [SerializeField] private float activeRadius = 38f;
        [SerializeField] private float buzzRadius = 7f;
        [SerializeField, Range(0f, 1f)] private float buzzVolume = 0.28f;

        private readonly List<TrashItem> trash = new List<TrashItem>();
        private ParticleSystem flies;
        private ParticleSystem.Particle[] buffer = new ParticleSystem.Particle[300];
        private AudioSource buzz;
        private PlayerController player;
        private float refreshTimer;
        private float health;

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
            if (FindAnyObjectByType<TrashFlies>() != null) return;
            new GameObject("TrashFlies").AddComponent<TrashFlies>();
        }

        private void OnEnable() => GameEvents.HealthChanged += OnHealthChanged;
        private void OnDisable() => GameEvents.HealthChanged -= OnHealthChanged;
        private void OnHealthChanged(float h) => health = h;

        private void Start()
        {
            flies = gameObject.AddComponent<ParticleSystem>();
            var main = flies.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = buffer.Length;
            main.startLifetime = 1f;
            main.startSpeed = 0f;
            var emission = flies.emission;
            emission.enabled = false;
            var shape = flies.shape;
            shape.enabled = false;

            var r = flies.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.sharedMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = MakeDot() };
            flies.Play();

            buzz = gameObject.AddComponent<AudioSource>();
            buzz.clip = MakeBuzz();
            buzz.loop = true;
            buzz.spatialBlend = 1f;
            buzz.rolloffMode = AudioRolloffMode.Linear;
            buzz.minDistance = 0.5f;
            buzz.maxDistance = buzzRadius;
            buzz.volume = 0f;
            buzz.Play();
        }

        private void Update()
        {
            if (player == null)
            {
                player = FindAnyObjectByType<PlayerController>();
                if (player == null) return;
            }

            refreshTimer -= Time.deltaTime;
            if (refreshTimer <= 0f)
            {
                refreshTimer = 1.5f;
                trash.Clear();
                trash.AddRange(FindObjectsByType<TrashItem>(FindObjectsSortMode.None));
            }

            int perTrash = health > 0.85f ? 1 : health > 0.6f ? 2 : 3;
            Vector3 pp = player.transform.position;
            float time = Time.time;
            int count = 0;
            float nearest = float.MaxValue;
            Vector3 nearestPos = default;

            for (int i = 0; i < trash.Count && count < buffer.Length - perTrash; i++)
            {
                TrashItem t = trash[i];
                if (t == null || !t.gameObject.activeInHierarchy) continue;

                Vector3 tp = t.transform.position;
                float d = Vector3.Distance(tp, pp);
                if (d > activeRadius) continue;
                if (d < nearest) { nearest = d; nearestPos = tp; }

                int id = t.GetHashCode(); // GetInstanceID() obsoleto en Unity 6.x
                for (int f = 0; f < perTrash; f++)
                {
                    float ph = Mathf.Abs(Mathf.Sin(id * 12.9898f + f * 78.233f)) * 6.283f;
                    float a = time * (2.6f + f * 0.9f) * (f % 2 == 0 ? 1f : -1f) + ph;
                    float rad = 0.22f + 0.22f * Mathf.Abs(Mathf.Sin(time * 1.3f + ph * 3f));
                    float h = 0.35f + 0.25f * Mathf.Sin(time * 2.7f + ph * 5f) + 0.1f * f;
                    buffer[count].position = tp + new Vector3(Mathf.Cos(a) * rad, h, Mathf.Sin(a) * rad);
                    buffer[count].startSize = 0.05f;
                    buffer[count].startColor = new Color32(25, 22, 20, 255);
                    buffer[count].startLifetime = 1f;
                    buffer[count].remainingLifetime = 1f;
                    buffer[count].velocity = Vector3.zero;
                    count++;
                }
            }
            flies.SetParticles(buffer, count);

            if (nearest < buzzRadius)
            {
                buzz.transform.position = nearestPos + Vector3.up * 0.4f;
                buzz.volume = Mathf.Lerp(buzz.volume, buzzVolume * (1f - nearest / buzzRadius), 8f * Time.deltaTime);
            }
            else
            {
                buzz.volume = Mathf.Lerp(buzz.volume, 0f, 6f * Time.deltaTime);
            }
        }

        private static Texture2D MakeDot()
        {
            const int n = 16;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((1f - Mathf.Sqrt(dx * dx + dy * dy)) * 3f)));
                }
            t.Apply();
            return t;
        }

        /// <summary>Zumbido en bucle: tono grave con vibrato rápido y modulación irregular.</summary>
        private static AudioClip MakeBuzz()
        {
            const int rate = 22050;
            const int len = rate; // 1 s, múltiplos exactos de ciclo para que el bucle no haga clic
            var data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)rate;
                float wobble = 1f + 0.35f * Mathf.Sin(2f * Mathf.PI * 7f * t);
                float s = Mathf.Sin(2f * Mathf.PI * 180f * t * wobble * 0.5f + Mathf.Sin(2f * Mathf.PI * 9f * t) * 2f)
                          + 0.5f * Mathf.Sin(2f * Mathf.PI * 360f * t)
                          + 0.25f * Mathf.Sin(2f * Mathf.PI * 540f * t);
                float am = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 11f * t) * Mathf.Sin(2f * Mathf.PI * 3f * t);
                data[i] = s * am * 0.3f;
            }
            var clip = AudioClip.Create("FlyBuzz", len, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
