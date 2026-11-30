using System;
using UnityEngine;

namespace EcoGenesis.Core
{
    /// <summary>Opciones del jugador (volúmenes, sensibilidad y cámara) guardadas en PlayerPrefs.</summary>
    public static class GameSettings
    {
        private const string MasterKey = "eco_volume_master";
        private const string MusicKey = "eco_volume_music";
        private const string EffectsKey = "eco_volume_effects";
        private const string SensitivityKey = "eco_mouse_sens";
        private const string PreferFpKey = "eco_prefer_fp";

        public static event Action Changed;

        private static bool loaded;
        private static float master = 1f;
        private static float music = 0.8f;
        private static float effects = 0.9f;
        private static float mouseSensitivity = 0.12f;
        private static bool preferFirstPerson;

        public static float Master { get { EnsureLoaded(); return master; } }
        public static float Music { get { EnsureLoaded(); return music; } }
        public static float Effects { get { EnsureLoaded(); return effects; } }
        public static float MouseSensitivity { get { EnsureLoaded(); return mouseSensitivity; } }
        public static float Sensitivity01 => Mathf.InverseLerp(0.04f, 0.30f, MouseSensitivity);
        public static bool PreferFirstPerson { get { EnsureLoaded(); return preferFirstPerson; } }

        public static void SetMaster(float value) { EnsureLoaded(); master = Mathf.Clamp01(value); PlayerPrefs.SetFloat(MasterKey, master); }
        public static void SetMusic(float value) { EnsureLoaded(); music = Mathf.Clamp01(value); PlayerPrefs.SetFloat(MusicKey, music); }
        public static void SetEffects(float value) { EnsureLoaded(); effects = Mathf.Clamp01(value); PlayerPrefs.SetFloat(EffectsKey, effects); }

        public static void SetSensitivity01(float value01)
        {
            EnsureLoaded();
            mouseSensitivity = Mathf.Lerp(0.04f, 0.30f, Mathf.Clamp01(value01));
            PlayerPrefs.SetFloat(SensitivityKey, mouseSensitivity);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static void SetPreferFirstPerson(bool value)
        {
            EnsureLoaded();
            preferFirstPerson = value;
            PlayerPrefs.SetInt(PreferFpKey, value ? 1 : 0);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        private static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            master = PlayerPrefs.GetFloat(MasterKey, 1f);
            music = PlayerPrefs.GetFloat(MusicKey, 0.8f);
            effects = PlayerPrefs.GetFloat(EffectsKey, 0.9f);
            mouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(SensitivityKey, 0.12f), 0.04f, 0.30f);
            preferFirstPerson = PlayerPrefs.GetInt(PreferFpKey, 0) == 1;
        }
    }
}
