namespace AbyssFirstPersonController
{
    using UnityEngine;
    using UnityEngine.AI;
    using System;

    public class EnemyController : MonoBehaviour, IEnemyAttacker
    {
        private enum State { Idle, Chase, Attack, Dead }
        private enum AttackPhase { Windup, Recovery }

        [SerializeField] private EnemyData data;
        [SerializeField] private Renderer bodyRenderer;
        [SerializeField] private Transform strikePoint;
        [SerializeField] private LayerMask targetMask;
        [SerializeField] private EnemyAnimationEvents animationEvents;

        private NavMeshAgent agent;
        private Health health;
        private Health targetHealth;
        private Transform target;
        private State state;
        private AttackPhase attackPhase;
        private float nextRepathTime;
        private float distance;
        private float attackStartTime;
        private float phaseEndTime;
        private Color baseColor;
        private float damageMultiplier = 1f;

        public event Action KilledTarget;
        public event Action AttackStarted;

        private float WindupProgress => (Time.time - attackStartTime) / data.windupTime;
        public void ScaleDamage(float multiplier) => damageMultiplier *= multiplier;

        private void Awake()
        {
            health = GetComponent<Health>();
            agent = GetComponent<NavMeshAgent>();

            FirstPersonController player = FindAnyObjectByType<FirstPersonController>();
            target = player != null ? player.transform : null;
            targetHealth = target != null ? target.GetComponent<Health>() : null;

            if (data == null) { Fail("EnemyController needs an EnemyData asset."); return; }
            if (agent == null) { Fail("EnemyController needs a NavMeshAgent."); return; }
            if (health == null) { Fail("EnemyController needs a Health component."); return; }
            if (target == null) { Fail("EnemyController could not find the player."); return; }
            if (bodyRenderer == null) { Fail("EnemyController needs a Renderer component."); return; }
            if (targetHealth == null) { Fail("Player needs a Health component."); return; }
            if (strikePoint == null) { Fail("EnemyController needs a strikePoint Transform."); return; }
            if (animationEvents == null) { Fail("EnemyController needs an EnemyAnimationEvents reference."); return; }

            agent.speed = data.moveSpeed;
            agent.stoppingDistance = data.stoppingDistance;
            baseColor = bodyRenderer.material.color;
        }

        private void Fail(string message)
        {
            Debug.LogError(message, this);
            enabled = false;
        }

        private void Update()
        {
            if (state == State.Dead) return;

            if (targetHealth.IsDead)
            {
                if (state != State.Idle) GoIdle();
                return;
            }

            distance = Vector3.Distance(transform.position, target.position);
            if (!agent.isOnNavMesh) return;

            switch (state)
            {
                case State.Idle:
                    UpdateIdle();
                    break;
                case State.Chase:
                    UpdateChase();
                    break;
                case State.Attack:
                    UpdateAttack();
                    break;
                default:
                    break;
            }
        }

        private void OnEnable()
        {
            if (health != null) health.Died += OnDied;
            if (animationEvents != null) animationEvents.StrikeFrame += OnStrikeFrame;
        }

        private void OnDisable()
        {
            if (health != null) health.Died -= OnDied;
            if (animationEvents != null) animationEvents.StrikeFrame -= OnStrikeFrame;
        }

        private void OnDied()
        {
            state = State.Dead;
            ResetTelegraph();
        }

        private void GoIdle()
        {
            state = State.Idle;
            agent.ResetPath();
            ResetTelegraph();
        }

        private void UpdateIdle()
        {
            if (distance <= data.detectionRange)
            {
                state = State.Chase;
            }
        }
        
        private void UpdateChase()
        {
            if (distance >= data.loseTargetRange)
            {
                GoIdle();
                return;
            }

            if (distance <= data.attackRange)
            {
                StartAttack();
                return;
            }

            RepathIfNeeded();
        }

        private void StartAttack()
        {
            state = State.Attack;
            attackPhase = AttackPhase.Windup;
            attackStartTime = Time.time;
            phaseEndTime = Time.time + data.windupTime + 0.5f;
            agent.ResetPath();

            AttackStarted?.Invoke();
        }

        private void UpdateAttack()
        {
            if (attackPhase == AttackPhase.Windup && WindupProgress < data.turnUntilWindup) FaceTarget();

            if (attackPhase == AttackPhase.Windup)
            {
                ShowTelegraph(WindupProgress);

                if (Time.time > phaseEndTime)
                {
                    Debug.LogWarning("Strike event did not arrive; check the attack clip.", this);
                    BeginRecovery();
                }
                return;
            }

            if (Time.time >= phaseEndTime)
            {
                EndAttack();
            }
        }

        private void OnStrikeFrame()
        {
            if (state != State.Attack || attackPhase != AttackPhase.Windup) return;

            BeginRecovery();
        }

        private void BeginRecovery()
        {
            Strike();
            ResetTelegraph();
            attackPhase = AttackPhase.Recovery;
            phaseEndTime = Time.time + data.recoveryTime;
        }

        private bool IsTargetInStrikeZone()
        {
            Collider[] hits = Physics.OverlapSphere(strikePoint.position, data.strikeRadius, targetMask);
            foreach (Collider hit in hits)
            {
                if (hit.GetComponentInParent<Health>() == targetHealth)
                {
                    return true;
                }
            }
            return false;
        }

        private void Strike()
        {
            if (!IsTargetInStrikeZone()) return;

            DamageResult result = targetHealth.TakeDamage(new DamageInfo(data.attackDamage * damageMultiplier, transform.position));
            if (result.killed) KilledTarget?.Invoke();
        }

        private void EndAttack()
        {
            state = State.Chase;
        }

        private void FaceTarget()
        {
            Vector3 direction = target.position - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f) return;

            Quaternion look = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, 10f * Time.deltaTime);
        }

        private void RepathIfNeeded()
        {
            if (Time.time < nextRepathTime) return;
            agent.SetDestination(target.position);
            nextRepathTime = Time.time + data.repathInterval;
        }

        private void ShowTelegraph(float progress)
        {
            bodyRenderer.material.color = Color.Lerp(baseColor, Color.red, Mathf.Clamp01(progress));
        }

        private void ResetTelegraph()
        {
            bodyRenderer.material.color = baseColor;
        }

        private void OnDrawGizmosSelected()
        {
            if (data == null) return;

            Gizmos.color = Color.orange;
            Gizmos.DrawWireSphere(transform.position, data.detectionRange);

            Gizmos.color = Color.gray;
            Gizmos.DrawWireSphere(transform.position, data.loseTargetRange);

            if (strikePoint != null)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawWireSphere(strikePoint.position, data.strikeRadius);
            }
        }
    }
}
