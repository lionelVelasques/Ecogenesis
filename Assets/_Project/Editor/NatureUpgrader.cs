using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// EcoGenesis – Reemplazador de vegetación de baja poligonización (Kenney/SimplePolyCity)
/// por los modelos del Stylized Nature MegaKit usados en Level3_Mercado.
///
/// Uso: Menú superior → EcoGenesis → Upgrade Nature (Scenes 1 & 2)
/// </summary>
public static class NatureUpgrader
{
    // ─────────────────────────────────────────────────────────────────────────
    //  Escenas a procesar
    // ─────────────────────────────────────────────────────────────────────────
    private static readonly string[] ScenePaths = new[]
    {
        "Assets/_Project/Scenes/Park_Prototype.unity",
        "Assets/_Project/Scenes/Level2_Rio.unity",
    };

    // ─────────────────────────────────────────────────────────────────────────
    //  Árboles del Stylized Nature MegaKit
    //  Formato: "NombreDelFBX_sinExtension"
    //  Unity resuelve el mesh principal del FBX usando su GUID + fileID 4300000.
    // ─────────────────────────────────────────────────────────────────────────
    private static readonly string FbxFolder =
        "Assets/_Project/Art/EcoGenesis_Assets/Stylized Nature MegaKit[Standard]/FBX (Unity)";

    // Nombres exactos de los FBX (sin extensión) disponibles como árboles/arbustos
    private static readonly string[] TreeFbxNames = new[]
    {
        "CommonTree_1", "CommonTree_2", "CommonTree_3", "CommonTree_4", "CommonTree_5",
        "Pine_1", "Pine_2", "Pine_3", "Pine_4",
        "TwistedTree_1", "TwistedTree_2", "TwistedTree_3",
    };
    private static readonly string[] BushFbxNames = new[]
    {
        "Bush_Common", "Bush_Common_Flowers",
        "Fern_1", "Plant_1", "Plant_7",
    };

    // ─────────────────────────────────────────────────────────────────────────
    //  Material compartido del MegaKit (el mismo que Level3 usa)
    // ─────────────────────────────────────────────────────────────────────────
    private const string MaterialPath =
        "Assets/_Project/Art/EcoGenesis_Assets/Stylized Nature MegaKit[Standard]/Textures";

    // ─────────────────────────────────────────────────────────────────────────
    //  Entrada de menú
    // ─────────────────────────────────────────────────────────────────────────
    [MenuItem("EcoGenesis/Upgrade Nature (Scenes 1 and 2)")]
    public static void UpgradeNature()
    {
        // Cargar los meshes del Stylized Nature MegaKit
        List<Mesh> treeMeshes = LoadMeshes(TreeFbxNames);
        List<Mesh> bushMeshes = LoadMeshes(BushFbxNames);

        if (treeMeshes.Count == 0 || bushMeshes.Count == 0)
        {
            EditorUtility.DisplayDialog("NatureUpgrader",
                "No se encontraron meshes del Stylized Nature MegaKit.\n" +
                "Verifica que el paquete esté en:\n" + FbxFolder, "OK");
            return;
        }

        // Cargar material del MegaKit
        Material natureMat = LoadNatureMaterial();

        // Guardar la escena activa para restaurarla al terminar
        string activeScenePath = SceneManager.GetActiveScene().path;

        int totalUpgraded = 0;

        foreach (string scenePath in ScenePaths)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            int upgraded = UpgradeScene(scene, treeMeshes, bushMeshes, natureMat);
            totalUpgraded += upgraded;

            if (upgraded > 0)
                EditorSceneManager.SaveScene(scene);

            Debug.Log($"[NatureUpgrader] {scenePath}: {upgraded} objetos actualizados.");
        }

        // Reabrir la escena que el usuario tenía abierta
        if (!string.IsNullOrEmpty(activeScenePath))
            EditorSceneManager.OpenScene(activeScenePath, OpenSceneMode.Single);

