namespace AbyssFirstPersonController
{
    using UnityEngine;
    using UnityEngine.UI;

    public class PlayerHealthBar : MonoBehaviour
    {
        [SerializeField] private Health health;
        [SerializeField] private Image fillImage;

        private void Awake()
        {
            if (health == null)
            {
                Debug.LogError("PlayerHealthBar needs a Health reference.", this);
                enabled = false;
                return;
            }

            if (fillImage == null)
            {
                Debug.LogError("PlayerHealthBar needs a fill Image reference.", this);
                enabled = false;
                return;
            }
        }

        private void Start()
        {
            // Sync immediately in case Health changed before this UI object was enabled.
            Refresh();
        }

        private void OnEnable()
        {
            if (health != null)
            {
                health.Changed += Refresh;
                // Sync immediately in case Health changed while this UI object was disabled.
                Refresh();
            }
        }

        private void OnDisable()
        {
            if (health != null)
            {
                health.Changed -= Refresh;
            }
        }

        private void Refresh()
        {
            if (fillImage != null && health != null)
            {
                fillImage.fillAmount = health.Ratio;
            }
        }
    }
}