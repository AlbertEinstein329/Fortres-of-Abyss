namespace AbyssFirstPersonController
{
    using UnityEngine;

    public class PlayerControlLock : MonoBehaviour
    {
        [SerializeField] private Behaviour[] disableWhileLocked;

        private bool[] wasEnabled;

        public bool IsLocked { get; private set; }

        private void Awake()
        {
            if (disableWhileLocked == null || disableWhileLocked.Length == 0)
            {
                Fail("PlayerControlLock needs at least one Behaviour in disableWhileLocked.");
                return;
            }

            foreach (var behaviour in disableWhileLocked)
            {
                if (behaviour == null)
                {
                    Fail("PlayerControlLock has a null slot in disableWhileLocked.");
                    return;
                }
            }

            wasEnabled = new bool[disableWhileLocked.Length];
        }

        public void Lock()
        {
            if (IsLocked) return;

            for (int i = 0; i < disableWhileLocked.Length; i++)
            {
                wasEnabled[i] = disableWhileLocked[i].enabled;
                disableWhileLocked[i].enabled = false;
            }

            Time.timeScale = 0f;
            AudioListener.pause = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            IsLocked = true;
        }

        public void Unlock()
        {
            if (!IsLocked) return;

            for (int i = 0; i < disableWhileLocked.Length; i++)
            {
                disableWhileLocked[i].enabled = wasEnabled[i];
            }

            Time.timeScale = 1f;
            AudioListener.pause = false;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            IsLocked = false;
        }

        private void Fail(string message)
        {
            Debug.LogError(message, this);
            enabled = false;
        }
    }
}