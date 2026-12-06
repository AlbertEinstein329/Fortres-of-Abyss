namespace AbyssFirstPersonController
{
    using UnityEngine;
    using UnityEngine.SceneManagement;

    public class DemoEndTrigger : MonoBehaviour
    {
        [SerializeField] private GameObject endPanel;
        [SerializeField] private string mainMenuScene = "MainMenu";

        private bool triggered;

        private void Awake()
        {
            if (endPanel == null)
            {
                Fail("DemoEndTrigger needs an endPanel reference.");
                return;
            }

            endPanel.SetActive(false);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (triggered) return;

            PlayerControlLock controlLock = other.GetComponentInParent<PlayerControlLock>();
            if (controlLock == null) return;

            triggered = true;
            controlLock.Lock();
            endPanel.SetActive(true);
        }

        public void QuitToMenu()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            GameSettings.Save();
            SceneManager.LoadScene(mainMenuScene);
        }

        public void Quit()
        {
            Application.Quit();
        }

        private void Fail(string message)
        {
            Debug.LogError(message, this);
            enabled = false;
        }
    }
}