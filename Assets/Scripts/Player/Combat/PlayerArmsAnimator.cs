namespace AbyssFirstPersonController
{
    using UnityEngine;

    [RequireComponent(typeof(Animator))]
    public class PlayerArmsAnimator : MonoBehaviour
    {
        [SerializeField] private PlayerCombatController combat;
        [SerializeField] private PlayerBlock block;
        [SerializeField] private FirstPersonController locomotion;
        [SerializeField, Min(0f)] private float moveSpeedDamp = 0.1f;

        private static readonly int WeaponTypeHash = Animator.StringToHash("WeaponType");
        private static readonly int BlockHitHash = Animator.StringToHash("BlockHit");
        private static readonly int MoveSpeedHash = Animator.StringToHash("MoveSpeed");

        private Animator animator;

        private void Awake()
        {
            animator = GetComponent<Animator>();

            if (locomotion == null) { Fail("PlayerArmsAnimator needs a FirstPersonController reference."); return; }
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

        private void Update()
        {
            animator.SetFloat(MoveSpeedHash, CalculateMoveSpeed(), moveSpeedDamp, Time.deltaTime);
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

        private float CalculateMoveSpeed()
        {
            if (!locomotion.isGrounded) return 0f;

            Vector3 horizontalVelocity = locomotion.currentVelocity;
            horizontalVelocity.y = 0f;
            float speed = horizontalVelocity.magnitude;

            float walkSpeed = Mathf.Max(0.01f, locomotion.walkSpeed);

            if (speed <= walkSpeed)
            {
                return speed / walkSpeed;
            }

            float sprintRange = Mathf.Max(0.01f, locomotion.sprintSpeed - walkSpeed);
            float normalizedSpeed = 1f + (speed - walkSpeed) / sprintRange;

            return Mathf.Clamp(normalizedSpeed, 0f, 2f);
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