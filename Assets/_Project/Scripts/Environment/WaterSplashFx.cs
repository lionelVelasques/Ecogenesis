using System.Collections.Generic;
using EcoGenesis.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EcoGenesis.Environment
{
    /// <summary>
    /// El agua reacciona al jugador: al entrar salpica gotas y suena un chapoteo, y al caminar dentro
    /// deja ondas circulares que se expanden. Detecta cualquier objeto llamado "Water" / "Water_*"
    /// (estanque del parque, río del nivel 2, etc.). Se crea sola en cada escena.
    /// </summary>
    public class WaterSplashFx : MonoBehaviour
    {
        private sealed class WaterZone
        {
            public Renderer renderer;
            public MeshFilter filter;
        }

        private readonly List<WaterZone> zones = new List<WaterZone>();
        private PlayerController player;
        private ParticleSystem ripples, drops;
        private AudioSource audioSource;
        private AudioClip[] splashClips;
        private bool wasInWater;
        private float stepTimer;
        private Vector3 lastPos;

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
            if (FindAnyObjectByType<WaterSplashFx>() != null) return;
            new GameObject("WaterSplashFx").AddComponent<WaterSplashFx>();
        }

        private void Start()
        {
            foreach (MeshRenderer mr in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                string n = mr.gameObject.name;
                if (n != "Water" && !n.StartsWith("Water_")) continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                zones.Add(new WaterZone { renderer = mr, filter = mf });
            }

            ripples = BuildSystem("Ripples", MakeRingTexture(), true);
            drops = BuildSystem("Drops", MakeSoftTexture(), false);

            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0.7f;
            audioSource.volume = 0.5f;
            splashClips = new[] { MakeSplash(1, 0.32f), MakeSplash(2, 0.26f), MakeSplash(3, 0.4f) };
        }

        private void Update()
        {
            if (zones.Count == 0) return;
            if (player == null)
            {
                player = FindAnyObjectByType<PlayerController>();
                if (player == null) return;
                lastPos = player.transform.position;
            }

            Vector3 p = player.transform.position;
            bool inWater = IsInWater(p, out float surfaceY);

            if (inWater && !wasInWater) Splash(p, surfaceY, 14, 2, 1f);
            wasInWater = inWater;

            if (inWater)
            {
                float moved = (p - lastPos).magnitude / Mathf.Max(Time.deltaTime, 0.0001f);
                stepTimer -= Time.deltaTime;
                if (moved > 0.4f && stepTimer <= 0f)
                {
                    stepTimer = Mathf.Lerp(0.45f, 0.22f, Mathf.Clamp01(player.Speed01));
                    Splash(p, surfaceY, 4, 1, 0.55f);
                }
            }
            lastPos = p;
        }

        private bool IsInWater(Vector3 p, out float surfaceY)
        {
            surfaceY = 0f;
            for (int i = 0; i < zones.Count; i++)
            {
                WaterZone z = zones[i];
                if (z.renderer == null || z.filter == null || !z.renderer.enabled || !z.renderer.gameObject.activeInHierarchy) continue;

                Vector3 local = z.renderer.transform.InverseTransformPoint(p);
                Bounds lb = z.filter.sharedMesh.bounds;
                if (local.x < lb.min.x || local.x > lb.max.x || local.z < lb.min.z || local.z > lb.max.z) continue;

                float top = z.renderer.bounds.max.y;
                if (p.y > top + 0.3f || p.y < top - 2.5f) continue; // sobre un puente o muy por debajo
                surfaceY = top;
                return true;
            }
            return false;
        }

        private void Splash(Vector3 p, float surfaceY, int dropCount, int ringCount, float strength)
        {
            Vector3 pos = new Vector3(p.x, surfaceY + 0.03f, p.z);

            for (int i = 0; i < ringCount; i++)
            {
                ripples.Emit(new ParticleSystem.EmitParams
                {
                    position = pos + new Vector3(Random.Range(-0.1f, 0.1f), 0f, Random.Range(-0.1f, 0.1f)),
                    velocity = Vector3.zero,
                    startSize = Random.Range(0.5f, 0.8f) * strength,
                    startLifetime = Random.Range(1.0f, 1.4f)
                }, 1);
            }

            for (int i = 0; i < dropCount; i++)
            {
                Vector2 side = Random.insideUnitCircle * 0.9f * strength;
                drops.Emit(new ParticleSystem.EmitParams
                {
                    position = pos + Vector3.up * 0.05f,
                    velocity = new Vector3(side.x, Random.Range(1.6f, 3.2f) * strength, side.y),
                    startSize = Random.Range(0.05f, 0.11f)
                }, 1);
            }

            audioSource.transform.position = pos;
            audioSource.pitch = Random.Range(0.9f, 1.15f);
            audioSource.PlayOneShot(splashClips[Random.Range(0, splashClips.Length)], strength);
        }

        // ------------------------------------------------------------------ CONSTRUCCIÓN

        private ParticleSystem BuildSystem(string name, Texture2D tex, bool flat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 200;
            main.startSpeed = 0f;
            main.startLifetime = flat ? 1.2f : 0.7f;
            main.gravityModifier = flat ? 0f : 2.2f;
            main.startColor = flat ? new Color(1f, 1f, 1f, 0.7f) : new Color(0.85f, 0.95f, 1f, 0.9f);

            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;

            var colorOverLife = ps.colorOverLifetime;
            colorOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(flat ? 0.8f : 1f, 0f), new GradientAlphaKey(flat ? 0.4f : 0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            colorOverLife.color = grad;

            if (flat)
            {
                var sol = ps.sizeOverLifetime;
                sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(1f, 3.4f)));
            }

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = flat ? ParticleSystemRenderMode.HorizontalBillboard : ParticleSystemRenderMode.Billboard;
            Shader sh = Shader.Find("Sprites/Default");
            var mat = new Material(sh) { mainTexture = tex };
            r.sharedMaterial = mat;
            return ps;
        }

        private static Texture2D MakeRingTexture()
        {
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float ring = Mathf.Clamp01(1f - Mathf.Abs(d - 0.8f) / 0.14f);
                    float edge = Mathf.Clamp01((1f - d) * 8f);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, ring * ring * edge));
                }
            t.Apply();
            return t;
        }

        private static Texture2D MakeSoftTexture()
        {
            const int n = 32;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy)));
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            t.Apply();
            return t;
        }

        /// <summary>Chapoteo sintético: ruido filtrado con ataque rápido y cola burbujeante.</summary>
        private static AudioClip MakeSplash(int seed, float seconds)
        {
            const int rate = 22050;
            int len = Mathf.RoundToInt(rate * seconds);
            var data = new float[len];
            var rng = new System.Random(seed * 7919);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float cutoff = Mathf.Lerp(0.55f, 0.08f, t);
                lp += (noise - lp) * cutoff;
                float env = Mathf.Pow(1f - t, 2.2f) * Mathf.Clamp01(t * 80f);
                float bubble = Mathf.Sin(i * (0.045f + 0.02f * seed) * (1f + t * 2f)) * 0.25f * Mathf.Clamp01(t * 3f) * (1f - t);
                data[i] = (lp * 0.9f + bubble) * env * 0.8f;
            }
            var clip = AudioClip.Create("Splash" + seed, len, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
