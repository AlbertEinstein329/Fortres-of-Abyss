namespace AbyssFirstPersonController
{
    using UnityEngine;
    using UnityEngine.AI;

    public class EnemyHitReaction : MonoBehaviour
    {
        [Header("Effects")]
        [SerializeField] private ParticleSystem hitParticlesPrefab;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip hurtClip;
        [SerializeField] private Vector3 particleOffset = new Vector3(0f, 1.2f, 0f);

        [Header("Knockback")]
        [SerializeField, Min(0f)] private float knockbackSpeed = 4f;
        [SerializeField, Min(0.1f)] private float knockbackDecay = 20f;

        private Health health;
        private NavMeshAgent agent;
        private Vector3 knockbackVelocity;

        private void Awake()
        {
            health = GetComponent<Health>();
            // NavMeshAgent is optional because stationary enemies (like the archer) do not use one.
            agent = GetComponent<NavMeshAgent>();

            if (health == null)
            {
                Fail("EnemyHitReaction needs a Health component.");
                return;
            }
        }

        private void OnEnable()
        {
            if (health != null) health.Damaged += OnDamaged;
        }

        private void OnDisable()
        {
            if (health != null) health.Damaged -= OnDamaged;
        }

        private void OnDamaged(DamageInfo info)
        {
            if (hitParticlesPrefab != null)
            {
                Instantiate(hitParticlesPrefab, transform.position + particleOffset, Quaternion.identity);
            }

            if (audioSource != null && hurtClip != null)
            {
                audioSource.pitch = Random.Range(0.92f, 1.08f);
                audioSource.PlayOneShot(hurtClip);
            }

            if (agent != null)
            {
                Vector3 direction = transform.position - info.sourcePosition;
                direction.y = 0f;
                if (direction.sqrMagnitude > 0.001f)
                {
                    knockbackVelocity = direction.normalized * knockbackSpeed;
                }
            }
        }

        private void Update()
        {
            if (agent == null || knockbackVelocity.sqrMagnitude <= 0.0001f) return;

            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.Move(knockbackVelocity * Time.deltaTime);
            }

            knockbackVelocity = Vector3.MoveTowards(knockbackVelocity, Vector3.zero, knockbackDecay * Time.deltaTime);
        }

        private void Fail(string message)
        {
            Debug.LogError(message, this);
            enabled = false;
        }
    }
}
