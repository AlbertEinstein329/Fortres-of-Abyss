namespace AbyssFirstPersonController
{
    using TMPro;
    using UnityEngine;

    public class LoreNoteReader : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerControlLock controlLock;
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text titleLabel;
        [SerializeField] private TMP_Text bodyLabel;

        private IInputManager input;
        private IUIInputManager uiInput;
        private bool isOpen;
        private int openedFrame;

        private void Awake()
        {
            if (controlLock == null) { Fail("LoreNoteReader needs a PlayerControlLock reference."); return; }
            if (panel == null) { Fail("LoreNoteReader needs a panel GameObject reference."); return; }
            if (titleLabel == null) { Fail("LoreNoteReader needs a titleLabel TMP_Text reference."); return; }
            if (bodyLabel == null) { Fail("LoreNoteReader needs a bodyLabel TMP_Text reference."); return; }

            input = controlLock.GetComponent<IInputManager>();
            if (input == null) { Fail("LoreNoteReader could not find an IInputManager on the player."); return; }

            uiInput = controlLock.GetComponent<IUIInputManager>();
            if (uiInput == null) { Fail("LoreNoteReader could not find an IUIInputManager on the player."); return; }

            panel.SetActive(false);
        }

        private void OnEnable()
        {
            LoreNote.Opened += Show;
        }

        private void OnDisable()
        {
            LoreNote.Opened -= Show;
        }

        private void Show(LoreNote note)
        {
            if (isOpen || note == null) return;

            titleLabel.text = note.Title;
            bodyLabel.text = note.Body;

            panel.SetActive(true);
            controlLock.Lock();

            isOpen = true;
            openedFrame = Time.frameCount;
        }

        private void LateUpdate()
        {
            if (!isOpen) return;
            if (openedFrame == Time.frameCount) return;

            if (input.Interact || uiInput.Pause)
            {
                Close();
            }
        }

        public void Close()
        {
            panel.SetActive(false);
            controlLock.Unlock();
            isOpen = false;
        }

        private void Fail(string message)
        {
            Debug.LogError(message, this);
            enabled = false;
        }
    }
}