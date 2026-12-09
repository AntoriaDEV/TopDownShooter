using UnityEngine;


public class BulletProjectile : MonoBehaviour
{
    [Header("Collision")]
    public float hitRadius = 0.12f;

    private PlayerController owner;

    private Vector3 direction;
    private LayerMask hitLayers;

    private float damage;
    private float speed;
    private float remainingLifetime;

    private bool initialized;
    private bool spent;

    public void Initialize(PlayerController bulletOwner, Vector3 travelDirection, float bulletDamage, float travelSpeed, float lifetime, LayerMask collisionLayers)
    {
        owner = bulletOwner;
        direction = travelDirection.normalized;
        damage = bulletDamage;
        speed = travelSpeed;
        remainingLifetime = lifetime;
        hitLayers = collisionLayers;

        initialized = true;
    }

    private void Update()
    {
        if (!initialized || spent || Time.timeScale <= 0f)
        {
            return;
        }

        if (remainingLifetime <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        HandleMovement();
    }

    private void HandleMovement()
    {
        float stepTime = Mathf.Min(Time.deltaTime, remainingLifetime);

        // Detect enemies or walls overlapping the bullet's starting position.
        Collider[] overlaps = Physics.OverlapSphere(transform.position, hitRadius, hitLayers, QueryTriggerInteraction.Ignore);

        foreach (Collider overlap in overlaps)
        {
            if (ShouldIgnore(overlap))
            {
                continue;
            }

            HandleHit(overlap);
            return;
        }

        float travelDistance = speed * stepTime;

        // Sweep the full travel distance so fast bullets do not skip targets.
        RaycastHit[] hits = Physics.SphereCastAll(transform.position, hitRadius, direction, travelDistance, hitLayers, QueryTriggerInteraction.Ignore);

        Collider nearestCollider = null;
        float nearestDistance = float.PositiveInfinity;

        foreach (RaycastHit hit in hits)
        {
            if (ShouldIgnore(hit.collider))
            {
                continue;
            }

            if (hit.distance < nearestDistance)
            {
                nearestDistance = hit.distance;
                nearestCollider = hit.collider;
            }
        }

        if (nearestCollider != null)
        {
            transform.position += direction * nearestDistance;
            HandleHit(nearestCollider);
            return;
        }

        transform.position += direction * travelDistance;
        remainingLifetime -= stepTime;

        if (remainingLifetime <= 0f)
        {
            Destroy(gameObject);
        }
    }

    private bool ShouldIgnore(Collider target)
    {
        if (target.transform.IsChildOf(transform))
        {
            return true;
        }

        if (owner != null && target.transform.IsChildOf(owner.transform))
        {
            return true;
        }

        EnemyHealth enemy = target.GetComponentInParent<EnemyHealth>();

        if (enemy != null && enemy.IsDead)
        {
            return true;
        }

        return false;
    }

    private void HandleHit(Collider target)
    {
        spent = true;

        EnemyHealth enemy = target.GetComponentInParent<EnemyHealth>();

        if (enemy != null)
        {
            enemy.TakeDamage(damage, owner);
        }

        // Destroy the bullet after hitting an enemy or wall.
        Destroy(gameObject);
    }

}