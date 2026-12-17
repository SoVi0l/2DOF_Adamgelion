using System.Collections;

using UnityEngine;

using UnityEngine.AI;



[RequireComponent(typeof(NavMeshAgent))]

public class EnemyController : MonoBehaviour

{

    public Transform player;

    public float attackDistance = 2.5f;

    public float attackCooldown = 2f;

    public float trapFreezeTime = 5f;



    [Header("Patrol and pursuit")]

    [SerializeField, Min(0.1f)] private float detectionDistance = 10f;

    [SerializeField, Min(0.1f)] private float loseDistance = 12f;

    [SerializeField, Min(0.1f)] private float walkSpeed = 2f;



    private enum State { Idle, Chase }



    private NavMeshAgent agent;

    private EnemyHealth health;

    private EnemyAnimation animations;

    private BoxCollider[] trapZones;

    private NavMeshPath patrolPath;

    private State state;

    private float chaseSpeed;

    private float chaseStoppingDistance;

    private float nextPathUpdate;

    private float nextAttackTime;

    private Transform buildings;

    private Coroutine pendingHit;



    public bool IsFrozen { get; private set; }

    public bool IsChasing => state == State.Chase;

    public float DetectionDistance => detectionDistance;



    private void Awake()

    {

        agent = GetComponent<NavMeshAgent>();

        health = GetComponent<EnemyHealth>();

        animations = GetComponent<EnemyAnimation>();

        var motion = FindFirstObjectByType<PlatformMotion>();

        buildings = motion != null ? motion.Buildings : null;

        chaseSpeed = agent.speed;

        chaseStoppingDistance = agent.stoppingDistance;

        patrolPath = new NavMeshPath();

        var traps = FindObjectsByType<TrapZone>(FindObjectsSortMode.None);

        trapZones = System.Array.ConvertAll(traps, trap => trap.GetComponent<BoxCollider>());

    }



    private void Update()

    {

        if (IsFrozen || !agent.isOnNavMesh || (health != null && health.IsDead))

            return;



        if (animations != null && animations.IsAttacking)

        {

            agent.isStopped = true;

            agent.updateRotation = false;

            FacePlayer();

            return;

        }

        agent.updateRotation = true;

        if (agent.isStopped)

            agent.isStopped = false;



        float distance = player == null ? float.PositiveInfinity

            : Vector3.ProjectOnPlane(player.position - transform.position, Vector3.up).magnitude;

        float range = state == State.Chase ? Mathf.Max(detectionDistance, loseDistance) : detectionDistance;

        State next = distance <= range ? State.Chase : State.Idle;

        if (state != next)

        {

            if (state == State.Chase && next == State.Idle)
                CockpitMessages.Instance?.LostPlayer();
            if (next == State.Chase)
                CockpitMessages.Instance?.EnemyStartedChasing();
            state = next;

            agent.ResetPath();

            nextPathUpdate = 0f;

        }



        if (state == State.Chase)

            Chase(distance);

        else

            Patrol();

    }



    private void Chase(float distance)

    {

        agent.speed = chaseSpeed;

        agent.stoppingDistance = chaseStoppingDistance;

        agent.autoRepath = true;

        if (Time.time >= nextPathUpdate)

        {

            nextPathUpdate = Time.time + 0.2f;

            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };

            if (NavMesh.SamplePosition(player.position, out var target, 2f, filter))

                agent.SetDestination(target.position);

            else

                agent.ResetPath();

        }



        if (distance <= attackDistance)

