using UnityEngine;
using UnityEngine.AI;

[DefaultExecutionOrder(-200)]
[RequireComponent(typeof(CharacterController))]
public sealed class PlayerRandomSpawn : MonoBehaviour
{
    private void Start()
    {
        if (!TryPlacePlayer())
            Debug.LogError("No clear player spawn on NavMesh outside trap courtyards was found.", this);
    }

    private bool TryPlacePlayer()
    {
        var body = GetComponent<CharacterController>();
        var navMesh = NavMesh.CalculateTriangulation();
        int count = navMesh.indices.Length / 3;
        var areas = new float[count];
        float totalArea = 0f;
        for (int i = 0; i < count; i++)
        {
            int j = i * 3;
            totalArea += Vector3.Cross(navMesh.vertices[navMesh.indices[j + 1]] - navMesh.vertices[navMesh.indices[j]],
                navMesh.vertices[navMesh.indices[j + 2]] - navMesh.vertices[navMesh.indices[j]]).magnitude * 0.5f;
            areas[i] = totalArea;
        }
        if (totalArea <= 0f)
            return false;

        var traps = FindObjectsByType<TrapZone>(FindObjectsSortMode.None);
        float radius = body.radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.z);
        float height = Mathf.Max(body.height * transform.lossyScale.y, radius * 2f);
        var excluded = new Bounds[traps.Length];
        for (int i = 0; i < traps.Length; i++)
        {
            var zone = traps[i].playerSafetyZone;
            excluded[i] = zone != null ? zone.bounds : traps[i].GetComponent<Collider>().bounds;
            excluded[i].Expand(new Vector3(radius * 2f, 0f, radius * 2f));
        }

        for (int attempt = 0; attempt < 1024; attempt++)
        {
            int triangle = System.Array.BinarySearch(areas, Random.value * totalArea);
            if (triangle < 0)
                triangle = ~triangle;
            int j = Mathf.Min(triangle, count - 1) * 3;
            float u = Mathf.Sqrt(Random.value), v = Random.value;
            Vector3 candidate = (1f - u) * navMesh.vertices[navMesh.indices[j]]
                + u * (1f - v) * navMesh.vertices[navMesh.indices[j + 1]]
                + u * v * navMesh.vertices[navMesh.indices[j + 2]];
            if (!NavMesh.SamplePosition(candidate, out var hit, 0.2f, NavMesh.AllAreas))
                continue;
            bool inTrap = false;
            foreach (var bounds in excluded)
                inTrap |= hit.position.x >= bounds.min.x && hit.position.x <= bounds.max.x &&
                    hit.position.z >= bounds.min.z && hit.position.z <= bounds.max.z;
            if (inTrap)
                continue;

            Vector3 position = hit.position + Vector3.up * ((body.height * 0.5f - body.center.y)
                * transform.lossyScale.y + 0.02f);
            Vector3 center = position + transform.TransformVector(body.center);
            Vector3 extension = Vector3.up * (height * 0.5f - radius);
            bool blocked = false;
            foreach (var obstacle in Physics.OverlapCapsule(center - extension, center + extension,
                Mathf.Max(0.01f, radius - 0.02f), Physics.AllLayers, QueryTriggerInteraction.Ignore))
            {
                if (!obstacle.transform.IsChildOf(transform) &&
                    obstacle.GetComponentInParent<EnemyController>() == null)
                {
                    blocked = true;
                    break;
                }
            }
            if (blocked)
                continue;

            bool wasEnabled = body.enabled;
            body.enabled = false;
            transform.position = position;
            body.enabled = wasEnabled;
            Physics.SyncTransforms();
            return true;
        }
        return false;
    }
}
