namespace AbyssFirstPersonController
{
    using UnityEngine;

    [RequireComponent(typeof(Light))]
    public class TorchFlicker : MonoBehaviour
    {
        [Header("Flicker Settings")]
        [SerializeField, Range(0f, 1f)] private float flickerAmount = 0.25f;
        [SerializeField, Min(0f)] private float flickerSpeed = 6f;
        [SerializeField, Range(0f, 0.5f)] private float rangeFlicker = 0.05f;

        private Light torchLight;
        private float baseIntensity;
        private float baseRange;
        private float noiseSeed;

        private void Awake()
        {
            torchLight = GetComponent<Light>();
            if (torchLight == null)
            {
                Fail("TorchFlicker needs a Light component.");
                return;
            }

            baseIntensity = torchLight.intensity;
            baseRange = torchLight.range;

            // Random offset in the noise field so each torch flickers independently.
            noiseSeed = Random.Range(0f, 100f);
        }

        private void Update()
        {
            // PerlinNoise returns values in [0, 1]; remap to [-1, 1] to oscillate around the base values.
            float noise = Mathf.PerlinNoise(noiseSeed, Time.time * flickerSpeed);
            float offset = (noise - 0.5f) * 2f;

            // Always compute from base values so floating-point changes never drift over time.
            torchLight.intensity = baseIntensity * (1f + offset * flickerAmount);
            torchLight.range = baseRange * (1f + offset * rangeFlicker);
        }

        private void Fail(string message)
        {
            Debug.LogError(message, this);
            enabled = false;
        }
    }
}