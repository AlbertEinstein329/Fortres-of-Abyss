namespace AbyssFirstPersonController
{
    using UnityEngine;

    public class BowWeapon : WeaponBase
    {
        [SerializeField] private CombatAction drawAction;
        [SerializeField] private LayerMask hitMask;
        [SerializeField] private CombatAction chargedShotAction;

        [Header("Draw Pose")]
        [SerializeField, Min(0.01f)] private float fullDrawTime = 1f;
        [SerializeField, Range(0f, 1f)] private float minDrawDamageMultiplier = 0.25f;
        [SerializeField] private Animator bowAnimator;

        private static readonly int DrawRatioHash = Animator.StringToHash("DrawRatio");
        private static readonly int DrawingHash = Animator.StringToHash("Drawing");
        private static readonly int ReleaseHash = Animator.StringToHash("Release");

        private bool isConfigured;
        private float drawStartTime;
        private float DrawRatio => Mathf.Clamp01((Time.time - drawStartTime) / fullDrawTime);
        public override WeaponType Type => WeaponType.Bow;
        public override float CurrentCharge => currentAction != null ? DrawRatio : 0f;

        public override void Initialize(PlayerCombatController combat)
        {
            base.Initialize(combat);

            if (hitOrigin == null) Debug.LogError("BowWeapon needs a hitOrigin Transform.", this);
            if (animator == null) Debug.LogError("BowWeapon needs an Animator reference.", this);
            if (bowAnimator == null) Debug.LogError("BowWeapon needs a bowAnimator reference.", this);

            isConfigured = hitOrigin != null && animator != null && bowAnimator != null;
        }

        public override CombatAction GetAction(CombatSlot slot)
        {
            if (!isConfigured) return null;
            switch (slot)
            {
                case CombatSlot.Secondary:
                    return drawAction;
                case CombatSlot.Primary:
                case CombatSlot.Block:
                case CombatSlot.Skill1:
                    return chargedShotAction;
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(slot), slot, null);
            }
        }

        public override void BeginAction(CombatAction action, LocomotionContext context)
        {
            ResetChargeFull();
            currentAction = action;
            drawStartTime = Time.time;
            SetDrawRatio(0f);
            SetDrawing(true);
        }

        private void Update()
        {
            // Only update DrawRatio while actively drawing so this always-active weapon
            // does not overwrite Animator parameters when another weapon is equipped.
            if (!isConfigured || currentAction == null) return;

            SetDrawRatio(DrawRatio);
            CheckChargeFull(DrawRatio);
        }

        public override ActionStatus Tick(ICombatInputManager input)
        {
            if (currentAction == null) return ActionStatus.Finished;

            if (currentAction == chargedShotAction && DrawRatio < 1f) return ActionStatus.Running;
            if (currentAction == chargedShotAction) return FireArrow();

            if (input.PrimaryAttack) return FireArrow();
            if (!input.SecondaryHeld) return CancelDraw();

            return ActionStatus.Running;
        }

        private ActionStatus FireArrow()
        {
            LocomotionContext fireContext = combat.fpscontroller.currentLocomotionContext;
            float chargeRatio = DrawRatio;

            if (TryShoot(out IDamageable target))
            {
                DamageResult result = target.TakeDamage(new DamageInfo(CalculateDamage(chargeRatio), hitOrigin.position));
                combat.ReportHit(new HitReport(currentAction, fireContext, new[] { result }, Type, chargeRatio));
            }

            TriggerRelease();
            SetDrawing(false);
            ReportAttackReleased(currentAction);
            currentAction = null;
            return ActionStatus.Finished;
        }

        private float CalculateDamage(float chargeRatio)
        {
            float multiplier = Mathf.Lerp(minDrawDamageMultiplier, 1f, chargeRatio);
            return currentAction.attackDamage * multiplier;
        }

        private ActionStatus CancelDraw()
        {
            SetDrawing(false);
            currentAction = null;
            return ActionStatus.Cancelled;
        }

        private void SetDrawing(bool drawing)
        {
            if (drawing)
            {
                // Clear any stale Release trigger before entering the draw state on both Animators.
                animator.ResetTrigger(ReleaseHash);
                bowAnimator.ResetTrigger(ReleaseHash);
            }

            animator.SetBool(DrawingHash, drawing);
            bowAnimator.SetBool(DrawingHash, drawing);
        }

        private void SetDrawRatio(float ratio)
        {
            animator.SetFloat(DrawRatioHash, ratio);
            bowAnimator.SetFloat(DrawRatioHash, ratio);
        }

        private void TriggerRelease()
        {
            animator.SetTrigger(ReleaseHash);
            bowAnimator.SetTrigger(ReleaseHash);
        }

        private bool TryShoot(out IDamageable target)
        {
            target = null;
            Ray ray = new Ray(hitOrigin.position, hitOrigin.forward);
            float range = currentAction.attackRange;

            if (!Physics.Raycast(ray, out RaycastHit hit, range, hitMask))
            {
                DrawShotRay(ray, range, Color.red);
                return false;
            }

            DrawShotRay(ray, hit.distance, Color.green);
            target = hit.collider.GetComponentInParent<IDamageable>();
            return target != null;
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        private void DrawShotRay(Ray ray, float distance, Color color)
        {
            Debug.DrawRay(ray.origin, ray.direction * distance, color, 1f);
        }

        public override bool TryInterrupt(InterruptReason reason)
        {
            if (reason == InterruptReason.Dash) return false;

            bool interrupted = base.TryInterrupt(reason);
            if (interrupted)
            {
                SetDrawing(false);
            }

            return interrupted;
        }
    }
}