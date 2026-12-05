using System.Collections.Generic;
using EcoGenesis.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EcoGenesis.Environment
{
    /// <summary>
    /// El río no se puede caminar: ni el jugador ni los NPC. Solo se cruza por el puente.
    /// - Jugador: crea muros invisibles (8 m de alto, no se saltan) sobre el agua, dejando libre el tramo del puente.
    /// - NPC: si alguno queda dentro del agua (fuera del puente) se le saca a la orilla más cercana.
    /// Detecta el río por nombre ("River" / "Water*" de gran tamaño) y el puente por "Deck",
    /// así que funciona en cualquier nivel con río, sin tocar escenas.
    /// </summary>
    public class RiverBarrier : MonoBehaviour
    {
        [SerializeField] private float minRiverSize = 12f;   // ignora estanques y fuentes
        [SerializeField] private float bridgeMargin = 0.35f; // holgura alrededor del puente
        [SerializeField] private float wallHeight = 8f;

        private sealed class River
        {
            public Transform t;
            public Bounds local;      // límites del agua en el espacio local del río
            public bool longIsX;
            public List<Vector2> gaps = new List<Vector2>(); // intervalos libres (puentes) en el eje largo
            public List<float> gapTop = new List<float>();    // altura de la superficie de cada puente
        }

        private readonly List<River> rivers = new List<River>();
        private readonly List<Transform> npcs = new List<Transform>();
        private float refreshTimer;
        private static RiverBarrier instance;

        /// <summary>true si el punto está dentro del agua y NO sobre un puente.</summary>
        public static bool IsWater(Vector3 world)
        {
            if (instance == null) return false;
            foreach (River r in instance.rivers)
                if (r.t != null && InsideWater(r, world, out _)) return true;
            return false;
        }

        /// <summary>Altura a la que debe pisar un NPC en ese punto: sobre el puente su superficie; fuera, el suelo (0).</summary>
        public static float GroundY(Vector3 world)
        {
            if (instance == null) return 0f;
            foreach (River r in instance.rivers)
            {
                if (r.t == null) continue;
                if (InsideRect(r, world, out float along))
                    for (int i = 0; i < r.gaps.Count; i++)
                        if (along >= r.gaps[i].x && along <= r.gaps[i].y) return r.gapTop[i];
            }
            return 0f;
        }

        private static bool InsideRect(River r, Vector3 world, out float along)
        {
            Vector3 lp = r.t.InverseTransformPoint(world);
            Bounds b = r.local;
            along = r.longIsX ? lp.x : lp.z;
            return lp.x >= b.min.x && lp.x <= b.max.x && lp.z >= b.min.z && lp.z <= b.max.z;
        }

        private static bool InsideWater(River r, Vector3 world, out float along)
        {
            if (!InsideRect(r, world, out along)) return false;
            foreach (Vector2 g in r.gaps)
                if (along >= g.x && along <= g.y) return false;
            return true;
        }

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
            if (FindAnyObjectByType<RiverBarrier>() != null) return;
            new GameObject("RiverBarrier").AddComponent<RiverBarrier>();
        }

        private void Awake() => instance = this;
        private void OnDestroy() { if (instance == this) instance = null; }

        private void Start()
        {
            var decks = new List<MeshRenderer>();
            var waters = new List<MeshRenderer>();
            foreach (MeshRenderer mr in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                string n = mr.gameObject.name;
                if (n == "Deck") decks.Add(mr);
                else if (n == "River" || n.StartsWith("Water")) waters.Add(mr);
            }

            foreach (MeshRenderer w in waters)
            {
                var mf = w.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                Bounds lb = mf.sharedMesh.bounds;
                Vector3 worldSize = w.bounds.size;
                if (Mathf.Max(worldSize.x, worldSize.z) < minRiverSize) continue;

                var river = new River { t = w.transform, local = lb, longIsX = lb.size.x >= lb.size.z };
                foreach (MeshRenderer d in decks)
                {
                    if (!d.bounds.Intersects(w.bounds)) continue;
                    float lo = float.MaxValue, hi = float.MinValue;
                    Bounds db = d.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 corner = new Vector3(
                            (i & 1) == 0 ? db.min.x : db.max.x,
                            (i & 2) == 0 ? db.min.y : db.max.y,
                            (i & 4) == 0 ? db.min.z : db.max.z);
                        Vector3 lp = w.transform.InverseTransformPoint(corner);
                        float v = river.longIsX ? lp.x : lp.z;
                        lo = Mathf.Min(lo, v); hi = Mathf.Max(hi, v);
                    }
                    river.gaps.Add(new Vector2(lo - bridgeMargin, hi + bridgeMargin));
                    river.gapTop.Add(db.max.y);
                }
                // Ordena los puentes de izquierda a derecha (manteniendo su altura).
                var order = new List<int>();
                for (int i = 0; i < river.gaps.Count; i++) order.Add(i);
                order.Sort((a, b) => river.gaps[a].x.CompareTo(river.gaps[b].x));
                var sg = new List<Vector2>(); var st = new List<float>();
                foreach (int i in order) { sg.Add(river.gaps[i]); st.Add(river.gapTop[i]); }
                river.gaps = sg; river.gapTop = st;
                rivers.Add(river);
                BuildWalls(river);
            }
        }

        // ------------------------------------------------------------------ JUGADOR: muros invisibles

        private void BuildWalls(River r)
        {
            var root = new GameObject("RiverWalls").transform;
            root.SetParent(r.t, false);

            float min = r.longIsX ? r.local.min.x : r.local.min.z;
            float max = r.longIsX ? r.local.max.x : r.local.max.z;
            float cross = r.longIsX ? r.local.size.z : r.local.size.x;
            float crossCenter = r.longIsX ? r.local.center.z : r.local.center.x;
            float cursor = min;

            foreach (Vector2 gap in r.gaps)
            {
                if (gap.x > cursor) AddWall(root, r, cursor, Mathf.Min(gap.x, max), cross, crossCenter);
                cursor = Mathf.Max(cursor, gap.y);
            }
            if (cursor < max) AddWall(root, r, cursor, max, cross, crossCenter);
        }

        private void AddWall(Transform parent, River r, float from, float to, float cross, float crossCenter)
        {
            float len = to - from;
            if (len < 0.1f) return;
            var go = new GameObject("Wall");
            go.transform.SetParent(parent, false);
            var box = go.AddComponent<BoxCollider>();
            float mid = (from + to) * 0.5f;
            float y = r.local.center.y + wallHeight * 0.5f - 0.5f;
            if (r.longIsX)
            {
                box.center = new Vector3(mid, y, crossCenter);
                box.size = new Vector3(len, wallHeight, cross);
            }
            else
            {
                box.center = new Vector3(crossCenter, y, mid);
                box.size = new Vector3(cross, wallHeight, len);
            }
        }

        // ------------------------------------------------------------------ NPC: sacarlos del agua

        private void LateUpdate()
        {
            if (rivers.Count == 0) return;

            refreshTimer -= Time.deltaTime;
            if (refreshTimer <= 0f)
            {
                refreshTimer = 2f;
                npcs.Clear();
                GameObject lifeRoot = GameObject.Find("ParkLifeRoot");
                if (lifeRoot != null)
                {
                    foreach (Transform child in lifeRoot.GetComponentsInChildren<Transform>())
                    {
                        if (child != lifeRoot.transform) npcs.Add(child);
                    }
                }
            }

            for (int i = 0; i < npcs.Count; i++)
            {
                Transform n = npcs[i];
                if (n == null || !n.gameObject.activeInHierarchy) continue;
                foreach (River r in rivers) PushOut(n, r);
            }
        }

        private static void PushOut(Transform n, River r)
        {
            Vector3 lp = r.t.InverseTransformPoint(n.position);
            Bounds b = r.local;
            if (lp.x < b.min.x || lp.x > b.max.x || lp.z < b.min.z || lp.z > b.max.z) return;

            float along = r.longIsX ? lp.x : lp.z;
            foreach (Vector2 g in r.gaps)
                if (along >= g.x && along <= g.y) return; // está en el puente

            // Orilla más cercana en el eje corto.
            if (r.longIsX) lp.z = lp.z < b.center.z ? b.min.z - 0.15f : b.max.z + 0.15f;
            else lp.x = lp.x < b.center.x ? b.min.x - 0.15f : b.max.x + 0.15f;

            Vector3 world = r.t.TransformPoint(lp);
            n.position = new Vector3(world.x, n.position.y, world.z);
        }
    }
}