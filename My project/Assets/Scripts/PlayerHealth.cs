using UnityEngine;
using UnityEngine.Events;


public class PlayerHealth : MonoBehaviour
{
    [Header("Health")]
    public float maxHealth = 100f;

    [Header("References")]
    public PlayerController playerController;

    [Header("Events")]
    public UnityEvent<float> onHealthChanged = new UnityEvent<float>();
    public UnityEvent onDeath = new UnityEvent();

    private float currentHealth;
    private bool isDead;

    public float CurrentHealth => currentHealth;
    public bool IsDead => isDead;

    private void Awake()
    {
        currentHealth = Mathf.Max(1f, maxHealth);

        if (playerController == null)
        {
            playerController = GetComponent<PlayerController>();
        }
    }

    private void Start()
    {
        onHealthChanged.Invoke(currentHealth);
    }

    public void TakeDamage(float damage)
    {
        if (isDead || damage <= 0f)
        {
            return;
        }

        currentHealth = Mathf.Max(0f, currentHealth - damage);

        // Set death state before notifying listeners.
        if (currentHealth <= 0f)
        {
            isDead = true;
        }

        onHealthChanged.Invoke(currentHealth);

        if (isDead)
        {
            HandleDeath();
        }
    }

    public void Heal(float amount)
    {
        if (isDead || amount <= 0f)
        {
            return;
        }

        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        onHealthChanged.Invoke(currentHealth);
    }

    private void HandleDeath()
    {
        if (playerController != null)
        {
            playerController.enabled = false;
        }

        onDeath.Invoke();
    }

}