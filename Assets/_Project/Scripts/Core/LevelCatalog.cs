using UnityEngine;
using UnityEngine.SceneManagement;

namespace EcoGenesis.Core
{
    /// <summary>Lista de niveles del juego y su progreso guardado (PlayerPrefs).</summary>
    public static class LevelCatalog
    {
        private const string ActiveLevelKey = "eco_active_level";

        public sealed class Info
        {
            public int index;
            public string scene;
            public string badge;
            public string title;
            public string description;
            public Color color;
            public bool isFreeMode;
        }

        public static readonly Info[] Levels =
        {
            new Info
            {
                index = 0, scene = "Park_Prototype", badge = "NIVEL 1", title = "Parque Central",
                description = "El parque de la ciudad está cubierto de residuos. Recupéralo clasificando cada desecho en su contenedor.",
                color = UiKit.Hex("#4F8B57"), isFreeMode = false
            },
            new Info
            {
                index = 1, scene = "Level2_Rio", badge = "NIVEL 2", title = "Ribera del Mantaro",
                description = "El río arrastra plásticos y vidrios hasta la orilla. Cruza el puente y limpia ambos lados.",
                color = UiKit.Hex("#4A91B8"), isFreeMode = false
            },
            new Info
            {
                index = 2, scene = "Level3_Mercado", badge = "NIVEL 3", title = "Plaza y Mercado",
                description = "Los puestos dejaron restos orgánicos, cartón y pilas. Ordena la plaza antes de que anochezca.",
                color = UiKit.Hex("#C98A3F"), isFreeMode = false
            },
            new Info
            {
                index = 3, scene = "Park_Prototype", badge = "MODO LIBRE", title = "Parque Recreativo",
                description = "Juegos infantiles, piscinas, jardín circular y cancha deportiva. Explora y limpia el complejo sin bloqueos.",
                color = UiKit.Hex("#2E9BA8"), isFreeMode = true
            }
        };

        public static readonly int[] MenuDisplayOrder = { 0, 3, 1, 2 };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ResetSessionLevelOnLaunch()
        {
            if (PlayerPrefs.GetInt("eco_autostart", 0) == 0)
            {
                PlayerPrefs.SetInt(ActiveLevelKey, 0);
            }
        }

        public static void SetActiveLevelIndex(int index)
        {
            PlayerPrefs.SetInt(ActiveLevelKey, index);
            PlayerPrefs.Save();
        }

        public static int ActiveIndex(string sceneName)
        {
            int stored = PlayerPrefs.GetInt(ActiveLevelKey, -1);
            if (stored >= 0 && stored < Levels.Length && Levels[stored].scene == sceneName)
            {
                return stored;
            }
            return IndexOfScene(sceneName);
        }

        public static bool IsLevel4Active
        {
            get
            {
                Scene active = SceneManager.GetActiveScene();
                return active.IsValid() && ActiveIndex(active.name) == 3;
            }
        }

        public static int IndexOfScene(string sceneName)
        {
            for (int i = 0; i < Levels.Length; i++)
            {
                if (Levels[i].scene == sceneName) return i;
            }
            return -1;
        }

        public static bool IsUnlocked(int index)
        {
            if (index == 0 || index == 3) return true;
            if (index == 1) return IsCompleted(0);
            if (index == 2) return IsCompleted(1);
            return index <= 0 || IsCompleted(index - 1);
        }

        public static int NextLevelIndex(int currentIndex)
        {
            switch (currentIndex)
            {
                case 0:
                    return 1;
                case 1:
                    return 2;
                default:
                    return -1;
            }
        }

        public static bool IsCompleted(int index) => PlayerPrefs.GetInt("eco_done_" + index, 0) == 1;
        public static int Stars(int index) => PlayerPrefs.GetInt("eco_stars_" + index, 0);

        public static void SaveResult(int index, int stars)
        {
            PlayerPrefs.SetInt("eco_done_" + index, 1);
            PlayerPrefs.SetInt("eco_stars_" + index, Mathf.Max(stars, Stars(index)));
            PlayerPrefs.Save();
        }

        /// <summary>Mejor tiempo guardado del nivel en segundos (0 = todavía no hay récord).</summary>
        public static float BestTime(int index) => PlayerPrefs.GetFloat("eco_best_time_" + index, 0f);

        /// <summary>Guarda el tiempo si es mejor que el récord anterior. Devuelve true si es un nuevo récord.</summary>
        public static bool SaveBestTime(int index, float seconds)
        {
            if (index < 0 || seconds <= 0f) return false;
            float best = BestTime(index);
            if (best > 0f && seconds >= best) return false;
            PlayerPrefs.SetFloat("eco_best_time_" + index, seconds);
            PlayerPrefs.Save();
            return true;
        }

        /// <summary>Formato mm:ss para la interfaz.</summary>
        public static string FormatTime(float seconds)
        {
            if (seconds < 0f) seconds = 0f;
            int m = Mathf.FloorToInt(seconds / 60f);
            int s = Mathf.FloorToInt(seconds % 60f);
            return m.ToString("00") + ":" + s.ToString("00");
        }

        /// <summary>Para pruebas: marca Nivel 1 y Nivel 2 como completados para desbloquear toda la campaña.</summary>
        public static void UnlockAll()
        {
            PlayerPrefs.SetInt("eco_done_0", 1);
            PlayerPrefs.SetInt("eco_done_1", 1);
            PlayerPrefs.Save();
        }

        public static void ResetProgress()
        {
            PlayerPrefs.DeleteKey(ActiveLevelKey);
            for (int i = 0; i < Levels.Length; i++)
            {
                PlayerPrefs.DeleteKey("eco_done_" + i);
                PlayerPrefs.DeleteKey("eco_stars_" + i);
                PlayerPrefs.DeleteKey("eco_best_time_" + i);
            }
            PlayerPrefs.Save();
        }
    }
}