        {

            agent.updateRotation = false;

            FacePlayer();

            if (Time.time >= nextAttackTime && CanHitPlayer())

                AttackPlayer();

        }

    }



    private void Patrol()

    {

        agent.speed = walkSpeed;

        agent.stoppingDistance = 0.25f;

        agent.autoRepath = false;

        if (Time.time < nextPathUpdate || agent.pathPending ||

            (agent.hasPath && agent.pathStatus == NavMeshPathStatus.PathComplete &&

                agent.remainingDistance > agent.stoppingDistance))

            return;



        nextPathUpdate = Time.time + 1f;

        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };

        for (int attempt = 0; attempt < 24; attempt++)

        {

            Vector2 offset = Random.insideUnitCircle * 18f;

            Vector3 candidate = transform.position + new Vector3(offset.x, 0f, offset.y);

            if (!NavMesh.SamplePosition(candidate, out var target, 3f, filter) ||

                Vector3.Distance(target.position, transform.position) < 3f ||

                !agent.CalculatePath(target.position, patrolPath) ||

                patrolPath.status != NavMeshPathStatus.PathComplete ||

                !IsSafePatrolRoute(patrolPath.corners))

                continue;



            if (agent.SetPath(patrolPath))

                return;

        }

    }



    private bool IsSafePatrolRoute(Vector3[] corners)

    {

        if (corners.Length < 2)

            return false;



        foreach (var zone in trapZones)

        {

            if (zone == null || !zone.enabled || !zone.gameObject.activeInHierarchy)

                continue;



            Bounds bounds = zone.bounds;

            float clearance = Mathf.Max(agent.radius, 0.8f);

            bounds.Expand(new Vector3(clearance * 2f, 0.5f, clearance * 2f));

            if (bounds.Contains(corners[corners.Length - 1]))

                return false;



            // After a trap releases the agent, allow it to walk out once.

            bool leavingTrap = bounds.Contains(corners[0]);

            for (int i = 1; i < corners.Length; i++)

            {

                if (leavingTrap)

                {

                    leavingTrap = bounds.Contains(corners[i]);

                    continue;

                }



                Vector3 segment = corners[i] - corners[i - 1];

                if (segment.sqrMagnitude > 0.0001f &&

                    bounds.IntersectRay(new Ray(corners[i - 1], segment.normalized), out float entry) &&

                    entry <= segment.magnitude)

                    return false;

            }

        }



        return true;

    }



    private void AttackPlayer()

    {

        if (player == null || !CanHitPlayer() || (animations != null && animations.IsAttacking))

            return;

        nextAttackTime = Time.time + attackCooldown;

        animations?.PlayAttack();

        if (animations != null && animations.IsAttacking)

            agent.isStopped = true;

        pendingHit = StartCoroutine(ApplyHitAtContact());

        Debug.Log("Враг атакует игрока!");

    }



    private void FacePlayer()

    {

        if (player == null) return;

        Vector3 direction = Vector3.ProjectOnPlane(player.position - transform.position, Vector3.up);

        if (direction.sqrMagnitude > 0.001f)

            transform.rotation = Quaternion.RotateTowards(transform.rotation,

                Quaternion.LookRotation(direction), 240f * Time.deltaTime);

    }



    private bool CanHitPlayer()

    {

        if (player == null) return false;

        Vector3 direction = Vector3.ProjectOnPlane(player.position - transform.position, Vector3.up);

        if (direction.magnitude > attackDistance || Vector3.Angle(transform.forward, direction) > 15f)

            return false;

        Vector3 origin = transform.position + Vector3.up * 2.5f;

        Vector3 destination = player.position + Vector3.up * 2.5f;

        foreach (var hit in Physics.RaycastAll(origin, destination - origin,

                     Vector3.Distance(origin, destination), ~0, QueryTriggerInteraction.Ignore))

            if (buildings != null && hit.transform.IsChildOf(buildings))

                return false;

        return true;

    }



    private IEnumerator ApplyHitAtContact()

    {

        yield return new WaitForSeconds(19f / 30f);

        pendingHit = null;

        if (!IsFrozen && (health == null || !health.IsDead) && CanHitPlayer())

        {

            var side = EnemyHitResponse.GetSide(player, transform.position);
            int bodyPart = EnemyHitResponse.ChooseBodyPart(side);
            player.GetComponent<PlatformMotion>()?.EnemyHit(bodyPart, side);
            CockpitMessages.Instance?.PlayerHit(bodyPart);

            player.GetComponent<PlayerImpactAudio>()?.PlayEnemyHit();
            player.GetComponent<PlayerHealth>()?.TakeDamage(15);

        }

    }



    public void FreezeInTrap()

    {

        if (!IsFrozen && agent.isOnNavMesh)

        {

            if (pendingHit != null)

            {

                StopCoroutine(pendingHit);

                pendingHit = null;

            }

            animations?.CancelAttack();

            StartCoroutine(FreezeRoutine());

        }

    }



    private IEnumerator FreezeRoutine()

    {

        IsFrozen = true;

        agent.isStopped = true;

        agent.ResetPath();

        Debug.Log($"Враг попал в ловушку! {trapFreezeTime:0.#} сек. на детонацию.");



        yield return new WaitForSeconds(trapFreezeTime);



        IsFrozen = false;

        state = State.Idle;

        nextPathUpdate = 0f;

        if (agent.isOnNavMesh)

            agent.isStopped = false;

    }

}

