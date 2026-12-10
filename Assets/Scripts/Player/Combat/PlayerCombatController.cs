namespace AbyssFirstPersonController
{
    using System;
    using UnityEngine;

    public class PlayerCombatController : MonoBehaviour
    {
        [Header("Combat State Machine")]
        [HideInInspector] public CombatBaseState CurrentState;
        [HideInInspector] public CombatStateFactory States;
        [HideInInspector] public FirstPersonController fpscontroller;
        [HideInInspector] public ICombatInputManager combatInput;
        [HideInInspector] public SkillProgress skillProgress;
        [HideInInspector] public bool actionFinished;
        [HideInInspector] public Stamina stamina;

        [Header("Weapon")]
        [SerializeField] private WeaponBase equippedWeapon;
        [SerializeField] private WeaponBase[] weapons;
        private PlayerMastery mastery;

        public void ForwardActionHit() => equippedWeapon.AnimEvent_ActionHit();
        public void ForwardActionEnd() => equippedWeapon.AnimEvent_ActionEnd();

        public IWeapon EquippedWeapon => equippedWeapon;
        public bool IsBlocking => equippedWeapon != null && equippedWeapon.IsBlocking;
        public bool IsCharging => CurrentState is CombatChargingState;
        public float CurrentCharge => equippedWeapon != null ? equippedWeapon.CurrentCharge : 0f;
        public event Action<HitReport> HitConfirmed;
        public event Action<WeaponType> WeaponChanged;
        public event Action ChargeFull;
        public event Action<WeaponType, bool> AttackReleased;

        public void ReportAttackReleased(WeaponType type, bool isHeavy) => AttackReleased?.Invoke(type, isHeavy);


        private void Awake()
        {
            // Fail-fast: verify the array exists and contains at least one weapon before proceeding.
            if (weapons == null || weapons.Length == 0)
            {
                Fail("No weapons assigned to PlayerCombatController.");
                return;
            }

            // Validate all slots first so no weapon gets partially initialized if a later slot is null.
            foreach (WeaponBase weapon in weapons)
            {
                if (weapon == null)
                {
                    Fail("One or more weapon slots in PlayerCombatController is empty.");
                    return;
                }
            }

            // Array.IndexOf returns -1 if equippedWeapon is null or missing from the weapons array.
            if (Array.IndexOf(weapons, equippedWeapon) == -1)
            {
                Fail("The equipped weapon is not in the weapons array.");
                return;
            }

            // Initialize every weapon now because inactive GameObjects do not run Awake/Update.
            foreach (WeaponBase weapon in weapons)
            {
                weapon.Initialize(this);
                weapon.SetVisible(weapon == equippedWeapon);
            }

            fpscontroller = GetComponent<FirstPersonController>();
            combatInput = GetComponent<ICombatInputManager>();
            skillProgress = GetComponent<SkillProgress>();
            mastery = GetComponent<PlayerMastery>();
            if (mastery == null)
            {
                Fail("PlayerCombatController needs a PlayerMastery component.");
                return;
            }

            stamina = GetComponent<Stamina>();
            if (stamina == null)
            {
                Fail("PlayerCombatController needs a Stamina component.");
                return;
            }

            States = new CombatStateFactory(this);
            CurrentState = States.Idle();
            CurrentState.EnterState();
        }

        public void TryEquip(int index)
        {
            if (index < 0 || index >= weapons.Length) return;
            if (weapons[index] == equippedWeapon) return;

            equippedWeapon.SetVisible(false);
            equippedWeapon = weapons[index];
            equippedWeapon.SetVisible(true);

            WeaponChanged?.Invoke(equippedWeapon.Type);
        }

        private void Update()
        {
            CurrentState.UpdateState();
        }

        public void OnActionFinished()
        {
            actionFinished = true;
        }

        public void ReportHit(HitReport report)
        {
            HitConfirmed?.Invoke(report);
        }

        private void OnEnable()
        {
            if (fpscontroller != null)
            {
                fpscontroller.OnPlayerDash += HandleDash;
            }
        }

        private void OnDisable()
        {
            if (fpscontroller != null)
            {
                fpscontroller.OnPlayerDash -= HandleDash;
            }
        }

        private void HandleDash()
        {
            RequestInterrupt(InterruptReason.Dash);
        }

        public void RequestInterrupt(InterruptReason reason)
        {
            CurrentState.OnInterruptRequested(reason);
        }

        public void ResetForRespawn()
        {
            equippedWeapon.TryInterrupt(InterruptReason.Death);
            actionFinished = false;
            CurrentState = States.Idle();
            CurrentState.EnterState();
        }

        public void ReportChargeFull()
        {
            ChargeFull?.Invoke();
        }

        public float GetMasteryDamageMultiplier(WeaponType type)
        {
            return mastery.GetDamageMultiplier(type.ToMasteryType());
        }

        private void Fail(string message)
        {
            Debug.LogError(message, this);
            enabled = false;
        }
    }

}