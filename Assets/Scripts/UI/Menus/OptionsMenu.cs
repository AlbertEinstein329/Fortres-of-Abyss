namespace AbyssFirstPersonController
{
    using UnityEngine;
    using UnityEngine.UI;

    public class OptionsMenu : MonoBehaviour
    {
        [SerializeField] private Slider sensitivitySlider;
        [SerializeField] private Slider volumeSlider;

        private void Awake()
        {
            if (sensitivitySlider == null) { Fail("OptionsMenu needs a sensitivitySlider reference."); return; }
            if (volumeSlider == null) { Fail("OptionsMenu needs a volumeSlider reference."); return; }
        }

        private void OnEnable()
        {
            if (sensitivitySlider == null || volumeSlider == null) return;
            // Update visual slider positions without triggering onValueChanged notifications.
            sensitivitySlider.SetValueWithoutNotify(GameSettings.MouseSensitivity);
            volumeSlider.SetValueWithoutNotify(GameSettings.MasterVolume);

            sensitivitySlider.onValueChanged.AddListener(OnSensitivityChanged);
            volumeSlider.onValueChanged.AddListener(OnVolumeChanged);
        }

        private void OnDisable()
        {
            if (sensitivitySlider != null) sensitivitySlider.onValueChanged.RemoveListener(OnSensitivityChanged);
            if (volumeSlider != null) volumeSlider.onValueChanged.RemoveListener(OnVolumeChanged);

            GameSettings.Save();
        }

        private void OnSensitivityChanged(float value) => GameSettings.MouseSensitivity = value;
        private void OnVolumeChanged(float value) => GameSettings.MasterVolume = value;

        private void Fail(string message)
        {
            Debug.LogError(message, this);
            enabled = false;
        }
    }
}
