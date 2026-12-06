namespace AbyssFirstPersonController
{
    using UnityEngine;

    public class BossEncounter : MonoBehaviour
    {
        [SerializeField] private Health bossHealth;
        [SerializeField] private GameObject healthBarRoot;
        [SerializeField] private GameObject[] activateOnDeath;
        [SerializeField] private GameObject[] deactivateOnDeath;
        [SerializeField] private Health playerHealth;

        private bool started;

        private void Awake()
        {
            if (bossHealth == null) { Fail("BossEncounter needs the boss Health."); return; }
            if (healthBarRoot == null) { Fail("BossEncounter needs the health bar root."); return; }
            if (playerHealth == null) { Fail("BossEncounter needs the player Health."); return; }

            healthBarRoot.SetActive(false);
        }

        private void OnEnable()
        {
            if (bossHealth != null) bossHealth.Died += OnBossDied;
            if (playerHealth != null) playerHealth.Died += OnPlayerDied;
        }

        private void OnDisable()
        {
            if (bossHealth != null) bossHealth.Died -= OnBossDied;
            if (playerHealth != null) playerHealth.Died -= OnPlayerDied;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (started || bossHealth.IsDead) return;
            if (other.GetComponentInParent<PlayerControlLock>() == null) return;

            started = true;
            healthBarRoot.SetActive(true);
        }

        private void OnBossDied()
        {
            healthBarRoot.SetActive(false);
            SetAllActive(activateOnDeath, true);
            SetAllActive(deactivateOnDeath, false);
        }

        private void OnPlayerDied()
        {
            healthBarRoot.SetActive(false);
            started = false;
        }

        private void SetAllActive(GameObject[] objects, bool active)
        {
            if (objects == null) return;

            foreach (GameObject obj in objects)
            {
                // Skip unassigned Inspector slots so a missing reference never aborts the boss death sequence.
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