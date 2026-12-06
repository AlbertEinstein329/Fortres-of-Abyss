namespace AbyssFirstPersonController
{
    using UnityEngine;
    using UnityEngine.SceneManagement;

    public class MainMenuController : MonoBehaviour
    {
        [SerializeField] private GameObject mainPanel;
        [SerializeField] private GameObject optionsPanel;
        [SerializeField] private string gameScene = "FirstFloorMine";

        private void Awake()
        {
            if (mainPanel == null) { Fail("MainMenuController needs a mainPanel reference."); return; }
            if (optionsPanel == null) { Fail("MainMenuController needs an optionsPanel reference."); return; }

            mainPanel.SetActive(true);
            optionsPanel.SetActive(false);
        }

        private void Start()
        {
            // Ensure cursor is unlocked when arriving from a paused gameplay scene.
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            GameSettings.ApplyAudio();
        }

        public void Play()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(gameScene);
        }

        public void OpenOptions()
        {
            mainPanel.SetActive(false);
            optionsPanel.SetActive(true);
        }

        public void CloseOptions()
        {
            optionsPanel.SetActive(false);
            mainPanel.SetActive(true);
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
