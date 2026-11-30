using System.IO;
using EcoGenesis.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EcoGenesis.EditorTools
{
    /// <summary>
    /// Permite capturar en 1 clic la vista actual de la cámara (sin HUD) como imagen de vista previa del nivel.
    /// </summary>
    public static class LevelPreviewCaptureTool
    {
        private const int CaptureWidth = 1280;
        private const int CaptureHeight = 720;

        [MenuItem("EcoGenesis/Capturar Vista Previa del Nivel Actual")]
        public static void CaptureCurrentLevelPreview()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid())
            {
                Debug.LogWarning("[EcoGenesis] No hay ninguna escena activa para capturar.");
                return;
            }

            int levelIndex = LevelCatalog.ActiveIndex(activeScene.name);
            if (levelIndex < 0 || levelIndex >= LevelCatalog.Levels.Length)
            {
                Debug.LogWarning($"[EcoGenesis] La escena '{activeScene.name}' no está registrada en LevelCatalog.");
                return;
            }

            Camera cam = Camera.main;
            if (cam == null && SceneView.lastActiveSceneView != null)
            {
                cam = SceneView.lastActiveSceneView.camera;
            }
            if (cam == null)
            {
                Debug.LogWarning("[EcoGenesis] No se encontró una cámara activa (Main Camera ni Scene View).");
                return;
            }

            var rt = new RenderTexture(CaptureWidth, CaptureHeight, 24, RenderTextureFormat.ARGB32);
            RenderTexture prevTarget = cam.targetTexture;
            RenderTexture prevActive = RenderTexture.active;
            Texture2D tex = null;

            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;

                tex = new Texture2D(CaptureWidth, CaptureHeight, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, CaptureWidth, CaptureHeight), 0, 0);
                tex.Apply();

                byte[] png = ImageConversion.EncodeToPNG(tex);
                string dir = Path.Combine(Application.dataPath, "_Project/Resources/LevelPreviews");
                Directory.CreateDirectory(dir);
                string fullPath = Path.Combine(dir, "preview_" + levelIndex + ".png");
                File.WriteAllBytes(fullPath, png);

                LevelPreviewFactory.ClearCache();
                AssetDatabase.Refresh();
                Debug.Log($"[EcoGenesis] Vista previa actualizada para '{LevelCatalog.Levels[levelIndex].title}' en Assets/_Project/Resources/LevelPreviews/preview_{levelIndex}.png");
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                if (tex != null) Object.DestroyImmediate(tex);
                Object.DestroyImmediate(rt);
            }
        }
    }
}
