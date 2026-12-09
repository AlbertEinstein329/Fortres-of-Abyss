namespace AbyssFirstPersonController
{
    using System;
    using UnityEngine;

    public class LoreNote : MonoBehaviour, IInteractable
    {
        [SerializeField] private string title;
        [SerializeField, TextArea(6, 20)] private string body;

        public string Title => title;
        public string Body => body;

        public static event Action<LoreNote> Opened;

        public string Prompt => "Read";
        public bool CanInteract => enabled;

        private void Awake()
        {
            if (string.IsNullOrWhiteSpace(title)) { Fail("LoreNote requires a title."); return; }
            if (string.IsNullOrWhiteSpace(body)) { Fail("LoreNote requires a body."); return; }
        }

        public void Interact(PlayerInteractor interactor)
        {
            Opened?.Invoke(this);
        }

        private void Fail(string message)
        {
            Debug.LogError(message, this);
            enabled = false;
        }
    }
}