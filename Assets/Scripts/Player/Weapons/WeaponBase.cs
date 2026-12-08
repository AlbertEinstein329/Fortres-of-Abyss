namespace AbyssFirstPersonController
{
    using UnityEngine;

    public abstract class WeaponBase : MonoBehaviour, IWeapon
    {
        [Header("Weapon Settings")]
        [SerializeField] protected Animator animator;
        [SerializeField] protected Transform hitOrigin;
        [SerializeField] protected LayerMask enemyMask;
        [SerializeField] private GameObject[] visuals;
        private bool chargeFullReported;

        protected PlayerCombatController combat;
        protected CombatAction currentAction;
        protected LocomotionContext startContext;

        protected static readonly int SpeedHash = Animator.StringToHash("AttackSpeed");

        public abstract WeaponType Type { get; }
        public virtual bool IsBlocking => false;
        public virtual float CurrentCharge => 0f;

        public virtual void Initialize(PlayerCombatController combat)
        {
            this.combat = combat;

            // Fail-fast without silent fallback: never disable the logic GameObject by mistake.
            if (visuals == null || visuals.Length == 0)
            {
                Debug.LogError($"{name} needs at least one GameObject assigned in visuals.", this);
                return;
            }

            foreach (GameObject visual in visuals)
            {
                if (visual == null)
                {
                    Debug.LogError($"{name} has a null slot in the visuals array.", this);
                }
            }
        }

        public void SetVisible(bool visible)
        {
            if (visuals == null) return;

            foreach (GameObject visual in visuals)
            {
                if (visual != null)
                {
                    visual.SetActive(visible);
                }
            }
        }

        public abstract CombatAction GetAction(CombatSlot slot);

        public virtual void BeginAction(CombatAction action, LocomotionContext context)
        {
            startContext = context;
            currentAction = action;
            float speed = Mathf.Max(action.speed, 0.01f);
            animator.SetFloat(SpeedHash, speed);
            animator.ResetTrigger(action.animatorTrigger);
            animator.SetTrigger(action.animatorTrigger);
            ReportAttackReleased(action);
        }

        protected void ReportAttackReleased(CombatAction action)
        {
            combat.ReportAttackReleased(Type, action.kind == ActionKind.Charge);
        }

        public virtual void AnimEvent_ActionEnd()
        {
            currentAction = null;
            combat.OnActionFinished();
        }

        public virtual void AnimEvent_ActionHit()
        {
            if (currentAction == null) return;
        }

        public virtual ActionStatus Tick(ICombatInputManager input) => ActionStatus.Finished;

        public virtual bool TryInterrupt(InterruptReason reason)
        {
            if (currentAction == null) return false;

            currentAction = null;
            return true;
        }

        protected void ResetChargeFull()
        {
            chargeFullReported = false;
        }

        protected void CheckChargeFull(float progress)
        {
            if (chargeFullReported) return;
            if (progress >= 1f)
            {
                chargeFullReported = true;
                combat.ReportChargeFull();
            }
        }
    }
}