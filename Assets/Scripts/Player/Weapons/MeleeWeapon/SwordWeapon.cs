namespace AbyssFirstPersonController
{
    using System.Collections.Generic;
    using UnityEngine;

    public class SwordWeapon : WeaponBase
    {
        [SerializeField] private CombatAction primaryAction;
        [SerializeField] private CombatAction secondaryAction;
        [SerializeField] private CombatAction skill1Action;
        [SerializeField] private CombatAction blockAction;

        [Header("Stagger")]
        [SerializeField, Range(0f, 1f)] private float staggerMinCharge = 1f;
        [SerializeField, Range(0f, 1f)] private float interruptMinCharge = 0.5f;

        private enum ChargePhase { None, Charging, Swinging }

        private static readonly int BlockingHash = Animator.StringToHash("Blocking");
        private static readonly int ChargingHash = Animator.StringToHash("Charging");
        private static readonly int ChargeRatioHash = Animator.StringToHash("ChargeRatio");

        private ChargePhase chargePhase;
        private float chargeStartTime;
        private float chargeRatio;
        private bool swingFinished;
        private float swingStartTime;

        public override WeaponType Type => WeaponType.Sword;
        public override bool IsBlocking => currentAction != null && currentAction == blockAction;
        private float ChargeProgress => Mathf.Clamp01((Time.time - chargeStartTime) / currentAction.fullChargeTime);
        private float CurrentChargeRatio => chargePhase == ChargePhase.Swinging ? chargeRatio : 1f;
        public override float CurrentCharge => chargePhase == ChargePhase.Charging ? ChargeProgress : 0f;

        private readonly HashSet<IDamageable> damageablesHit = new HashSet<IDamageable>();
        private readonly List<DamageResult> hitResults = new List<DamageResult>();

        private HitImpact Impact
        {
            get
            {
                if (chargePhase != ChargePhase.Swinging) return HitImpact.None;
                if (chargeRatio >= staggerMinCharge) return HitImpact.Stagger;
                if (chargeRatio >= interruptMinCharge) return HitImpact.Interrupt;
                return HitImpact.None;
            }
        }

        public override CombatAction GetAction(CombatSlot slot)
        {
            CombatAction action;
            switch (slot)
            {
                case CombatSlot.Block:
                    return blockAction;
                case CombatSlot.Primary:
                    action = primaryAction;                  
                    break;
                case CombatSlot.Secondary:
                    ResetChargeFull();
                    action = secondaryAction;
                    break;
                case CombatSlot.Skill1:
                    action = skill1Action;
                    break;
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(slot), slot, null);
            }
            return string.IsNullOrEmpty(action.animatorTrigger) ? null : action;
        }

        public override void BeginAction(CombatAction action, LocomotionContext context)
        {
            if (action.kind == ActionKind.Instant)
            {
                base.BeginAction(action, context);
                return;
            }

            currentAction = action;
            startContext = context;

            if (action == blockAction)
            {
                SetBlocking(true);
                return;
            }

            chargePhase = ChargePhase.Charging;
            chargeStartTime = Time.time;
            SetCharging(true);
        }

        public override ActionStatus Tick(ICombatInputManager input)
        {
            if (currentAction == null) return ActionStatus.Finished;

            return currentAction == blockAction ? TickBlock(input) : TickHeavy(input);
        }
        
        private ActionStatus TickBlock(ICombatInputManager input)
        {
            if (input.Block) return ActionStatus.Running;

            SetBlocking(false);
            currentAction = null;
            return ActionStatus.Finished;
        }

        private ActionStatus TickHeavy(ICombatInputManager input)
        {
            if (chargePhase == ChargePhase.Swinging)
            {
                if (swingFinished) return EndHeavy(ActionStatus.Finished);

                if (SwingTimeOut())
                {
                    Debug.LogWarning($"Heavy attack '{currentAction.name}' timed out: the end Animation Event never arrived.");
                    return EndHeavy(ActionStatus.Finished);
                }

                return ActionStatus.Running;
            }

            if (input.Block) return EndHeavy(ActionStatus.Cancelled);
            if (!input.SecondaryHeld)
            {
                ReleaseHeavy();
                return ActionStatus.Running;
            }

            SetChargeRatio(ChargeProgress);
            CheckChargeFull(ChargeProgress);
            return ActionStatus.Running;
        }

        private void ReleaseHeavy()
        {
            swingStartTime = Time.time;
            chargeRatio = ChargeProgress;
            chargePhase = ChargePhase.Swinging;
            swingFinished = false;

            // Exit the charge pose before base.BeginAction fires the Attack trigger.
            SetCharging(false);
            base.BeginAction(currentAction, combat.fpscontroller.currentLocomotionContext);
        }

        private ActionStatus EndHeavy(ActionStatus actionStatus)
        {
            if (actionStatus == ActionStatus.Cancelled)
            {
                SetCharging(false);
            }

            chargePhase = ChargePhase.None;
            currentAction = null;

            return actionStatus;
        }

        private void SetBlocking(bool blocking)
        {
            animator.SetBool(BlockingHash, blocking);
        }

        private void SetChargeRatio(float ratio)
        {
            animator.SetFloat(ChargeRatioHash, ratio);
        }

        private void SetCharging(bool charging)
        {
            animator.SetBool(ChargingHash, charging);

            // Reset ChargeRatio so the next heavy attack does not start on a drawn frame.
            if (!charging)
            {
                SetChargeRatio(0f);
            }
        }

        public override void AnimEvent_ActionHit()
        {
            if (currentAction == null) return;

            Vector3 center = hitOrigin.position + hitOrigin.forward * (currentAction.attackRange - currentAction.attackRadius);
            Collider[] hitColliders = Physics.OverlapSphere(center, currentAction.attackRadius, enemyMask);

            damageablesHit.Clear();
            hitResults.Clear();

            foreach (Collider hitCollider in hitColliders)
            {
                IDamageable damageable = hitCollider.GetComponentInParent<IDamageable>();
                if (damageable != null && damageablesHit.Add(damageable))
                {
                    DamageResult result = damageable.TakeDamage(new DamageInfo(CalculateDamage(), hitOrigin.position, Impact));
                    hitResults.Add(result);
                }
            }

            if (damageablesHit.Count > 0)
            {
                combat.ReportHit(new HitReport(currentAction, startContext, hitResults.ToArray(), Type, CurrentChargeRatio));
            }
        }

        public override void AnimEvent_ActionEnd()
        {
            if (chargePhase == ChargePhase.Swinging)
            {
                swingFinished = true;
                return;
            }
            base.AnimEvent_ActionEnd();
        }

        private void OnDrawGizmosSelected()
        {
            if (hitOrigin == null || primaryAction == null) return;

            float radius = currentAction != null ? currentAction.attackRadius : primaryAction.attackRadius;
            float range = currentAction != null ? currentAction.attackRange : primaryAction.attackRange;

            Vector3 gizmoCenter = hitOrigin.position + hitOrigin.forward * (range - radius);
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(gizmoCenter, radius);
        }

        private float CalculateDamage()
        {
            float chargeMultiplier = Mathf.Lerp(currentAction.minChargeDamageMultiplier, 1f, CurrentChargeRatio);
            return currentAction.attackDamage * chargeMultiplier * combat.GetMasteryDamageMultiplier(Type);
        }

        private bool SwingTimeOut()
        {
            float limit = currentAction.maxDuration / Mathf.Max(currentAction.speed, 0.01f) + 0.5f;
            return Time.time - swingStartTime >= limit;
        }

        public override bool TryInterrupt(InterruptReason reason)
        {
            if (reason != InterruptReason.Death)
            {
                if (currentAction == null || chargePhase == ChargePhase.Swinging)
                    return false;

                if (reason == InterruptReason.Dash && !currentAction.interruptibleByDash)
                {
                    return false;
                }
            }

            bool interrupted = base.TryInterrupt(reason);
            if (interrupted)
            {
                chargePhase = ChargePhase.None;
                SetBlocking(false);
                SetCharging(false);
            }

            return interrupted;
        }
    }
}
