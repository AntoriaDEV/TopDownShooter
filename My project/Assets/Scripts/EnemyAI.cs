using UnityEngine;
using UnityEngine.AI;


[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(EnemyHealth))]
public class EnemyAI : MonoBehaviour
{
    [Header("Navigation")]
    public float pathUpdateInterval = 0.2f;
    public float targetSearchRadius = 2f;
    public float turnSpeed = 540f;

    [Header("Attack")]
    public float damage = 10f;
    public float attacksPerSecond = 1f;
    public float attackRange = 1.5f;
    public float attackHeight = 1f;

    [Header("Obstacle Mask (Include walls, exclude player and enemies)")]
    public LayerMask obstacleMask;

    private NavMeshAgent agent;
    private EnemyHealth health;
    private PlayerHealth player;

    private float pathTimer;
    private float attackTimer;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        health = GetComponent<EnemyHealth>();
    }

    public void Initialize(PlayerHealth target, float startingHealth, float attackDamage, float moveSpeed, float attackSpeed, float range)
    {
        player = target;

        damage = Mathf.Max(0f, attackDamage);
        attacksPerSecond = Mathf.Max(0.1f, attackSpeed);
        attackRange = Mathf.Max(0.1f, range);

        health.SetMaxHealth(startingHealth);

        agent.speed = Mathf.Max(0.1f, moveSpeed);
        agent.angularSpeed = turnSpeed;
        agent.stoppingDistance = attackRange * 0.8f;
    }

    private void Update()
    {
        if (Time.timeScale <= 0f)
        {
            return;
        }

        if (health.IsDead || player == null || player.IsDead)
        {
            StopMoving();
            return;
        }

        attackTimer = Mathf.Max(0f, attackTimer - Time.deltaTime);
        pathTimer -= Time.deltaTime;

        float distance = Vector3.Distance(transform.position, player.transform.position);

        if (distance <= attackRange && CanHitPlayer())
        {
            StopMoving();
            HandleLook();
            HandleAttack();
        }
        else
        {
            HandleMovement();
        }
    }

    private void HandleMovement()
    {
        if (!agent.enabled || !agent.isOnNavMesh)
        {
            return;
        }

        agent.isStopped = false;

        if (pathTimer > 0f)
        {
            return;
        }

        pathTimer = Mathf.Max(0.05f, pathUpdateInterval);

        NavMeshQueryFilter filter = new NavMeshQueryFilter
        {
            agentTypeID = agent.agentTypeID,
            areaMask = agent.areaMask
        };

        if (NavMesh.SamplePosition(player.transform.position, out NavMeshHit hit, targetSearchRadius, filter))
        {
            agent.SetDestination(hit.position);
        }
        else
        {
            agent.ResetPath();
        }
    }

    private void HandleLook()
    {
        Vector3 direction = player.transform.position - transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f)
        {
            return;
        }

        Quaternion targetRotation = Quaternion.LookRotation(direction);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
    }

    private bool CanHitPlayer()
    {
        Vector3 start = transform.position + Vector3.up * attackHeight;
        Vector3 end = player.transform.position + Vector3.up * attackHeight;

        // Prevent melee attacks through walls.
        return !Physics.Linecast(start, end, obstacleMask, QueryTriggerInteraction.Ignore);
    }

    private void HandleAttack()
    {
        if (attackTimer > 0f)
        {
            return;
        }

        player.TakeDamage(damage);
        attackTimer = 1f / attacksPerSecond;
    }

    private void StopMoving()
    {
        if (agent.enabled && agent.isOnNavMesh)
        {
            agent.isStopped = true;
        }
    }

}