        EditorUtility.DisplayDialog("NatureUpgrader",
            $"¡Listo! Se actualizaron {totalUpgraded} objetos de vegetación\nen las escenas 1 y 2.",
            "OK");
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  Lógica principal por escena
    // ─────────────────────────────────────────────────────────────────────────
    private static int UpgradeScene(Scene scene,
                                     List<Mesh> treeMeshes,
                                     List<Mesh> bushMeshes,
                                     Material natureMat)
    {
        int count = 0;
        Random.InitState(42); // Seed fija → mismo resultado cada vez

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            count += UpgradeChildren(root.transform, treeMeshes, bushMeshes, natureMat);
        }
        return count;
    }

    private static int UpgradeChildren(Transform parent,
                                        List<Mesh> treeMeshes,
                                        List<Mesh> bushMeshes,
                                        Material natureMat)
    {
        int count = 0;
        foreach (Transform child in parent)
        {
            string name = child.gameObject.name;

            bool isTree = name.StartsWith("Tree_");
            bool isBush = name.StartsWith("Bush_");

            if (isTree || isBush)
            {
                List<Mesh> pool = isTree ? treeMeshes : bushMeshes;
                UpgradeGameObject(child.gameObject, pool, natureMat);
                count++;
            }

            // Recursivo para hijos
            count += UpgradeChildren(child, treeMeshes, bushMeshes, natureMat);
        }
        return count;
    }

    /// <summary>
    /// Reemplaza el mesh y material de un GameObject que representa un árbol o arbusto antiguo.
    /// Preserva posición, rotación, escala y collider existente.
    /// </summary>
    private static void UpgradeGameObject(GameObject go,
                                           List<Mesh> meshPool,
                                           Material natureMat)
    {
        // Elegir un mesh aleatorio del pool (mismo seed → determinista)
        Mesh newMesh = meshPool[Random.Range(0, meshPool.Count)];

        // ── Reemplazar meshes en este objeto y sus hijos (un FBX puede tener sub-meshes) ──
        bool replaced = false;

        // Primero intentar en el propio objeto
        MeshFilter mf = go.GetComponent<MeshFilter>();
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mf != null && mr != null)
        {
            Undo.RecordObject(mf, "NatureUpgrader: Mesh");
            Undo.RecordObject(mr, "NatureUpgrader: Material");
            mf.sharedMesh = newMesh;
            if (natureMat != null)
                mr.sharedMaterials = Enumerable.Repeat(natureMat, mr.sharedMaterials.Length).ToArray();
            replaced = true;
        }

        // Si tiene hijos con meshes (árbol compuesto de tronco + copa)
        foreach (MeshFilter childMf in go.GetComponentsInChildren<MeshFilter>())
        {
            if (childMf.gameObject == go) continue; // ya procesado arriba

            MeshRenderer childMr = childMf.GetComponent<MeshRenderer>();
            if (childMr != null)
            {
                Undo.RecordObject(childMf, "NatureUpgrader: Child Mesh");
                Undo.RecordObject(childMr, "NatureUpgrader: Child Material");
                // Para hijos solo actualizar material; el mesh hijo puede quedar como está
                // (Preserva la forma del árbol compuesto si el mesh es parte del mismo modelo)
                if (natureMat != null)
                    childMr.sharedMaterials = Enumerable.Repeat(natureMat, childMr.sharedMaterials.Length).ToArray();
                replaced = true;
            }
        }

        if (!replaced)
        {
            // Sin MeshRenderer → puede ser un GameObject vacío con hijos reales;
            // ya se procesarán en la recursión de UpgradeChildren, no hacer nada aquí.
            Debug.LogWarning($"[NatureUpgrader] '{go.name}' no tiene MeshFilter/MeshRenderer directo.");
        }

        EditorUtility.SetDirty(go);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  Helpers para cargar assets
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Carga los meshes principales de una lista de FBX por nombre.</summary>
    private static List<Mesh> LoadMeshes(string[] fbxNames)
    {
        var meshes = new List<Mesh>();
        foreach (string name in fbxNames)
        {
            string path = $"{FbxFolder}/{name}.fbx";
            // AssetDatabase carga todos los sub-assets del FBX
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
            if (assets == null || assets.Length == 0)
            {
                Debug.LogWarning($"[NatureUpgrader] FBX no encontrado: {path}");
                continue;
            }
            // Tomar el primer Mesh encontrado (mesh principal del modelo)
            Mesh mesh = assets.OfType<Mesh>().FirstOrDefault();
            if (mesh != null)
                meshes.Add(mesh);
            else
                Debug.LogWarning($"[NatureUpgrader] Sin Mesh en: {path}");
        }
        return meshes;
    }

    /// <summary>
    /// Intenta cargar el material del Stylized Nature MegaKit.
    /// Acepta cualquier material en la carpeta Textures del paquete.
    /// </summary>
    private static Material LoadNatureMaterial()
    {
        string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { MaterialPath });
        if (matGuids.Length == 0)
        {
            // Fallback: buscar en toda la carpeta del MegaKit
            string megaKitRoot = "Assets/_Project/Art/EcoGenesis_Assets/Stylized Nature MegaKit[Standard]";
            matGuids = AssetDatabase.FindAssets("t:Material", new[] { megaKitRoot });
        }

        if (matGuids.Length > 0)
        {
            string matPath = AssetDatabase.GUIDToAssetPath(matGuids[0]);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat != null)
            {
                Debug.Log($"[NatureUpgrader] Material cargado: {matPath}");
                return mat;
            }
        }

        Debug.LogWarning("[NatureUpgrader] No se encontró material del Stylized Nature MegaKit. " +
                         "Los objetos quedarán con sus materiales originales.");
        return null;
    }
}
