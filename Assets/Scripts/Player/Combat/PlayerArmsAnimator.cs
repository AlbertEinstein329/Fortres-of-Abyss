namespace AbyssFirstPersonController
{
    using UnityEngine;

    [RequireComponent(typeof(Animator))]
    public class PlayerArmsAnimator : MonoBehaviour
    {
        [SerializeField] private PlayerCombatController combat;
        [SerializeField] private PlayerBlock block;

        private static readonly int WeaponTypeHash = Animator.StringToHash("WeaponType");
        private static readonly int BlockHitHash = Animator.StringToHash("BlockHit");
        private Animator animator;

        private void Awake()
        {
            animator = GetComponent<Animator>();

            if (combat == null) { Fail("PlayerArmsAnimator needs a PlayerCombatController reference."); return; }
            if (block == null) { Fail("PlayerArmsAnimator needs a PlayerBlock reference."); return; }
        }

        private void OnEnable()
        {
            // Guard against null in case Awake disabled this component due to a missing reference.
            if (combat != null)
            {
                combat.WeaponChanged += HandleWeaponChanged;
            }

            if (block != null)
            {
                block.Blocked += HandleBlocked;
            }
        }

        private void OnDisable()
        {
            if (combat != null)
            {
                combat.WeaponChanged -= HandleWeaponChanged;
            }

            if (block != null)
            {
                block.Blocked -= HandleBlocked;
            }
        }

        private void Start()
        {
            // Runs in Start so PlayerCombatController.Awake has already initialized equippedWeapon.
            if (combat.EquippedWeapon != null)
            {
                HandleWeaponChanged(combat.EquippedWeapon.Type);
            }
        }

        private void HandleWeaponChanged(WeaponType type)
        {
            animator.SetInteger(WeaponTypeHash, (int)type);
        }

        private void HandleBlocked(DamageInfo info, bool wasComplete)
        {
            // Trigger block impact feedback on both full and partial blocks so any intercepted hit feels responsive.
            animator.SetTrigger(BlockHitHash);
        }

        // Called by Animation Events on attack clips. Do not rename: clips bind to these exact names.
        public void AnimEvent_ActionHit()
        {
            if (!enabled) return;
            combat.ForwardActionHit();
        }

        public void AnimEvent_ActionEnd()
        {
            if (!enabled) return;
            combat.ForwardActionEnd();
        }

        private void Fail(string message)
        {
            Debug.LogError(message, this);
            enabled = false;
        }
    }
}