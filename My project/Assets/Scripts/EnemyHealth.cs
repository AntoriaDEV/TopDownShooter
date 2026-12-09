using UnityEngine;


public class EnemyHealth : MonoBehaviour
{
    [Header("Health")]
    public float maxHealth = 30f;

    private float currentHealth;
    private bool isDead;

    public bool IsDead => isDead;
    public float CurrentHealth => currentHealth;

    private void Awake()
    {
        currentHealth = maxHealth;
    }

    public void SetMaxHealth(float health)
    {
        maxHealth = Mathf.Max(1f, health);
        currentHealth = maxHealth;
        isDead = false;
    }

    public void TakeDamage(float damage, PlayerController attacker)
    {
        if (isDead || damage <= 0f)
        {
            return;
        }

        currentHealth -= damage;

        if (currentHealth <= 0f)
        {
            HandleDeath(attacker);
        }
    }

    private void HandleDeath(PlayerController attacker)
    {
        // Award this enemy's kill only once.
        isDead = true;

        if (attacker != null)
        {
            attacker.RegisterKill();
        }

        Destroy(gameObject);
    }

}