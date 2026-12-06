namespace AbyssFirstPersonController
{
    using UnityEngine;
    using UnityEngine.InputSystem;

    public class UIInputManager : MonoBehaviour, IUIInputManager
    {
        public bool Pause => Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
    }
}
