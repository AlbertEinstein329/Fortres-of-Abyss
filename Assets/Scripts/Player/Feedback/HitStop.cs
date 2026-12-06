namespace AbyssFirstPersonController
{
    using System.Collections;
    using UnityEngine;

    public class HitStop : MonoBehaviour
    {
        private PlayerControlLock controlLock;
        private bool isRunning;

        public void Play(float duration) 
        {
            if (isRunning || controlLock.IsLocked) return;

            StartCoroutine(StopRoutine(duration));
        }

        private IEnumerator StopRoutine(float duration)
        {
            isRunning = true;
            Time.timeScale = 0f;
            yield return new WaitForSecondsRealtime(duration);
            if (!controlLock.IsLocked) Time.timeScale = 1f;
            isRunning = false;
        }

        private void Awake()
        {
            controlLock = GetComponent<PlayerControlLock>();
            if (controlLock == null)
            {
                Debug.LogError("HitStop requires a PlayerControlLock component.", this);
                enabled = false;
            }
        }

        private void OnDisable()
        {
            if (isRunning) Time.timeScale = 1f;
            isRunning = false;
        }
    }
}