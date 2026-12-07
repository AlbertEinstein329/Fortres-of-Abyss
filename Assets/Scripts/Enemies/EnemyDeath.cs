namespace AbyssFirstPersonController
{
    using System.Collections;
    using UnityEngine;
    using UnityEngine.AI;

    [RequireComponent(typeof(Health))]
    public class EnemyDeath : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Animator animator;
        [SerializeField] private GameObject[] hideOnDeath;

        [Header("Settings")]
        [SerializeField, Min(0f)] private float corpseTime = 4f;

        private static readonly int DieHash = Animator.StringToHash("Die");

        private Health health;
        private NavMeshAgent agent;
        private Collider[] colliders;

        private void Awake()
        {
            health = GetComponent<Health>();
            // Optional: stationary enemies like the archer do not have a NavMeshAgent.
            agent = GetComponent<NavMeshAgent>();
            colliders = GetComponentsInChildren<Collider>();

            if (health == null)
            {
                Fail("EnemyDeath needs a Health component.");
                return;
            }
        }

        private void OnEnable()
        {
            if (health != null) health.Died += OnDied;
        }

        private void OnDisable()
        {
            if (health != null) health.Died -= OnDied;
        }

        private void OnDied()
        {
            DisableBody();
            HideAll();

            if (animator != null)
            {
                animator.SetTrigger(DieHash);
            }

            StartCoroutine(HideAfterDelay());
        }

        private void DisableBody()
        {
            if (agent != null)
            {
                agent.enabled = false;
            }

            if (colliders == null) return;

            foreach (Collider col in colliders)
            {
                if (col != null)
                {
                    col.enabled = false;
                }
            }
        }

        private void HideAll()
        {
            if (hideOnDeath == null) return;

            foreach (GameObject obj in hideOnDeath)
            {
                if (obj == null) continue;
                obj.SetActive(false);
            }
        }

        private IEnumerator HideAfterDelay()
        {
            yield return new WaitForSeconds(corpseTime);
            gameObject.SetActive(false);
        }

        private void Fail(string message)
        {
            Debug.LogError(message, this);
            enabled = false;
        }
    }
}