namespace AbyssFirstPersonController
{
    using UnityEngine;
    using UnityEngine.AI;

    public class EnemyAnimator : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private float speedDampTime = 0.1f;

        private NavMeshAgent agent;
        private IEnemyAttacker attacker;
        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int AttackHash = Animator.StringToHash("Attack");
        private static readonly int StunnedHash = Animator.StringToHash("Stunned");

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            attacker = GetComponent<IEnemyAttacker>();

            if (animator == null) { Fail("EnemyAnimator needs an Animator reference."); return; }
            if (attacker == null) { Fail("EnemyAnimator needs an IEnemyAttacker."); return; }
        }

        private void Update()
        {
            float speed = agent != null ? agent.velocity.magnitude : 0f;
            animator.SetFloat(SpeedHash, speed, speedDampTime, Time.deltaTime);
        }

        private void OnEnable()
        {
            if (attacker != null) attacker.AttackStarted += OnAttackStarted;
            if (attacker != null) attacker.Stunned += OnStunned;
        }

        private void OnDisable()
        {
            if (attacker != null) attacker.AttackStarted -= OnAttackStarted;
            if (attacker != null) attacker.Stunned -= OnStunned;
        }

        private void OnAttackStarted()
        {
            animator.SetTrigger(AttackHash);
        }

        private void OnStunned()
        {
            animator.ResetTrigger(AttackHash);
            animator.SetTrigger(StunnedHash);
        }

        private void Fail(string message)
        {
            Debug.LogError(message, this);
            enabled = false;
        }
    }
}