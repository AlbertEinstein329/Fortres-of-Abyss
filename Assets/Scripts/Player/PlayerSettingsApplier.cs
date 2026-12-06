namespace AbyssFirstPersonController
{
    using UnityEngine;

    public class PlayerSettingsApplier : MonoBehaviour
    {
        private FirstPersonController fpsController;

        private void Awake()
        {
            fpsController = GetComponent<FirstPersonController>();
            if (fpsController == null)
            {
                Fail("PlayerSettingsApplier needs a FirstPersonController component.");
                return;
            }
        }

        private void OnEnable()
        {
            // Mandatory unsubscribe in OnDisable because GameSettings.Changed is a static event.
            GameSettings.Changed += Apply;
        }

        private void OnDisable()
        {
            GameSettings.Changed -= Apply;
        }

        private void Start()
        {
            // Apply saved values on scene start so builds work even when launching directly into the dungeon.
            Apply();
            GameSettings.ApplyAudio();
        }

        private void Apply()
        {
            if (fpsController != null)
            {
                fpsController.mouseSensitivity = GameSettings.MouseSensitivity;
            }
        }

        private void Fail(string message)
        {
            Debug.LogError(message, this);
            enabled = false;
        }
    }
}