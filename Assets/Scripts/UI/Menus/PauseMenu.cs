namespace AbyssFirstPersonController
{
    using UnityEngine;
    using UnityEngine.SceneManagement;

    public class PauseMenu : MonoBehaviour
    {
        [SerializeField] private PlayerControlLock controlLock;
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private GameObject optionsPanel;
        [SerializeField] private string mainMenuScene = "MainMenu";

        private IUIInputManager uiInput;
        private bool isPaused;

        private void Awake()
        {
            if (controlLock == null) { Fail("PauseMenu needs a PlayerControlLock reference."); return; }
            if (pausePanel == null) { Fail("PauseMenu needs a pausePanel reference."); return; }
            if (optionsPanel == null) { Fail("PauseMenu needs an optionsPanel reference."); return; }

            uiInput = controlLock.GetComponent<IUIInputManager>();
            if (uiInput == null) { Fail("PauseMenu could not find an IUIInputManager on the player."); return; }

            pausePanel.SetActive(false);
            optionsPanel.SetActive(false);
        }

        private void Update()
        {
            if (!uiInput.Pause) return;

            if (isPaused)
            {
                // If Options is open, Esc steps back to the Pause panel instead of resuming immediately.
                if (optionsPanel.activeSelf) CloseOptions();
                else Resume();
            }
            else if (!controlLock.IsLocked)
            {
                Pause();
            }
        }

        public void Pause()
        {
            controlLock.Lock();
            pausePanel.SetActive(true);
            optionsPanel.SetActive(false);
            isPaused = true;
        }

        public void Resume()
        {
            pausePanel.SetActive(false);
            optionsPanel.SetActive(false);
            controlLock.Unlock();
            isPaused = false;
        }

        public void OpenOptions()
        {
            pausePanel.SetActive(false);
            optionsPanel.SetActive(true);
        }

        public void CloseOptions()
        {
            optionsPanel.SetActive(false);
            pausePanel.SetActive(true);
        }

        public void QuitToMenu()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            GameSettings.Save();
            SceneManager.LoadScene(mainMenuScene);
        }

        public void Quit() => Application.Quit();

        private void Fail(string message)
        {
            Debug.LogError(message, this);
            enabled = false;
        }
    }
}
