using System;
using System.Collections.Generic;
using System.IO;
using EcoGenesis.Environment;
using UnityEditor;
using UnityEngine;

namespace EcoGenesis.EditorTools
{
    /// <summary>
    /// Mantiene sincronizado Assets/_Project/Resources/NatureAssetCatalog.asset con los modelos .fbx de Quaternius
    /// para que Niveles 1 y 2 puedan cargarlos en tiempo de ejecución y en builds sin modificar las escenas .unity.
    /// </summary>
    [InitializeOnLoad]
    public static class NatureCatalogSync
    {
        private const string CatalogPath = "Assets/_Project/Resources/NatureAssetCatalog.asset";
        private const string PrimaryFolder = "Assets/_Project/Art/EcoGenesis_Assets/Stylized Nature MegaKit[Standard]/FBX (Unity)";
        private const string FallbackFolder = "Assets/_Project/Art";

        static NatureCatalogSync()
        {
            EditorApplication.delayCall += OnDelayedInit;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private static void OnDelayedInit()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Sync(false);
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode)
            {
                Sync(false);
            }
        }

        [MenuItem("EcoGenesis/8. Sincronizar catálogo de naturaleza (Quaternius)")]
        public static void SyncMenu() => Sync(true);

        public static void Sync(bool force)
        {
            NatureAssetCatalog existing = AssetDatabase.LoadAssetAtPath<NatureAssetCatalog>(CatalogPath);
            if (!force && existing != null && existing.HasTrees && existing.HasRocks) return;

            string searchFolder = AssetDatabase.IsValidFolder(PrimaryFolder) ? PrimaryFolder : FallbackFolder;
            if (!AssetDatabase.IsValidFolder(searchFolder))
            {
                if (force)
                {
                    Debug.LogWarning("[EcoGenesis] No se encontró la carpeta de modelos Quaternius en " + PrimaryFolder);
                }
                return;
            }

            string[] guids = AssetDatabase.FindAssets("t:GameObject", new[] { searchFolder });
            var paths = new List<string>(guids.Length);
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                {
                    paths.Add(path);
                }
            }
            paths.Sort(StringComparer.OrdinalIgnoreCase);

            var common = new List<GameObject>();
            var twisted = new List<GameObject>();
            var pine = new List<GameObject>();
            var dead = new List<GameObject>();
            var bush = new List<GameObject>();
            var bushFlowers = new List<GameObject>();
            var flower = new List<GameObject>();
            var grass = new List<GameObject>();
            var fern = new List<GameObject>();
            var rock = new List<GameObject>();

            for (int i = 0; i < paths.Count; i++)
            {
                string path = paths[i];
                string file = Path.GetFileNameWithoutExtension(path);
                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (model == null) continue;

                if (file.StartsWith("CommonTree", StringComparison.OrdinalIgnoreCase)) common.Add(model);
                else if (file.StartsWith("TwistedTree", StringComparison.OrdinalIgnoreCase)) twisted.Add(model);
                else if (file.StartsWith("Pine", StringComparison.OrdinalIgnoreCase)) pine.Add(model);
                else if (file.StartsWith("DeadTree", StringComparison.OrdinalIgnoreCase)) dead.Add(model);
                else if (file.StartsWith("Bush", StringComparison.OrdinalIgnoreCase) && file.IndexOf("Flowers", StringComparison.OrdinalIgnoreCase) >= 0) bushFlowers.Add(model);
                else if (file.StartsWith("Bush", StringComparison.OrdinalIgnoreCase)) bush.Add(model);
                else if (file.StartsWith("Rock_", StringComparison.OrdinalIgnoreCase)) rock.Add(model);
                else if (file.IndexOf("Flower", StringComparison.OrdinalIgnoreCase) >= 0) flower.Add(model);
                else if (file.StartsWith("Fern", StringComparison.OrdinalIgnoreCase) || file.StartsWith("Plant_", StringComparison.OrdinalIgnoreCase)) fern.Add(model);
                else if (file.StartsWith("Grass", StringComparison.OrdinalIgnoreCase) || file.StartsWith("Clover", StringComparison.OrdinalIgnoreCase)) grass.Add(model);
            }

            if (common.Count == 0 && pine.Count == 0)
            {
                if (force)
                {
                    Debug.LogWarning("[EcoGenesis] No se encontraron árboles .fbx dentro de " + searchFolder);
                }
                return;
            }

            EnsureFolder("Assets/_Project/Resources");

            bool created = existing == null;
            NatureAssetCatalog catalog = created ? ScriptableObject.CreateInstance<NatureAssetCatalog>() : existing;
            catalog.commonTrees = common.ToArray();
            catalog.twistedTrees = twisted.ToArray();
            catalog.pines = pine.ToArray();
            catalog.deadTrees = dead.ToArray();
            catalog.bushes = bush.ToArray();
            catalog.flowerBushes = bushFlowers.ToArray();
            catalog.flowers = flower.ToArray();
            catalog.grass = grass.ToArray();
            catalog.ferns = fern.ToArray();
            catalog.rocks = rock.ToArray();

            if (created)
            {
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            else
            {
                EditorUtility.SetDirty(catalog);
            }
            AssetDatabase.SaveAssets();

            Debug.Log("[EcoGenesis] Catálogo Quaternius sincronizado (" + common.Count + " árboles, " +
                      twisted.Count + " rojos/retorcidos, " + pine.Count + " pinos, " +
                      dead.Count + " secos, " + bushFlowers.Count + " arbustos floridos) en " + CatalogPath + ".");
        }

        private static void EnsureFolder(string targetPath)
        {
            if (AssetDatabase.IsValidFolder(targetPath)) return;
            string[] parts = targetPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
    }
}
