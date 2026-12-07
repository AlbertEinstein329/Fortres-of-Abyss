namespace AbyssFirstPersonController
{
    using System.Collections;
    using UnityEngine;

    public class PlayerDeathCamera : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform cameraParent;
        [SerializeField] private Transform playerCamera;
        [SerializeField] private GameObject[] hideWhileDead;

        [Header("Death Fall Settings")]
        [SerializeField, Min(0.05f)] private float fallDuration = 0.6f;
        [SerializeField] private float groundHeight = 0.25f;
        [SerializeField] private float deathRoll = 25f;
        [SerializeField] private float lookHeight = 1.2f;

        private Health health;
        private PlayerRespawn respawn;
        private Vector3 lastHitSource;
        private bool hasHitSource;
        private Vector3 standingLocalPosition;
        private Coroutine fallRoutine;

        private void Awake()
        {
            health = GetComponent<Health>();
            respawn = GetComponent<PlayerRespawn>();

            if (health == null) { Fail("PlayerDeathCamera needs a Health component."); return; }
            if (respawn == null) { Fail("PlayerDeathCamera needs a PlayerRespawn component."); return; }
            if (cameraParent == null) { Fail("PlayerDeathCamera needs a cameraParent Transform."); return; }
            if (playerCamera == null) { Fail("PlayerDeathCamera needs a playerCamera Transform."); return; }

            standingLocalPosition = cameraParent.localPosition;
        }

        private void OnEnable()
        {
            if (health != null)
            {
                health.Damaged += RememberSource;
                health.Died += OnDied;
            }

            if (respawn != null)
            {
                respawn.Respawned += OnRespawned;
            }
        }

        private void OnDisable()
        {
            if (health != null)
            {
                health.Damaged -= RememberSource;
                health.Died -= OnDied;
            }

            if (respawn != null)
            {
                respawn.Respawned -= OnRespawned;
            }
        }

        private void RememberSource(DamageInfo info)
        {
            // Health fires Damaged before Died inside TakeDamage, so the last source is always the killer.
            lastHitSource = info.sourcePosition;
            hasHitSource = true;
        }

        private void OnDied()
        {
            SetAllActive(hideWhileDead, false);

            if (fallRoutine != null)
            {
                StopCoroutine(fallRoutine);
            }

            fallRoutine = StartCoroutine(FallRoutine());
        }

        private IEnumerator FallRoutine()
        {
            Vector3 startPosition = cameraParent.localPosition;
            Vector3 endPosition = new Vector3(startPosition.x, groundHeight, startPosition.z);
            Quaternion startRotation = playerCamera.rotation;

            float elapsed = 0f;
            while (elapsed < fallDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, elapsed / fallDuration);

                cameraParent.localPosition = Vector3.Lerp(startPosition, endPosition, t);
                playerCamera.rotation = Quaternion.Slerp(startRotation, TargetRotation(), t);
                yield return null;
            }

            cameraParent.localPosition = endPosition;

            // Keep tracking the killer after hitting the ground so the player watches them grow on promotion.
            while (true)
            {
                playerCamera.rotation = TargetRotation();
                yield return null;
            }
        }

        private Quaternion TargetRotation()
        {
            Vector3 direction = transform.forward;

            if (hasHitSource)
            {
                Vector3 toAttacker = (lastHitSource + Vector3.up * lookHeight) - playerCamera.position;
                if (toAttacker.sqrMagnitude >= 0.01f)
                {
                    direction = toAttacker;
                }
            }

            return Quaternion.LookRotation(direction) * Quaternion.Euler(0f, 0f, deathRoll);
        }

        private void OnRespawned()
        {
            if (fallRoutine != null)
            {
                StopCoroutine(fallRoutine);
                fallRoutine = null;
            }

            // Restore local coordinates so FirstPersonController resumes vertical look cleanly on the next frame.
            cameraParent.localPosition = standingLocalPosition;
            playerCamera.localRotation = Quaternion.identity;

            SetAllActive(hideWhileDead, true);
            hasHitSource = false;
        }

        private void SetAllActive(GameObject[] objects, bool active)
        {
            if (objects == null) return;

            foreach (GameObject obj in objects)
            {
                if (obj == null) continue;
                obj.SetActive(active);
            }
        }

        private void Fail(string message)
        {
            Debug.LogError(message, this);
            enabled = false;
        }
    }
}