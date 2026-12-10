namespace AbyssFirstPersonController
{
    using UnityEngine;

    public class CombatFeedback : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private CameraShake cameraShake;
        [SerializeField] private AudioSource audioSource;

        [Header("Audio Clips")]
        [SerializeField] private AudioClip hitClip;
        [SerializeField] private AudioClip heavyHitClip;
        [SerializeField] private AudioClip blockClip;
        [SerializeField] private AudioClip hurtClip;
        [SerializeField] private AudioClip swingClip;
        [SerializeField] private AudioClip heavySwingClip;
        [SerializeField] private AudioClip bowReleaseClip;

        [Header("Hit Stop")]
        [SerializeField, Min(0f)] private float lightHitStop = 0.04f;
        [SerializeField, Min(0f)] private float heavyHitStop = 0.08f;
        [SerializeField, Min(0f)] private float killHitStop = 0.1f;

        [Header("Camera Trauma")]
        [SerializeField, Range(0f, 1f)] private float hitTrauma = 0.15f;
        [SerializeField, Range(0f, 1f)] private float heavyTrauma = 0.3f;
        [SerializeField, Range(0f, 1f)] private float blockTrauma = 0.25f;
        [SerializeField, Range(0f, 1f)] private float hurtTrauma = 0.45f;

        private PlayerCombatController combat;
        private Health health;
        private PlayerBlock block;
        private HitStop hitStop;

        private void Awake()
        {
            combat = GetComponent<PlayerCombatController>();
            health = GetComponent<Health>();
            block = GetComponent<PlayerBlock>();
            hitStop = GetComponent<HitStop>();

            if (combat == null) { Fail("CombatFeedback needs a PlayerCombatController component."); return; }
            if (health == null) { Fail("CombatFeedback needs a Health component."); return; }
            if (block == null) { Fail("CombatFeedback needs a PlayerBlock component."); return; }
            if (hitStop == null) { Fail("CombatFeedback needs a HitStop component."); return; }
            if (cameraShake == null) { Fail("CombatFeedback needs a CameraShake reference."); return; }
            if (audioSource == null) { Fail("CombatFeedback needs an AudioSource reference."); return; }
        }

        private void OnEnable()
        {
            if (combat != null)
            {
                combat.HitConfirmed += OnHitConfirmed;
                combat.AttackReleased += OnAttackReleased;
            }
            if (health != null) health.Damaged += OnHurt;
            if (block != null) block.Blocked += OnBlocked;
        }

        private void OnDisable()
        {
            if (combat != null)
            {
                combat.HitConfirmed -= OnHitConfirmed;
                combat.AttackReleased -= OnAttackReleased;
            }
            if (health != null) health.Damaged -= OnHurt;
            if (block != null) block.Blocked -= OnBlocked;
        }

        private void OnHitConfirmed(HitReport report)
        {
            bool killedAny = false;
            if (report.targets != null)
            {
                foreach (DamageResult result in report.targets)
                {
                    if (result.killed)
                    {
                        killedAny = true;
                        break;
                    }
                }
            }

            // Instant attacks report chargeRatio = 1 for skill tracking, so check ActionKind explicitly.
            bool isHeavy = report.action != null && report.action.kind == ActionKind.Charge;

            float stopDuration = killedAny
                ? killHitStop
                : (isHeavy ? Mathf.Lerp(lightHitStop, heavyHitStop, report.chargeRatio) : lightHitStop);

            hitStop.Play(stopDuration);
            cameraShake.AddTrauma((isHeavy || killedAny) ? heavyTrauma : hitTrauma);

            AudioClip clipToPlay = (isHeavy || killedAny) && heavyHitClip != null ? heavyHitClip : hitClip;
            PlayClip(clipToPlay);
        }

        private void OnAttackReleased(WeaponType type, bool isHeavy)
        {
            if (type == WeaponType.Bow)
            {
                PlayClip(bowReleaseClip);
                return;
            }

            if (isHeavy && heavySwingClip != null)
            {
                PlayClip(heavySwingClip);
                return;
            }

            PlayClip(swingClip);
        }

        private void OnHurt(DamageInfo info)
        {
            cameraShake.AddTrauma(hurtTrauma);
            PlayClip(hurtClip);
        }

        private void OnBlocked(DamageInfo info, bool wasComplete)
        {
            cameraShake.AddTrauma(blockTrauma);
            hitStop.Play(lightHitStop);
            PlayClip(blockClip);
        }

        private void PlayClip(AudioClip clip)
        {
            if (clip == null) return;
            audioSource.pitch = Random.Range(0.92f, 1.08f);
            audioSource.PlayOneShot(clip);
        }

        private void Fail(string message)
        {
            Debug.LogError(message, this);
            enabled = false;
        }
    }
}