namespace AbyssFirstPersonController
{
    using UnityEngine;

    public class CameraShake : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float maxOffset = 0.08f;
        [SerializeField, Min(0f)] private float maxRoll = 2f;
        [SerializeField, Min(0.1f)] private float frequency = 25f;
        [SerializeField, Min(0.1f)] private float recoverySpeed = 1.8f;

        private float trauma;

        public void AddTrauma(float amount) => trauma = Mathf.Clamp01(trauma + amount);

        private void LateUpdate()
        {
            trauma = Mathf.Max(0f, trauma - recoverySpeed * Time.unscaledDeltaTime);
            float shake = trauma * trauma;
            float t = Time.unscaledTime * frequency;

            float x = (Mathf.PerlinNoise(t, 0f) * 2f - 1f) * maxOffset * shake;
            float y = (Mathf.PerlinNoise(0f, t) * 2f - 1f) * maxOffset * shake;
            float roll = (Mathf.PerlinNoise(t, t) * 2f - 1f) * maxRoll * shake;

            transform.localPosition = new Vector3(x, y, 0f);
            transform.localRotation = Quaternion.Euler(0f, 0f, roll);
        }
    }
}