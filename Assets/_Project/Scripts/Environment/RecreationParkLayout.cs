using System;
using System.Collections.Generic;
using EcoGenesis.Core;
using EcoGenesis.Data;
using EcoGenesis.Interaction;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace EcoGenesis.Environment
{
    // Distribuci?n del parque recreativo recuperada del dise?o original de los cuatro escenarios.
    public class RecreationParkLayout : MonoBehaviour
    {
        private readonly List<Mesh> ownedMeshes = new List<Mesh>();
        private readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();
        private readonly List<Transform> swingPivots = new List<Transform>();
        private Transform scenicRoot => transform;

        private void Awake()
        {
            var park = GameObject.Find("Park");
            if (park == null) return;
            PrepareLevel4SceneLayout(park.transform);
            ClearLevel4Zones(park.transform);
            BuildLevel4Walkways(park.transform.Find("Trees"));
            BuildLevel4Playground();
            BuildLevel4Pools();
            BuildLevel4RelaxGarden();
            BuildLevel4SportsCourt();
        }

        private void Update()
        {
            for (int i = 0; i < swingPivots.Count; i++)
                swingPivots[i].localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 2f + i) * 12f, 0f, 0f);
        }

        private void OnDestroy()
        {
            foreach (Mesh mesh in ownedMeshes) Destroy(mesh);
            foreach (Material material in materials.Values) Destroy(material);
        }

        private Material LitColor(Color color, float smoothness)
        {
            if (materials.TryGetValue(color, out var cached)) return cached;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
            material.SetFloat("_Smoothness", smoothness);
            materials.Add(color, material);
            return material;
        }

        private void SpawnCanvaBench(Transform park, Vector3 pos, float yaw, string objName)
        {
            var bench = new GameObject(objName);
            bench.transform.SetParent(park, false);
            bench.transform.position = pos;
            bench.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            RestorationProp rp = bench.AddComponent<RestorationProp>();
            rp.Configure(0.08f, 0.55f, 1f, 1f);

            Color deadWood = UiKit.Hex("#7D786C");
            Color cleanWood = UiKit.Hex("#9B6E43");
            Mesh seatMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(1.55f, 0.10f, 0.52f), true), "CanvaBenchSeat");
            Mesh backMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(1.55f, 0.48f, 0.08f), true), "CanvaBenchBack");
            Mesh legMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.10f, 0.45f, 0.45f), true), "CanvaBenchLeg");

            MeshRenderer seatMr = AddMeshPart(bench.transform, "Seat", seatMesh, deadWood, new Vector3(0f, 0.44f, 0f), Quaternion.identity, Vector3.one, false);
            MeshRenderer backMr = AddMeshPart(bench.transform, "Back", backMesh, deadWood, new Vector3(0f, 0.54f, -0.23f), Quaternion.identity, Vector3.one, false);
            rp.AddPart(seatMr, deadWood, cleanWood);
            rp.AddPart(backMr, deadWood, cleanWood);
            rp.SetDamagedDetail(backMr.transform, new Vector3(24f, 0f, 9f));

            Material ironMat = LitColor(UiKit.Hex("#4B5154"), 0.25f);
            AddMeshPart(bench.transform, "LegL", legMesh, ironMat, new Vector3(-0.62f, 0f, 0f), Quaternion.identity, Vector3.one, false);
            AddMeshPart(bench.transform, "LegR", legMesh, ironMat, new Vector3(0.62f, 0f, 0f), Quaternion.identity, Vector3.one, false);

            var col = bench.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.45f, 0f);
            col.size = new Vector3(1.55f, 0.90f, 0.56f);

        }

        private void PrepareLevel4SceneLayout(Transform park)
        {
            string[] disableParkGroups = { "Fountain", "PondDecor", "Paths", "Benches", "Lamps" };
            for (int i = 0; i < disableParkGroups.Length; i++)
            {
                Transform child = park.Find(disableParkGroups[i]);
                if (child != null) child.gameObject.SetActive(false);
            }

            GameObject pond = FindRootObject("Pond");
            if (pond != null) pond.SetActive(false);

            GameObject world = FindRootObject("World");
            if (world != null)
            {
                Transform details = world.transform.Find("Details");
                if (details != null) details.gameObject.SetActive(false);
            }

            GameObject elena = GameObject.Find("NPC_Elena");
            if (elena != null)
            {
                elena.transform.position = new Vector3(-4.6f, 1.0f, -2.5f);
                elena.transform.rotation = Quaternion.Euler(0f, 40f, 0f);
            }

            GameObject mateo = GameObject.Find("NPC_Mateo");
            if (mateo != null)
            {
                mateo.transform.position = new Vector3(4.6f, 1.0f, -2.5f);
                mateo.transform.rotation = Quaternion.Euler(0f, 320f, 0f);
            }

            // Reubicar los 5 tachos principales en arco limpio en el borde norte de la rotonda central
            GameObject binsGo = FindRootObject("Bins");
            if (binsGo != null)
            {
                WasteType[] order = { WasteType.Plastic, WasteType.Organic, WasteType.Paper, WasteType.Glass, WasteType.Hazardous };
                Vector3[] arcPos =
                {
                    new Vector3(-5.0f, 0f, 5.2f),
                    new Vector3(-2.5f, 0f, 5.6f),
                    new Vector3(0.0f, 0f, 5.8f),
                    new Vector3(2.5f, 0f, 5.6f),
                    new Vector3(5.0f, 0f, 5.2f)
                };
                BinController[] sceneBins = binsGo.GetComponentsInChildren<BinController>(false);
                for (int i = 0; i < sceneBins.Length; i++)
                {
                    if (sceneBins[i] == null) continue;
                    int idx = Array.IndexOf(order, sceneBins[i].AcceptedType);
                    if (idx < 0) continue;
                    Vector3 p = arcPos[idx];
                    sceneBins[i].transform.position = new Vector3(p.x, sceneBins[i].transform.position.y, p.z);
                    sceneBins[i].transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                }
            }

            RepositionTrash();
        }

        private void RepositionTrash()
        {
            TrashItem[] existing = FindObjectsByType<TrashItem>();
            if (existing == null || existing.Length == 0) return;

            Array.Sort(existing, (a, b) => string.CompareOrdinal(a.name, b.name));
            Vector3[] l4Spots =
            {
                // Pasillo circular central (6)
                new Vector3(11.8f, 0.08f, 0.0f), new Vector3(-11.8f, 0.08f, 0.0f),
                new Vector3(0.0f, 0.08f, 11.8f), new Vector3(0.0f, 0.08f, -11.8f),
                new Vector3(8.4f, 0.08f, -8.4f), new Vector3(-8.4f, 0.08f, 8.4f),
                // Zona Juegos Infantiles NO (6)
                new Vector3(-23.0f, 0.07f, 21.8f), new Vector3(-17.5f, 0.07f, 22.0f),
                new Vector3(-28.8f, 0.07f, 22.8f), new Vector3(-22.8f, 0.04f, 17.5f),
                new Vector3(-20.2f, 0.04f, 31.2f), new Vector3(-25.5f, 0.04f, 31.4f),
                // Zona Piscinas NE (6 - alrededor del borde y tumbonas, nunca dentro del agua)
                new Vector3(14.0f, 0.08f, 18.5f), new Vector3(18.5f, 0.08f, 18.0f),
                new Vector3(23.5f, 0.08f, 17.6f), new Vector3(29.8f, 0.08f, 18.0f),
                new Vector3(31.8f, 0.08f, 28.5f), new Vector3(15.2f, 0.08f, 31.4f),
                // Jardín Circular SO (6)
                new Vector3(-23.0f, 0.07f, -15.5f), new Vector3(-15.5f, 0.07f, -23.0f),
                new Vector3(-30.5f, 0.07f, -23.0f), new Vector3(-23.0f, 0.07f, -30.5f),
                new Vector3(-17.8f, 0.07f, -17.8f), new Vector3(-28.2f, 0.07f, -28.2f),
                // Cancha Deportiva SE (6)
                new Vector3(16.0f, 0.09f, -20.5f), new Vector3(20.2f, 0.09f, -28.0f),
                new Vector3(23.0f, 0.09f, -19.2f), new Vector3(26.8f, 0.09f, -28.4f),
                new Vector3(30.0f, 0.09f, -20.6f), new Vector3(16.2f, 0.09f, -27.6f)
            };

            for (int i = 0; i < existing.Length; i++)
            {
                TrashItem item = existing[i];
                if (item == null) continue;

                Vector3 p = i < l4Spots.Length
                    ? l4Spots[i]
                    : new Vector3(Mathf.Cos(i * 1.1f) * 14f, 0.04f, Mathf.Sin(i * 1.1f) * 14f);

                item.transform.position = p;
            }
        }

        private static bool IsInsideLevel4LandmarkZone(float x, float z, float margin)
        {
            float rCentral = Mathf.Sqrt(x * x + z * z);
            if (rCentral < 14.5f + margin) return true; // rotonda y anillo circular
            if (Mathf.Abs(x) < 2.2f + margin || (x < -11f && Mathf.Abs(z) < 2.2f + margin)) return true; // caminos principales
            if (x > 6f - margin && x < 17f + margin && z > 6f - margin && z < 17f + margin && Mathf.Abs(x - z) < 2.5f + margin) return true; // sendero piscina
            if (Mathf.Abs(x - (-23f)) < 9.5f + margin && Mathf.Abs(z - 26f) < 6.0f + margin) return true; // juegos NO
            if (Mathf.Abs(x - (-27f)) < 2.8f + margin && Mathf.Abs(z - 16.5f) < 2.8f + margin) return true; // arenero NO
            if (Mathf.Abs(x - 23f) < 10.6f + margin && Mathf.Abs(z - 24.5f) < 8.0f + margin) return true; // piscinas NE
            if (Vector2.Distance(new Vector2(x, z), new Vector2(-23f, -23f)) < 8.2f + margin) return true; // jardín circular SO
            if (Mathf.Abs(x - 23f) < 11.8f + margin && Mathf.Abs(z - (-24f)) < 8.2f + margin) return true; // cancha SE
            return false;
        }

        private void ClearLevel4Zones(Transform park)
        {
            string[] groupNames = { "Trees", "Bushes", "Rocks", "Flowers", "Grass" };
            for (int g = 0; g < groupNames.Length; g++)
            {
                Transform group = park.Find(groupNames[g]);
                if (group == null) continue;
                for (int i = 0; i < group.childCount; i++)
                {
                    Transform child = group.GetChild(i);
                    if (child == null || !child.gameObject.activeSelf) continue;
                    Vector3 p = child.position;
                    if (IsInsideLevel4LandmarkZone(p.x, p.z, 1.0f))
                    {
                        child.gameObject.SetActive(false);
                    }
                }
            }
        }

        private void BuildLevel4Walkways(Transform trees)
        {
            var walkRoot = new GameObject("Level4WalkwaysAndIslands");
            walkRoot.transform.SetParent(scenicRoot, false);
            RestorationProp rp = walkRoot.AddComponent<RestorationProp>();
            rp.Configure(0.05f, 0.65f, 1f, 1f);

            Color deadStone = UiKit.Hex("#84888A");
            Color cleanStone = UiKit.Hex("#D9CEB4");
            Color deadLawn = UiKit.Hex("#747A6C");
            Color cleanLawn = UiKit.Hex("#56995C");

            // Rotonda central
            Mesh plazaDisc = TrackMesh(LowPolyMeshes.FrustumTris(6.6f, 6.6f, 0.06f, 24), "L4CenterPlaza");
            rp.AddPart(AddMeshPart(walkRoot.transform, "CenterPlaza", plazaDisc, deadStone, Vector3.zero, Quaternion.identity, Vector3.one, false), deadStone, cleanStone);

            // Anillo circular caminable (radio 11.8 m, 24 tramos)
            Mesh ringSlab = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(3.4f, 0.055f, 3.2f), true), "L4RingSlab");
            for (int i = 0; i < 24; i++)
            {
                float deg = i * 15f;
                float rad = deg * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Sin(rad) * 11.8f, 0f, Mathf.Cos(rad) * 11.8f);
                rp.AddPart(AddMeshPart(walkRoot.transform, "Ring_" + i, ringSlab, deadStone, pos, Quaternion.Euler(0f, deg, 0f), Vector3.one, false), deadStone, cleanStone);
            }

            // Caminos radiales Norte, Sur, Oeste y Diagonal NE a Piscinas
            Mesh nsPath = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(3.2f, 0.055f, 25f), true), "L4NSPath");
            Mesh wPath = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(25f, 0.055f, 3.2f), true), "L4WPath");
            Mesh nePath = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(2.8f, 0.055f, 11.0f), true), "L4NEPath");
            Mesh bridgePath = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(2.6f, 0.055f, 4.8f), true), "L4CenterLink");
            rp.AddPart(AddMeshPart(walkRoot.transform, "PathNorth", nsPath, deadStone, new Vector3(0f, 0f, 24.5f), Quaternion.identity, Vector3.one, false), deadStone, cleanStone);
            rp.AddPart(AddMeshPart(walkRoot.transform, "PathSouth", nsPath, deadStone, new Vector3(0f, 0f, -24.5f), Quaternion.identity, Vector3.one, false), deadStone, cleanStone);
            rp.AddPart(AddMeshPart(walkRoot.transform, "PathWest", wPath, deadStone, new Vector3(-24.5f, 0f, 0f), Quaternion.identity, Vector3.one, false), deadStone, cleanStone);
            rp.AddPart(AddMeshPart(walkRoot.transform, "PathPool", nePath, deadStone, new Vector3(11.8f, 0f, 11.8f), Quaternion.Euler(0f, 45f, 0f), Vector3.one, false), deadStone, cleanStone);
            rp.AddPart(AddMeshPart(walkRoot.transform, "CenterToRingN", bridgePath, deadStone, new Vector3(0f, 0f, 8.6f), Quaternion.identity, Vector3.one, false), deadStone, cleanStone);
            rp.AddPart(AddMeshPart(walkRoot.transform, "CenterToRingS", bridgePath, deadStone, new Vector3(0f, 0f, -8.6f), Quaternion.identity, Vector3.one, false), deadStone, cleanStone);
            rp.AddPart(AddMeshPart(walkRoot.transform, "CenterToRingW", bridgePath, deadStone, new Vector3(-8.6f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f), Vector3.one, false), deadStone, cleanStone);
            rp.AddPart(AddMeshPart(walkRoot.transform, "CenterToRingE", bridgePath, deadStone, new Vector3(8.6f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f), Vector3.one, false), deadStone, cleanStone);

            // 4 islas verdes interiores entre la rotonda y el anillo
            Mesh islandMesh = TrackMesh(LowPolyMeshes.FrustumTris(2.6f, 2.6f, 0.08f, 10), "L4IslandBed");
            Vector3[] islands =
            {
                new Vector3(5.8f, 0f, 5.8f),
                new Vector3(-5.8f, 0f, 5.8f),
                new Vector3(-5.8f, 0f, -5.8f),
                new Vector3(5.8f, 0f, -5.8f)
            };
            for (int i = 0; i < islands.Length; i++)
            {
                rp.AddPart(AddMeshPart(walkRoot.transform, "Island_" + i, islandMesh, deadLawn, islands[i], Quaternion.identity, Vector3.one, false), deadLawn, cleanLawn);
                if (trees == null) continue;
                foreach (Transform tree in trees)
                {
                    if (tree.gameObject.activeSelf) continue;
                    tree.position = islands[i];
                    tree.gameObject.SetActive(true);
                    break;
                }
            }

        }

        private void BuildLevel4Playground()
        {
            var area = new GameObject("L4ChildrenPlayground");
            area.transform.SetParent(scenicRoot, false);
            area.transform.position = new Vector3(-23f, 0f, 26f);

            RestorationProp rp = area.AddComponent<RestorationProp>();
            rp.Configure(0.05f, 0.65f, 1f, 1f);

            Color deadBg = UiKit.Hex("#7D7A72");
            Color deadDark = UiKit.Hex("#5F5E5B");
            Color sandColor = UiKit.Hex("#E8D19A");
            Color woodColor = UiKit.Hex("#9B6E43");
            Color tealColor = UiKit.Hex("#2E9BA8");
            Color yellowColor = UiKit.Hex("#F4C430");
            Color coralColor = UiKit.Hex("#E65A4C");

            Mesh padMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(18.0f, 0.05f, 11.2f), true), "L4PlayPad");
            rp.AddPart(AddMeshPart(area.transform, "PlayPad", padMesh, deadBg, Vector3.zero, Quaternion.identity, Vector3.one, false), deadBg, sandColor);

            Mesh postMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.16f, 1.75f, 0.16f), true), "L4TowerPost");
            Mesh platMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(1.6f, 0.14f, 1.6f), true), "L4TowerPlat");
            Mesh roofMesh = TrackMesh(LowPolyMeshes.FrustumTris(1.25f, 0f, 0.78f, 4), "L4TowerRoof");
            Mesh bridgeMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(2.6f, 0.14f, 1.15f), true), "L4Bridge");
            Mesh chuteMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.68f, 0.12f, 2.75f), false), "L4SlideChute");

            float[] towerXs = { -4.0f, 0.0f, 4.0f };
            Color[] roofCols = { coralColor, yellowColor, tealColor };
            for (int t = 0; t < towerXs.Length; t++)
            {
                var tower = new GameObject("PlayTower_" + t);
                tower.transform.SetParent(area.transform, false);
                tower.transform.localPosition = new Vector3(towerXs[t], 0f, 0.5f);

                for (int ix = -1; ix <= 1; ix += 2)
                {
                    for (int iz = -1; iz <= 1; iz += 2)
                    {
                        rp.AddPart(AddMeshPart(tower.transform, "Post_" + ix + iz, postMesh, deadDark,
                            new Vector3(ix * 0.65f, 0f, iz * 0.65f), Quaternion.identity, Vector3.one, true), deadDark, woodColor);
                        rp.AddPart(AddMeshPart(tower.transform, "RoofPost_" + ix + iz, postMesh, deadDark,
                            new Vector3(ix * 0.65f, 1.68f, iz * 0.65f), Quaternion.identity, new Vector3(0.75f, 0.62f, 0.75f), true), deadDark, woodColor);
                    }
                }
                rp.AddPart(AddMeshPart(tower.transform, "Deck", platMesh, deadBg, new Vector3(0f, 1.68f, 0f), Quaternion.identity, Vector3.one, true), deadBg, UiKit.Hex("#785230"));
                rp.AddPart(AddMeshPart(tower.transform, "Roof", roofMesh, deadDark, new Vector3(0f, 2.75f, 0f), Quaternion.Euler(0f, 45f, 0f), Vector3.one, true), deadDark, roofCols[t]);

                var col = tower.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, 1.0f, 0f);
                col.size = new Vector3(1.6f, 2.0f, 1.6f);
            }

            // Puentes elevados conectando las 3 torres + 2 toboganes
            rp.AddPart(AddMeshPart(area.transform, "BridgeA", bridgeMesh, deadDark, new Vector3(-2.0f, 1.65f, 0.5f), Quaternion.identity, Vector3.one, true), deadDark, woodColor);
            rp.AddPart(AddMeshPart(area.transform, "BridgeB", bridgeMesh, deadDark, new Vector3(2.0f, 1.65f, 0.5f), Quaternion.identity, Vector3.one, true), deadDark, woodColor);
            rp.AddPart(AddMeshPart(area.transform, "SlideLeft", chuteMesh, deadBg, new Vector3(-5.8f, 0.96f, 0.5f), Quaternion.Euler(34f, 90f, 0f), Vector3.one, true), deadBg, coralColor);
            rp.AddPart(AddMeshPart(area.transform, "SlideFront", chuteMesh, deadBg, new Vector3(0f, 0.96f, -1.35f), Quaternion.Euler(34f, 0f, 0f), Vector3.one, true), deadBg, tealColor);

            // Extensión de columpios animados a la derecha
            Mesh topBarMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(3.2f, 0.16f, 0.16f), true), "L4SwingBar");
            Mesh ropeMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.04f, 1.80f, 0.04f), false), "L4SwingRope");
            Mesh seatMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.60f, 0.08f, 0.28f), false), "L4SwingSeat");
            var swingFrame = new GameObject("L4Swings");
            swingFrame.transform.SetParent(area.transform, false);
            swingFrame.transform.localPosition = new Vector3(6.6f, 0f, 0.5f);
            rp.AddPart(AddMeshPart(swingFrame.transform, "Bar", topBarMesh, deadDark, new Vector3(0f, 2.45f, 0f), Quaternion.identity, Vector3.one, true), deadDark, coralColor);
            rp.AddPart(AddMeshPart(swingFrame.transform, "LegL", postMesh, deadDark, new Vector3(-1.45f, 0f, 0f), Quaternion.identity, new Vector3(1f, 1.45f, 1f), true), deadDark, woodColor);
            rp.AddPart(AddMeshPart(swingFrame.transform, "LegR", postMesh, deadDark, new Vector3(1.45f, 0f, 0f), Quaternion.identity, new Vector3(1f, 1.45f, 1f), true), deadDark, woodColor);
            for (int p = 0; p < 2; p++)
            {
                var pivot = new GameObject("L4SwingPivot_" + p);
                pivot.transform.SetParent(swingFrame.transform, false);
                pivot.transform.localPosition = new Vector3((p == 0 ? -0.7f : 0.7f), 2.48f, 0f);
                rp.AddPart(AddMeshPart(pivot.transform, "RopeL", ropeMesh, deadBg, new Vector3(-0.22f, -0.90f, 0f), Quaternion.identity, Vector3.one, false), deadBg, deadDark);
                rp.AddPart(AddMeshPart(pivot.transform, "RopeR", ropeMesh, deadBg, new Vector3(0.22f, -0.90f, 0f), Quaternion.identity, Vector3.one, false), deadBg, deadDark);
                rp.AddPart(AddMeshPart(pivot.transform, "Seat", seatMesh, deadDark, new Vector3(0f, -1.80f, 0f), Quaternion.identity, Vector3.one, true), deadDark, roofCols[p]);
                swingPivots.Add(pivot.transform);
            }

            // Arenero cuadrado grande separado en (-27, 0, 16.5) según el plano
            var sandbox = new GameObject("L4SquareSandbox");
            sandbox.transform.SetParent(scenicRoot, false);
            sandbox.transform.position = new Vector3(-27f, 0f, 16.5f);
            Mesh sbFrame = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(4.2f, 0.28f, 4.2f), true), "L4SandboxFrame");
            Mesh sbSand = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(3.75f, 0.32f, 3.75f), true), "L4SandboxFill");
            Mesh toyBall = TrackMesh(LowPolyMeshes.IcosphereTris(0.22f, 1, 0.02f, 65), "L4SandToy");
            rp.AddPart(AddMeshPart(sandbox.transform, "Frame", sbFrame, deadDark, Vector3.zero, Quaternion.identity, Vector3.one, false), deadDark, woodColor);
            rp.AddPart(AddMeshPart(sandbox.transform, "Sand", sbSand, deadBg, Vector3.zero, Quaternion.identity, Vector3.one, false), deadBg, UiKit.Hex("#F3DC9E"));
            rp.AddPart(AddMeshPart(sandbox.transform, "BallA", toyBall, deadDark, new Vector3(-0.7f, 0.45f, 0.5f), Quaternion.identity, Vector3.one, false), deadDark, coralColor);
            rp.AddPart(AddMeshPart(sandbox.transform, "BallB", toyBall, deadDark, new Vector3(0.8f, 0.45f, -0.6f), Quaternion.identity, Vector3.one, false), deadDark, tealColor);

        }

        private void BuildLevel4Pools()
        {
            var area = new GameObject("L4RelaxationPools");
            area.transform.SetParent(scenicRoot, false);
            area.transform.position = new Vector3(23f, 0f, 24.5f);

            RestorationProp rp = area.AddComponent<RestorationProp>();
            rp.Configure(0.06f, 0.72f, 1f, 1f);

            Color deadDeck = UiKit.Hex("#838688");
            Color cleanDeck = UiKit.Hex("#E3D9C4");
            Color deadWater = UiKit.Hex("#5B6859");
            Color cleanWater = UiKit.Hex("#32B8E0");
            Color deadTrim = UiKit.Hex("#737678");
            Color whiteTrim = UiKit.Hex("#F5F8FA");
            Color skyUmbrella = UiKit.Hex("#4FAAD9");

            Mesh deckMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(20.0f, 0.055f, 15.0f), true), "L4PoolDeck");
            rp.AddPart(AddMeshPart(area.transform, "Deck", deckMesh, deadDeck, Vector3.zero, Quaternion.identity, Vector3.one, false), deadDeck, cleanDeck);

            // Piscina en forma de riñón / doble lóbulo conectada
            Vector3[] lobeOffsets = { new Vector3(-3.4f, 0.05f, 0.5f), new Vector3(3.2f, 0.05f, -0.7f) };
            float[] lobeRadii = { 4.85f, 4.35f };
            for (int i = 0; i < 2; i++)
            {
                float r = lobeRadii[i];
                Mesh copingMesh = TrackMesh(LowPolyMeshes.FrustumTris(r + 0.50f, r + 0.50f, 0.06f, 20), "L4PoolCoping_" + i);
                Mesh waterMesh = TrackMesh(LowPolyMeshes.FrustumTris(r, r, 0.085f, 20), "L4PoolWater_" + i);
                rp.AddPart(AddMeshPart(area.transform, "Coping_" + i, copingMesh, deadTrim, lobeOffsets[i], Quaternion.identity, Vector3.one, false), deadTrim, whiteTrim);
                rp.AddPart(AddMeshPart(area.transform, "Water_" + i, waterMesh, deadWater, lobeOffsets[i], Quaternion.identity, Vector3.one, false), deadWater, cleanWater);

                // Collider seguro solo dentro del agua profunda para no atravesar el fondo
                var basinGo = new GameObject("PoolGuard_" + i);
                basinGo.transform.SetParent(area.transform, false);
                basinGo.transform.localPosition = lobeOffsets[i];
                var col = basinGo.AddComponent<CapsuleCollider>();
                col.radius = r - 0.55f;
                col.height = 2.0f;
                col.center = new Vector3(0f, 0.8f, 0f);
            }

            // Tumbonas blancas y sombrillas celestes alrededor de la piscina
            Mesh loungerMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.75f, 0.24f, 1.75f), true), "L4SunLounger");
            Mesh loungerBack = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.72f, 0.42f, 0.14f), true), "L4LoungerBack");
            Vector3[] loungerSpots =
            {
                new Vector3(-7.5f, 0.055f, -5.6f), new Vector3(-4.5f, 0.055f, -5.8f),
                new Vector3(-1.5f, 0.055f, -6.0f), new Vector3(1.5f, 0.055f, -6.0f),
                new Vector3(4.5f, 0.055f, -5.8f),  new Vector3(-7.0f, 0.055f, 6.2f),
                new Vector3(-4.0f, 0.055f, 6.4f),  new Vector3(3.2f, 0.055f, 5.6f),
                new Vector3(8.6f, 0.055f, 0.4f),   new Vector3(8.6f, 0.055f, -3.2f)
            };
            float[] loungerYaws = { 18f, 8f, 0f, 0f, -15f, 175f, 185f, 160f, 90f, 90f };
            for (int i = 0; i < loungerSpots.Length; i++)
            {
                var lGo = new GameObject("Lounger_" + i);
                lGo.transform.SetParent(area.transform, false);
                lGo.transform.localPosition = loungerSpots[i];
                lGo.transform.localRotation = Quaternion.Euler(0f, loungerYaws[i], 0f);
                rp.AddPart(AddMeshPart(lGo.transform, "Bed", loungerMesh, deadTrim, Vector3.zero, Quaternion.identity, Vector3.one, true), deadTrim, whiteTrim);
                rp.AddPart(AddMeshPart(lGo.transform, "Back", loungerBack, deadWater, new Vector3(0f, 0.24f, -0.72f), Quaternion.Euler(-22f, 0f, 0f), Vector3.one, false), deadWater, UiKit.Hex("#6ACCEC"));
            }

            Mesh uPoleMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.06f, 2.0f, 0.06f), true), "L4PoolUPole");
            Mesh uTopMesh = TrackMesh(LowPolyMeshes.FrustumTris(1.25f, 0f, 0.46f, 8), "L4PoolUTop");
            Vector3[] parasolSpots =
            {
                new Vector3(-6.0f, 0.055f, -5.7f), new Vector3(3.0f, 0.055f, -5.9f),
                new Vector3(-5.5f, 0.055f, 6.3f),  new Vector3(8.5f, 0.055f, -1.4f),
                new Vector3(4.5f, 0.055f, 5.4f)
            };
            for (int i = 0; i < parasolSpots.Length; i++)
            {
                rp.AddPart(AddMeshPart(area.transform, "ParasolPole_" + i, uPoleMesh, deadTrim, parasolSpots[i], Quaternion.identity, Vector3.one, false), deadTrim, whiteTrim);
                rp.AddPart(AddMeshPart(area.transform, "ParasolTop_" + i, uTopMesh, deadWater, parasolSpots[i] + new Vector3(0f, 1.85f, 0f), Quaternion.identity, Vector3.one, true), deadWater, skyUmbrella);
            }

        }

        private void BuildLevel4RelaxGarden()
        {
            var area = new GameObject("L4RelaxationGarden");
            area.transform.SetParent(scenicRoot, false);
            area.transform.position = new Vector3(-23f, 0f, -23f);

            RestorationProp rp = area.AddComponent<RestorationProp>();
            rp.Configure(0.05f, 0.65f, 1f, 1f);

            Color deadStone = UiKit.Hex("#828688");
            Color cleanStone = UiKit.Hex("#DFD4B8");
            Color deadPlanter = UiKit.Hex("#787D72");
            Color cleanPlanter = UiKit.Hex("#3E8F4E");
            Color deadWater = UiKit.Hex("#6B5A3C");
            Color cleanWater = UiKit.Hex("#3BA8DB");

            Mesh plazaMesh = TrackMesh(LowPolyMeshes.FrustumTris(5.6f, 5.6f, 0.06f, 20), "L4GardenPlaza");
            Mesh planterMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(1.25f, 0.34f, 0.50f), true), "L4GardenCurb");
            Mesh basinMesh = TrackMesh(LowPolyMeshes.FrustumTris(1.9f, 1.75f, 0.55f, 14), "L4GardenBasin");
            Mesh waterMesh = TrackMesh(LowPolyMeshes.FrustumTris(1.70f, 1.70f, 0.04f, 14), "L4GardenWater");
            Mesh pillarMesh = TrackMesh(LowPolyMeshes.FrustumTris(0.28f, 0.20f, 1.25f, 8), "L4GardenPillar");

            rp.AddPart(AddMeshPart(area.transform, "Plaza", plazaMesh, deadStone, Vector3.zero, Quaternion.identity, Vector3.one, false), deadStone, cleanStone);
            rp.AddPart(AddMeshPart(area.transform, "Basin", basinMesh, deadStone, new Vector3(0f, 0.06f, 0f), Quaternion.identity, Vector3.one, true), deadStone, UiKit.Hex("#B2B7B8"));
            rp.AddPart(AddMeshPart(area.transform, "GardenBasinLiquid", waterMesh, deadWater, new Vector3(0f, 0.55f, 0f), Quaternion.identity, Vector3.one, false), deadWater, cleanWater);
            rp.AddPart(AddMeshPart(area.transform, "Pillar", pillarMesh, deadStone, new Vector3(0f, 0.06f, 0f), Quaternion.identity, Vector3.one, true), deadStone, UiKit.Hex("#B2B7B8"));

            for (int i = 0; i < 12; i++)
            {
                float rad = i * (360f / 12f) * Mathf.Deg2Rad;
                Vector3 lp = new Vector3(Mathf.Sin(rad) * 3.1f, 0.06f, Mathf.Cos(rad) * 3.1f);
                rp.AddPart(AddMeshPart(area.transform, "Planter_" + i, planterMesh, deadPlanter, lp, Quaternion.Euler(0f, i * 30f, 0f), Vector3.one, false), deadPlanter, cleanPlanter);
            }

            // 6 bancas dispuestas en círculo mirando hacia el jardín central
            for (int b = 0; b < 6; b++)
            {
                float deg = b * 60f + 15f;
                float rad = deg * Mathf.Deg2Rad;
                Vector3 bPos = area.transform.position + new Vector3(Mathf.Sin(rad) * 6.2f, 0f, Mathf.Cos(rad) * 6.2f);
                SpawnCanvaBench(area.transform, bPos, deg + 180f, "L4GardenBench_" + b);
            }

        }

        private void BuildLevel4SportsCourt()
        {
            var area = new GameObject("L4SportsCourt");
            area.transform.SetParent(scenicRoot, false);
            area.transform.position = new Vector3(23f, 0f, -24f);

            RestorationProp rp = area.AddComponent<RestorationProp>();
            rp.Configure(0.05f, 0.65f, 1f, 1f);

            Color deadConc = UiKit.Hex("#7D807D");
            Color cleanConc = UiKit.Hex("#C9C3B4");
            Color deadTurf = UiKit.Hex("#6C7667");
            Color cleanTurf = UiKit.Hex("#439B4B");
            Color deadLine = UiKit.Hex("#AEB2AA");
            Color whiteLine = Color.white;

            Mesh apronMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(22.6f, 0.04f, 15.2f), true), "L4CourtApron");
            Mesh turfMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(20.4f, 0.065f, 13.0f), true), "L4CourtTurf");
            rp.AddPart(AddMeshPart(area.transform, "Apron", apronMesh, deadConc, Vector3.zero, Quaternion.identity, Vector3.one, false), deadConc, cleanConc);
            rp.AddPart(AddMeshPart(area.transform, "Turf", turfMesh, deadTurf, new Vector3(0f, 0.01f, 0f), Quaternion.identity, Vector3.one, false), deadTurf, cleanTurf);

            // Líneas blancas pintadas sobre el campo verde
            Mesh lineH = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(19.6f, 0.018f, 0.14f), true), "L4CourtLineH");
            Mesh lineV = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.14f, 0.018f, 12.2f), true), "L4CourtLineV");
            Mesh keyW = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(3.6f, 0.018f, 0.14f), true), "L4CourtKeyW");
            Mesh keyV = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.14f, 0.018f, 4.4f), true), "L4CourtKeyV");
            Mesh circleSeg = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.75f, 0.018f, 0.13f), true), "L4CourtCircleSeg");

            rp.AddPart(AddMeshPart(area.transform, "BorderN", lineH, deadLine, new Vector3(0f, 0.075f, 6.0f), Quaternion.identity, Vector3.one, false), deadLine, whiteLine);
            rp.AddPart(AddMeshPart(area.transform, "BorderS", lineH, deadLine, new Vector3(0f, 0.075f, -6.0f), Quaternion.identity, Vector3.one, false), deadLine, whiteLine);
            rp.AddPart(AddMeshPart(area.transform, "BorderW", lineV, deadLine, new Vector3(-9.75f, 0.075f, 0f), Quaternion.identity, Vector3.one, false), deadLine, whiteLine);
            rp.AddPart(AddMeshPart(area.transform, "BorderE", lineV, deadLine, new Vector3(9.75f, 0.075f, 0f), Quaternion.identity, Vector3.one, false), deadLine, whiteLine);
            rp.AddPart(AddMeshPart(area.transform, "HalfLine", lineV, deadLine, new Vector3(0f, 0.075f, 0f), Quaternion.identity, Vector3.one, false), deadLine, whiteLine);

            for (int c = 0; c < 16; c++)
            {
                float deg = c * 22.5f;
                float rad = deg * Mathf.Deg2Rad;
                rp.AddPart(AddMeshPart(area.transform, "CenterRing_" + c, circleSeg, deadLine,
                    new Vector3(Mathf.Sin(rad) * 1.9f, 0.075f, Mathf.Cos(rad) * 1.9f), Quaternion.Euler(0f, deg, 0f), Vector3.one, false), deadLine, whiteLine);
            }

            float[] sides = { -1f, 1f };
            for (int s = 0; s < 2; s++)
            {
                float sx = sides[s];
                rp.AddPart(AddMeshPart(area.transform, "KeyTop_" + s, keyW, deadLine, new Vector3(sx * 7.95f, 0.075f, 2.2f), Quaternion.identity, Vector3.one, false), deadLine, whiteLine);
                rp.AddPart(AddMeshPart(area.transform, "KeyBot_" + s, keyW, deadLine, new Vector3(sx * 7.95f, 0.075f, -2.2f), Quaternion.identity, Vector3.one, false), deadLine, whiteLine);
                rp.AddPart(AddMeshPart(area.transform, "KeyMid_" + s, keyV, deadLine, new Vector3(sx * 6.15f, 0.075f, 0f), Quaternion.identity, Vector3.one, false), deadLine, whiteLine);
            }

            // 2 Canastas de baloncesto en los extremos Oeste y Este
            Mesh poleMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.16f, 3.2f, 0.16f), true), "L4HoopPole");
            Mesh neckMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.12f, 0.12f, 0.85f), true), "L4HoopNeck");
            Mesh boardMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(1.35f, 0.95f, 0.08f), true), "L4HoopBoard");
            Mesh rimMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.55f, 0.07f, 0.55f), false), "L4HoopRim");

            for (int h = 0; h < 2; h++)
            {
                var hoop = new GameObject("BasketballHoop_" + h);
                hoop.transform.SetParent(area.transform, false);
                hoop.transform.localPosition = new Vector3(h == 0 ? -9.8f : 9.8f, 0f, 0f);
                hoop.transform.localRotation = Quaternion.Euler(0f, h == 0 ? 90f : 270f, 0f);

                rp.AddPart(AddMeshPart(hoop.transform, "Pole", poleMesh, deadLine, Vector3.zero, Quaternion.identity, Vector3.one, true), deadLine, UiKit.Hex("#43494E"));
                rp.AddPart(AddMeshPart(hoop.transform, "Neck", neckMesh, deadLine, new Vector3(0f, 2.85f, 0.42f), Quaternion.identity, Vector3.one, false), deadLine, UiKit.Hex("#43494E"));
                rp.AddPart(AddMeshPart(hoop.transform, "Board", boardMesh, deadLine, new Vector3(0f, 2.60f, 0.85f), Quaternion.identity, Vector3.one, true), deadLine, whiteLine);
                rp.AddPart(AddMeshPart(hoop.transform, "Rim", rimMesh, deadLine, new Vector3(0f, 2.75f, 1.18f), Quaternion.identity, Vector3.one, false), deadLine, UiKit.Hex("#EA6832"));

                var col = hoop.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, 1.4f, 0f);
                col.size = new Vector3(0.45f, 2.8f, 0.45f);
            }

            // Balón de fútbol pateable en el centro de la cancha (encima del césped y = 0.075)
            var ballGo = new GameObject("InteractiveSoccerBall");
            ballGo.transform.SetParent(area.transform, false);
            ballGo.transform.position = new Vector3(23f, 0.415f, -24f);
            Mesh ballMesh = TrackMesh(LowPolyMeshes.IcosphereTris(0.34f, 1, 0.02f, 22), "SoccerBallSphere");
            Mesh patchMesh = TrackMesh(LowPolyMeshes.BoxTris(new Vector3(0.24f, 0.24f, 0.70f), false), "SoccerBallStripe");
            AddMeshPart(ballGo.transform, "Shell", ballMesh, Color.white, Vector3.zero, Quaternion.identity, Vector3.one, true);
            AddMeshPart(ballGo.transform, "BandA", patchMesh, UiKit.Hex("#25282C"), Vector3.zero, Quaternion.identity, Vector3.one, false);
            AddMeshPart(ballGo.transform, "BandB", patchMesh, UiKit.Hex("#25282C"), Vector3.zero, Quaternion.Euler(0f, 90f, 0f), Vector3.one, false);


        }

        private Mesh TrackMesh(List<Vector3> tris, string meshName)
        {
            Mesh mesh = LowPolyMeshes.ToMesh(tris, meshName);
            ownedMeshes.Add(mesh);
            return mesh;
        }

        private MeshRenderer AddMeshPart(
            Transform parent,
            string partName,
            Mesh mesh,
            Color color,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 localScale,
            bool castShadows)
        {
            return AddMeshPart(parent, partName, mesh, LitColor(color, 0.14f), localPos, localRot, localScale, castShadows);
        }

        private static MeshRenderer AddMeshPart(
            Transform parent,
            string partName,
            Mesh mesh,
            Material material,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 localScale,
            bool castShadows)
        {
            var go = new GameObject(partName, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;

            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return mr;
        }

        private static GameObject FindRootObject(string objName)
        {
            GameObject[] roots = SceneManager.GetActiveScene().GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name == objName) return roots[i];
            }
            return null;
        }
    }
}
