using EcoGenesis.Core;
using EcoGenesis.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EcoGenesis.Environment
{
    /// <summary>
    /// Haces de luz solar (god rays) que caen entre los árboles siguiendo la dirección real del sol.
    /// Aparecen cuando el aire se limpia (con el parque contaminado no se ven) y respiran lentamente.
    /// Cada haz es una tira aditiva que siempre se orienta hacia la cámara sobre el eje del sol.
    /// </summary>
    public class SunShafts : MonoBehaviour
    {
        [SerializeField, Range(3, 14)] private int shaftCount = 9;
        [SerializeField] private float shaftLength = 40f;
        [SerializeField, Range(0f, 0.5f)] private float maxIntensity = 0.2f;

        private sealed class Shaft
        {
            public Transform t;
            public Material mat;
            public float seed;
            public float width;
        }

        private Shaft[] shafts;
        private Light sun;
        private Transform cam;
        private PlayerController player;
        private float health;
        private float smooth;
        private Color tint = new Color(1f, 0.92f, 0.72f, 1f);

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
            if (FindAnyObjectByType<SunShafts>() != null) return;
            new GameObject("SunShafts").AddComponent<SunShafts>();
        }

        private void OnEnable() => GameEvents.HealthChanged += OnHealthChanged;
        private void OnDisable() => GameEvents.HealthChanged -= OnHealthChanged;
        private void OnHealthChanged(float h) => health = h;

        private void Start()
        {
            Texture2D tex = MakeShaftTexture();
            Mesh quad = MakeQuad();
            Shader sh = Shader.Find("Legacy Shaders/Particles/Additive") ?? Shader.Find("Sprites/Default");

            shafts = new Shaft[shaftCount];
            for (int i = 0; i < shaftCount; i++)
            {
                var go = new GameObject("Shaft" + i);
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = quad;
                var mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                var mat = new Material(sh) { mainTexture = tex };
                mr.sharedMaterial = mat;
                shafts[i] = new Shaft { t = go.transform, mat = mat, seed = Random.value * 20f, width = Random.Range(2.5f, 6.5f) };
                go.SetActive(false);
            }
        }

        private void LateUpdate()
        {
            if (shafts == null) return;
            if (cam == null && Camera.main != null) cam = Camera.main.transform;
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (sun == null) sun = FindSun();
            if (cam == null || player == null || sun == null) return;

            // Eje del sol: la luz viaja hacia 'down'; el haz va del suelo hacia 'up' (hacia el sol).
            Vector3 down = sun.transform.forward;
            bool sunUsable = down.y < -0.25f && sun.intensity > 0.2f;
            float target = sunUsable ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.9f, health)) : 0f;
            smooth = Mathf.MoveTowards(smooth, target, Time.deltaTime * 0.4f);
            Vector3 up = -down;
            Vector3 pp = player.transform.position;

            foreach (Shaft s in shafts)
            {
                bool visible = smooth > 0.01f;
                if (s.t.gameObject.activeSelf != visible) s.t.gameObject.SetActive(visible);
                if (!visible) continue;

                // Reubica el haz si quedó muy lejos del jugador (o es la primera vez).
                if (s.t.localScale.y < 1f || Vector2.Distance(new Vector2(s.t.position.x, s.t.position.z), new Vector2(pp.x, pp.z)) > 60f)
                {
                    Vector2 ring = Random.insideUnitCircle.normalized * Random.Range(14f, 48f);
                    s.t.position = new Vector3(pp.x + ring.x, pp.y, pp.z + ring.y);
                    s.t.localScale = new Vector3(s.width, shaftLength, 1f);
                    s.seed = Random.value * 20f;
                }

                // Base fija en el suelo; el centro queda a media altura hacia el sol.
                Vector3 ground = new Vector3(s.t.position.x, pp.y, s.t.position.z);
                Vector3 center = ground + up * (shaftLength * 0.5f);
                Vector3 toCam = cam.position - center;
                toCam -= up * Vector3.Dot(toCam, up);
                if (toCam.sqrMagnitude < 0.01f) continue;

                s.t.SetPositionAndRotation(center, Quaternion.LookRotation(toCam.normalized, up));

                float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 0.35f + s.seed) * Mathf.Sin(Time.time * 0.13f + s.seed * 2f);
                float a = maxIntensity * smooth * Mathf.Clamp01(pulse);
                Color c = new Color(tint.r * a, tint.g * a, tint.b * a, a);
                if (s.mat.HasProperty("_TintColor")) s.mat.SetColor("_TintColor", c);
                else s.mat.color = c;
            }
        }

        private static Light FindSun()
        {
            if (RenderSettings.sun != null) return RenderSettings.sun;
            foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) return l;
            return null;
        }

        private static Mesh MakeQuad()
        {
            var m = new Mesh { name = "ShaftQuad" };
            m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            m.triangles = new[] { 0, 2, 1, 2, 3, 1, 0, 1, 2, 2, 1, 3 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Texture2D MakeShaftTexture()
        {
            const int w = 64, h = 128;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = Mathf.Abs((x + 0.5f) / w * 2f - 1f);
                    float across = Mathf.Pow(Mathf.SmoothStep(0f, 1f, 1f - u), 1.6f);
                    float v = (y + 0.5f) / h; // 0 = suelo, 1 = cielo
                    float along = Mathf.Pow(Mathf.Sin(v * Mathf.PI), 0.9f) * Mathf.Lerp(1f, 0.55f, v);
                    float a = across * along;
                    t.SetPixel(x, y, new Color(a, a, a, a));
                }
            t.Apply();
            return t;
        }
    }
}
