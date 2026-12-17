using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(EnemyController), typeof(EnemyHealth))]
public sealed class EnemyAnimation : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [Header("Death impact")]
    [SerializeField] private AudioSource deathImpactAudio;
    [SerializeField, Range(0f, 1f)] private float deathImpactNormalizedTime = .8f;
    private bool deathImpactPlayed;
    private EnemyController controller;
    private EnemyHealth health;
    private NavMeshAgent agent;
    private bool dying;
    private bool attackQueued;
    private static readonly int Running = Animator.StringToHash("Running");
    private static readonly int Dead = Animator.StringToHash("Dead");
    private static readonly int Attack = Animator.StringToHash("Attack");
    private static readonly int AttackTag = Animator.StringToHash("Attack");

    public bool IsAttacking => attackQueued || HasAttackState();

    private bool HasAttackState()
    {
        if (animator == null || !animator.isInitialized)
            return false;
        return animator.GetCurrentAnimatorStateInfo(0).tagHash == AttackTag ||
            (animator.IsInTransition(0) &&
             animator.GetNextAnimatorStateInfo(0).tagHash == AttackTag);
    }

    private void Awake()
    {
        controller = GetComponent<EnemyController>();
        health = GetComponent<EnemyHealth>();
        agent = GetComponent<NavMeshAgent>();
        if (animator != null)
            animator.applyRootMotion = false;
    }

    private void LateUpdate()
    {
        if (animator == null)
            return;
        if (health.IsDead)
        {
            PlayDeath();
            UpdateDeathImpact();
            return;
        }
        bool attackState = HasAttackState();
        if (attackState)
            attackQueued = false;
        animator.SetBool(Running, controller.IsChasing);
        animator.speed = controller.IsFrozen || !agent.isOnNavMesh ? 0f :
            (attackQueued || attackState || agent.velocity.sqrMagnitude >= 0.01f ? 1f : 0f);
    }

    public void PlayAttack()
    {
        if (animator == null || dying || health.IsDead || controller.IsFrozen || IsAttacking)
            return;
        attackQueued = true;
        animator.speed = 1f;
        animator.ResetTrigger(Attack);
        animator.SetTrigger(Attack);
    }

    public void CancelAttack()
    {
        if (animator == null || dying)
            return;
        bool wasAttacking = IsAttacking;
        attackQueued = false;
        animator.ResetTrigger(Attack);
        if (wasAttacking)
        {
            animator.Play(controller.IsChasing ? "Run" : "Walk", 0, 0f);
            animator.Update(0f);
        }
    }

    private void UpdateDeathImpact()
    {
        if (deathImpactPlayed || deathImpactAudio == null) return;
        var state = animator.GetCurrentAnimatorStateInfo(0);
        if (state.shortNameHash != Animator.StringToHash("Death") ||
            state.normalizedTime < deathImpactNormalizedTime) return;
        deathImpactPlayed = true;
        deathImpactAudio.Play();
    }

    public void PlayDeath()
    {
        if (dying || animator == null)
            return;
        dying = true;
        attackQueued = false;
        animator.ResetTrigger(Attack);
        controller.StopAllCoroutines();
        controller.enabled = false;
        if (agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }
        agent.enabled = false;
        foreach (var collider in GetComponentsInChildren<Collider>())
            collider.enabled = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.speed = 1f;
        animator.SetTrigger(Dead);
    }
}
