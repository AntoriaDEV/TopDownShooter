using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;


public class EnemyHandler : MonoBehaviour
{
    [System.Serializable]
    public class EnemyType
    {
        public string enemyName = "Normal";
        public EnemyAI enemyPrefab;

        public float health = 30f;
        public float damage = 10f;
        public float moveSpeed = 3.5f;
        public float attacksPerSecond = 1f;
        public float attackRange = 1.5f;

        [Min(1)]
        public int spawnWeight = 1;
    }

    [Header("References")]
    public PlayerHealth player;

    [Header("Enemy Types")]
    public EnemyType[] enemyTypes;

    [Header("Spawning")]
    public bool spawningEnabled = true;
    public float spawnInterval = 2f;
    public int maxEnemies = 30;

    [Header("Spawn Distance From Player")]
    public float minimumSpawnDistance = 8f;
    public float maximumSpawnDistance = 18f;

    [Header("NavMesh Search")]
    public float spawnSearchRadius = 2f;
    public float playerSearchRadius = 3f;
    public float maximumHeightDifference = 3f;
    public int spawnAttempts = 20;

    [Header("Spawn Clearance")]
    public float spawnPadding = 0.2f;

    [Header("Blocking Mask (Include enemies and walls, exclude ground)")]
    public LayerMask spawnBlockingMask;

    private float spawnTimer;

    private NavMeshPath spawnPath;
    private readonly List<EnemyAI> activeEnemies = new List<EnemyAI>();

    private void Awake()
    {
        spawnPath = new NavMeshPath();
    }

    private void Update()
    {
        if (Time.timeScale <= 0f)
        {
            return;
        }

        activeEnemies.RemoveAll(enemy => enemy == null);

        if (!spawningEnabled || player == null || player.IsDead)
        {
            return;
        }

        spawnTimer -= Time.deltaTime;

        if (spawnTimer <= 0f && activeEnemies.Count < maxEnemies)
        {
            SpawnEnemy();
            spawnTimer = Mathf.Max(0.1f, spawnInterval);
        }
    }

    public void SpawnEnemy()
    {
        activeEnemies.RemoveAll(enemy => enemy == null);

        if (player == null || player.IsDead || activeEnemies.Count >= maxEnemies)
        {
            return;
        }

        EnemyType enemyType = GetRandomEnemyType();

        if (enemyType == null)
        {
            return;
        }

        NavMeshAgent prefabAgent = enemyType.enemyPrefab.GetComponent<NavMeshAgent>();

        if (prefabAgent == null)
        {
            Debug.LogError("The enemy prefab needs a NavMeshAgent.", enemyType.enemyPrefab);
            return;
        }

        if (!TryGetSpawnPosition(prefabAgent, out Vector3 spawnPosition))
        {
            return;
        }

        EnemyAI enemy = Instantiate(enemyType.enemyPrefab, spawnPosition, Quaternion.identity);

        enemy.Initialize(
            player,
            enemyType.health,
            enemyType.damage,
            enemyType.moveSpeed,
            enemyType.attacksPerSecond,
            enemyType.attackRange
        );

        activeEnemies.Add(enemy);
    }

    private bool TryGetSpawnPosition(NavMeshAgent prefabAgent, out Vector3 spawnPosition)
    {
        spawnPosition = Vector3.zero;

        NavMeshQueryFilter filter = new NavMeshQueryFilter
        {
            agentTypeID = prefabAgent.agentTypeID,
            areaMask = prefabAgent.areaMask
        };

        Vector3 playerPosition = player.transform.position;

        if (!NavMesh.SamplePosition(playerPosition, out NavMeshHit playerHit, playerSearchRadius, filter))
        {
            return false;
        }

        float minimumDistance = Mathf.Max(0f, minimumSpawnDistance);
        float maximumDistance = Mathf.Max(minimumDistance, maximumSpawnDistance);

        for (int i = 0; i < Mathf.Max(1, spawnAttempts); i++)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);

            // Distribute candidates evenly throughout the ring around the player.
            float distance = Mathf.Sqrt(Random.Range(
                minimumDistance * minimumDistance,
                maximumDistance * maximumDistance
            ));

            Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
            Vector3 candidate = playerHit.position + offset;

            if (!NavMesh.SamplePosition(candidate, out NavMeshHit spawnHit, spawnSearchRadius, filter))
            {
                continue;
            }

            // Sampling can shift the candidate, so check the final distance.
            Vector3 difference = spawnHit.position - playerPosition;
            difference.y = 0f;

            float horizontalDistance = difference.magnitude;

            if (horizontalDistance < minimumDistance || horizontalDistance > maximumDistance)
            {
                continue;
            }

            // Avoid selecting a different floor far above or below the player.
            if (Mathf.Abs(spawnHit.position.y - playerHit.position.y) > maximumHeightDifference)
            {
                continue;
            }

            if (IsSpawnBlocked(spawnHit.position, prefabAgent))
            {
                continue;
            }

            // Avoid spawning on disconnected sections of the NavMesh.
            if (!NavMesh.CalculatePath(spawnHit.position, playerHit.position, filter, spawnPath))
            {
                continue;
            }

            if (spawnPath.status != NavMeshPathStatus.PathComplete)
            {
                continue;
            }

            spawnPosition = spawnHit.position;
            return true;
        }

        return false;
    }

    private bool IsSpawnBlocked(Vector3 position, NavMeshAgent prefabAgent)
    {
        float radius = Mathf.Max(0.05f, prefabAgent.radius + spawnPadding);
        float height = Mathf.Max(prefabAgent.height, radius * 2f);

        Vector3 bottom = position + Vector3.up * (radius + 0.05f);
        Vector3 top = bottom + Vector3.up * (height - radius * 2f);

        return Physics.CheckCapsule(bottom, top, radius, spawnBlockingMask, QueryTriggerInteraction.Ignore);
    }

    private EnemyType GetRandomEnemyType()
    {
        if (enemyTypes == null)
        {
            return null;
        }

        int totalWeight = 0;

        foreach (EnemyType enemyType in enemyTypes)
        {
            if (enemyType != null && enemyType.enemyPrefab != null)
            {
                totalWeight += Mathf.Max(1, enemyType.spawnWeight);
            }
        }

        if (totalWeight == 0)
        {
            return null;
        }

        int selection = Random.Range(0, totalWeight);

        foreach (EnemyType enemyType in enemyTypes)
        {
            if (enemyType == null || enemyType.enemyPrefab == null)
            {
                continue;
            }

            selection -= Mathf.Max(1, enemyType.spawnWeight);

            if (selection < 0)
            {
                return enemyType;
            }
        }

        return null;
    }

    private void OnDrawGizmosSelected()
    {
        if (player == null)
        {
            return;
        }

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(player.transform.position, minimumSpawnDistance);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(player.transform.position, maximumSpawnDistance);
    }

}