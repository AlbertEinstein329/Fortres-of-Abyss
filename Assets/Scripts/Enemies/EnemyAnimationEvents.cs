namespace AbyssFirstPersonController
{
    using System;
    using UnityEngine;

    public class EnemyAnimationEvents : MonoBehaviour
    {
        public event Action StrikeFrame;

        public void AnimEvent_Strike() => StrikeFrame?.Invoke();
    }
}