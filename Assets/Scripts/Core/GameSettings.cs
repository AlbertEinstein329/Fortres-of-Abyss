namespace AbyssFirstPersonController
{
    using System;
    using UnityEngine;

    public static class GameSettings
    {
        private const string SensitivityKey = "settings.mouseSensitivity";
        private const string VolumeKey = "settings.masterVolume";

        public const float DefaultSensitivity = 2f;
        public const float DefaultVolume = 0.8f;

        public static event Action Changed;

        public static float MouseSensitivity
        {
            get => PlayerPrefs.GetFloat(SensitivityKey, DefaultSensitivity);
            set
            {
                PlayerPrefs.SetFloat(SensitivityKey, value);
                Changed?.Invoke();
            }
        }

        public static float MasterVolume
        {
            get => PlayerPrefs.GetFloat(VolumeKey, DefaultVolume);
            set
            {
                PlayerPrefs.SetFloat(VolumeKey, value);
                AudioListener.volume = value;
                Changed?.Invoke();
            }
        }

        public static void ApplyAudio() => AudioListener.volume = MasterVolume;
        public static void Save() => PlayerPrefs.Save();
    }
}