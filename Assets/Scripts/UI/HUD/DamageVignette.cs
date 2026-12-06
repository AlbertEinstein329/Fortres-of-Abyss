namespace AbyssFirstPersonController
{
    using UnityEngine;
    using UnityEngine.UI;

    public class DamageVignette : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Health playerHealth;
        [SerializeField] private Image image;

        [Header("Settings")]
        [SerializeField, Range(0f, 1f)] private float peakAlpha = 0.35f;
        [SerializeField, Min(0.1f)] private float fadeSpeed = 1.5f;

        private void Awake()
        {
            if (playerHealth == null) { Fail("DamageVignette needs a Health reference."); return; }
            if (image == null) { Fail("DamageVignette needs an Image reference."); return; }

            SetAlpha(0f);
        }

        private void OnEnable()
        {
            if (playerHealth != null) playerHealth.Damaged += OnDamaged;
        }

        private void OnDisable()
        {
            if (playerHealth != null) playerHealth.Damaged -= OnDamaged;
        }

        private void Update()
        {
            Color color = image.color;
            if (color.a <= 0f) return;

            color.a = Mathf.MoveTowards(color.a, 0f, fadeSpeed * Time.deltaTime);
            image.color = color;
        }

        private void OnDamaged(DamageInfo info)
        {
            SetAlpha(peakAlpha);
        }

        private void SetAlpha(float alpha)
        {
            Color color = image.color;
            color.a = alpha;
            image.color = color;
        }

        private void Fail(string message)
        {
            Debug.LogError(message, this);
            enabled = false;
        }
    }
}