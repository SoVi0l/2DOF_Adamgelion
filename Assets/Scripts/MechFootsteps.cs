using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(AudioSource))]
public sealed class MechFootsteps : MonoBehaviour
{
    [SerializeField] private AudioClip[] clips;
    [Header("Distance travelled per footstep (metres)")]
    [SerializeField, Min(0.1f)] private float playerStepDistance = 2.2f;
    [SerializeField, Min(0.1f)] private float enemyWalkStepDistance = 1.33f;
    [SerializeField, Min(0.1f)] private float enemyRunStepDistance = 2.8f;
    [SerializeField, Min(0.01f)] private float minimumSpeed = 0.1f;

    private AudioSource source;
    private CharacterController playerBody;
    private PlayerController playerMovement;
    private NavMeshAgent agent;
    private EnemyController enemy;
    private EnemyHealth health;
    private EnemyAnimation animations;
    private Vector3 previousPosition;
    private float travelled;
    private bool sampledPosition, wasMoving;
    private int lastClip = -1;
    private float lastGroundedTime = float.NegativeInfinity;
    private float nextStepTime;
    private const float GroundContactGrace = 0.12f;
    private const float MinimumStepInterval = 0.22f;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        playerBody = GetComponent<CharacterController>();
        playerMovement = GetComponent<PlayerController>();
        agent = GetComponent<NavMeshAgent>();
        enemy = GetComponent<EnemyController>();
        health = GetComponent<EnemyHealth>();
        animations = GetComponent<EnemyAnimation>();
        foreach (var clip in clips)
            if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
                clip.LoadAudioData();
    }

    private void OnEnable() => sampledPosition = false;

    private bool CanWalk()
    {
        if (playerMovement != null)
        {
            if (playerBody.isGrounded) lastGroundedTime = Time.time;
            // Brief contact gaps at road seams must not restart the gait every frame.
            return playerMovement.enabled && playerBody.enabled &&
                Time.time - lastGroundedTime <= GroundContactGrace;
        }
        return enemy != null && agent != null && agent.enabled && agent.isOnNavMesh &&
            !agent.isStopped && !enemy.IsFrozen && (health == null || !health.IsDead) &&
            (animations == null || !animations.IsAttacking);
    }

    private void LateUpdate()
    {
        Vector3 position = transform.position;
        Vector3 displacement = Vector3.ProjectOnPlane(position - previousPosition, Vector3.up);
        previousPosition = position;
        if (!sampledPosition)
        {
            sampledPosition = true;
            return;
        }

        float deltaTime = Time.deltaTime;
        // Warps and random spawns must not generate a burst of footsteps.
        if (deltaTime <= 0f || !CanWalk() ||
            displacement.magnitude > Mathf.Max(1f, 30f * deltaTime) ||
            displacement.magnitude < minimumSpeed * deltaTime)
        {
            if (wasMoving) source.Stop();
            wasMoving = false;
            travelled = 0f;
            return;
        }

        float stride = enemy == null ? playerStepDistance :
            (enemy.IsChasing ? enemyRunStepDistance : enemyWalkStepDistance);
        if (enemy == null && playerMovement != null)
        {
            float speedRatio = Mathf.Clamp01(displacement.magnitude / deltaTime / Mathf.Max(.1f, playerMovement.maxSpeed));
            // Double the interval normally; blend to triple over the fastest 20%.
            stride *= Mathf.Lerp(2f, 3f, Mathf.InverseLerp(.8f, 1f, speedRatio));
        }
        travelled += displacement.magnitude;
        if ((!wasMoving || travelled >= stride) && Time.time >= nextStepTime)
        {
            PlayFootstep();
            nextStepTime = Time.time + MinimumStepInterval;
            travelled = wasMoving ? travelled % stride : 0f;
        }
        wasMoving = true;
    }

    private void PlayFootstep()
    {
        if (clips == null || clips.Length == 0) return;
        int next = Random.Range(0, clips.Length);
        if (clips.Length > 1 && next == lastClip)
            next = (next + Random.Range(1, clips.Length)) % clips.Length;
        if (clips[next] == null) return;
        lastClip = next;
        // A dedicated source needs only one voice, even across brief contact changes.
        source.clip = clips[next];
        source.Play();
    }

    private void OnDisable()
    {
        if (source != null) source.Stop();
        wasMoving = false;
        travelled = 0f;
    }
}
