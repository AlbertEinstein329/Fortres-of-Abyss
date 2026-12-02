using UnityEngine;
using UnityEngine.UI;


namespace AbyssFirstPersonController
{
    public class ChargeIndicator : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerCombatController combat;
        [SerializeField] private Image background;
        [SerializeField] private Image fill;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip fullChargeClip;
        [SerializeField] private Color chargingColor;
        [SerializeField] private Color fullColor;

        private void Awake()
        {
            // Fail-fast: validate all required Inspector references before hiding the indicator.
            if (combat == null) { Fail("ChargeIndicator needs a PlayerCombatController reference."); return; }
            if (background == null) { Fail("ChargeIndicator needs a background Image reference."); return; }
            if (fill == null) { Fail("ChargeIndicator needs a fill Image reference."); return; }
            if (audioSource == null) { Fail("ChargeIndicator needs an AudioSource reference."); return; }
            if (fullChargeClip == null) { Fail("ChargeIndicator needs a fullChargeClip AudioClip reference."); return; }

            SetVisible(false);
        }
        private void OnEnable()
        {
            // Guard against null in case Awake disabled this component due to missing references.
            if (combat != null)
            {
                combat.ChargeFull += OnChargeFull;
            }
        }
        private void OnDisable()
        {
            if (combat != null)
            {
                combat.ChargeFull -= OnChargeFull;
            }
        }
        private void OnChargeFull()
        {
            audioSource.PlayOneShot(fullChargeClip);
        }

        private void Update()
        {
            float charge = combat.CurrentCharge;
            bool isCharging = charge > 0f;
            SetVisible(isCharging);
            if (!isCharging) return;

            fill.fillAmount = charge;
            fill.color = charge >= 1f ? fullColor : chargingColor;
        }

        private void SetVisible(bool visible)
        {
            background.enabled = visible;
            fill.enabled = visible;
        }

        private void Fail(string message)
        {
            Debug.LogError(message, this);
            enabled = false;
        }
    }
}