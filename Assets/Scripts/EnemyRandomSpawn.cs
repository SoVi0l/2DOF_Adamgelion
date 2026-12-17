using UnityEngine;
using UnityEngine.AI;

[DefaultExecutionOrder(-150)]
[RequireComponent(typeof(NavMeshAgent))]
public sealed class EnemyRandomSpawn : MonoBehaviour
{
    private NavMeshAgent agent;
    private Bounds[] excludedZones;
    private NavMeshTriangulation mesh;
    private float[] cumulativeAreas;
    private float totalArea;
    private float playerClearance;
    private Transform player;

    private void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        var controller = GetComponent<EnemyController>();
        player = controller.player;
        float radius = agent.radius;
        var body = GetComponent<CapsuleCollider>();
        if (body != null)
            radius = Mathf.Max(radius, body.radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.z));
        var traps = FindObjectsByType<TrapZone>(FindObjectsSortMode.None);
        excludedZones = new Bounds[traps.Length];
        for (int i = 0; i < traps.Length; i++)
        {
            var zone = traps[i].playerSafetyZone;
            Bounds bounds = zone != null ? zone.bounds : traps[i].GetComponent<Collider>().bounds;
            bounds.Expand(new Vector3(radius * 2f, 0f, radius * 2f));
            excludedZones[i] = bounds;
        }
        var playerBody = player != null ? player.GetComponent<CharacterController>() : null;
        playerClearance = radius + (playerBody != null ? playerBody.radius : 0f) + 0.25f;
        playerClearance = Mathf.Max(playerClearance, controller.DetectionDistance + 1f);
        mesh = NavMesh.CalculateTriangulation();
        cumulativeAreas = new float[mesh.indices.Length / 3];
        for (int i = 0; i < cumulativeAreas.Length; i++)
        {
            int j = i * 3;
            if ((agent.areaMask & (1 << mesh.areas[i])) != 0)
                totalArea += Vector3.Cross(mesh.vertices[mesh.indices[j + 1]] - mesh.vertices[mesh.indices[j]],
                    mesh.vertices[mesh.indices[j + 2]] - mesh.vertices[mesh.indices[j]]).magnitude * 0.5f;
            cumulativeAreas[i] = totalArea;
        }

        if (!TryPlaceEnemy())
        {
            Debug.LogError("No valid enemy spawn outside trap courtyards was found.", this);
            gameObject.SetActive(false);
        }
    }

    private bool TryPlaceEnemy()
    {
        if (totalArea <= 0f)
            return false;

        for (int attempt = 0; attempt < 512; attempt++)
        {
            float area = Random.value * totalArea;
            int triangle = System.Array.BinarySearch(cumulativeAreas, area);
            if (triangle < 0)
                triangle = ~triangle;
            triangle = Mathf.Min(triangle, cumulativeAreas.Length - 1);
            int j = triangle * 3;
            float u = Mathf.Sqrt(Random.value);
            float v = Random.value;
            Vector3 position = (1f - u) * mesh.vertices[mesh.indices[j]]
                + u * (1f - v) * mesh.vertices[mesh.indices[j + 1]]
                + u * v * mesh.vertices[mesh.indices[j + 2]];
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            if (!NavMesh.SamplePosition(position, out var hit, 0.2f, filter) || IsExcluded(hit.position))
                continue;
            if (agent.Warp(hit.position))
                return true;
        }
        return false;
    }

    private bool IsExcluded(Vector3 position)
    {
        foreach (var bounds in excludedZones)
        {
            if (position.x >= bounds.min.x && position.x <= bounds.max.x &&
                position.z >= bounds.min.z && position.z <= bounds.max.z)
                return true;
        }
        return player != null && Vector2.Distance(new Vector2(position.x, position.z),
            new Vector2(player.position.x, player.position.z)) < playerClearance;
    }
}
