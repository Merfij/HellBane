using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using System;

public abstract class EnemyBase : MonoBehaviour, IDamagable, IAffectedByLaser
{
    [Header("FOV")]
    public float radius;
    [Range(0, 360)] public float angle;
    public LayerMask targetMask;
    public LayerMask obstructionMask;
    protected bool canSeePlayer;

    [Header("Combat")]
    public float chaseSpeed;
    public float attackRange;
    public float health;

    [Header("References")]
    protected Animator animator;
    protected NavMeshAgent agent;
    protected CapsuleCollider capsuleCollider;
    public SphereCollider handCollider;
    public EnemyBase script;

    protected List<Transform> targets = new();
    protected EnemyState currentState;
    protected EnemyState stateBeforeStun;

    protected GameObject playerExorcist;
    protected GameObject playerDemon;
    protected ExorcistAbilities exorcistLaser;
    protected DemonAbilities demonLaser;

    public bool stunnedByDemon { get; set; }
    public bool stunnedByExorcist { get; set; }

    protected bool isStunned;
    protected bool canBeStunned = true;
    public GameObject healthPack;
    public GameObject stunVFX;
    protected bool isDead = false;
    private static readonly int AISTateHash = Animator.StringToHash("AIState");

    public event Action onDamage;

    private GameObject vfx;

    protected float baseSpeed;
    public float speedModifier = 1f;

    [Header("Death")]
    [Tooltip("If true, the enemy will self-destruct after a set time.")]
    public bool shouldSelfDestruct = false;
    public float selfDestructAfter = 10f;
    [Tooltip("How long after death the enemy object is destroyed.")]
    public float destroyAfter = 1f;
    protected virtual void Start()
    {
        playerExorcist = GameObject.FindGameObjectWithTag("Exorcist");
        playerDemon = GameObject.FindGameObjectWithTag("Demon");

        if (playerExorcist != null)
        {
            exorcistLaser = playerExorcist.GetComponent<ExorcistAbilities>();
            targets.Add(playerExorcist.transform);
        }

        if (playerDemon != null)
        {
            demonLaser = playerDemon.GetComponent<DemonAbilities>();
            targets.Add(playerDemon.transform);
        }

        animator = GetComponent<Animator>();
        if (animator == null)
            Debug.LogError("Animator component not found on " + gameObject.name);
        agent = GetComponent<NavMeshAgent>();
        if (agent == null)
            Debug.LogError("NavMeshAgent component not found on " + gameObject.name);
        capsuleCollider = GetComponent<CapsuleCollider>();
        if (capsuleCollider == null)
            Debug.LogError("CapsuleCollider component not found on " + gameObject.name);

        handCollider.enabled = false;

        agent.stoppingDistance = attackRange;
        agent.isStopped = false;

        currentState = EnemyState.Chasing;
        baseSpeed = chaseSpeed;
        agent.speed = baseSpeed * speedModifier;
    }

    protected virtual void Update()
    {
        PreventClimbing();

        Debug.Log(
        $"{name} | onMesh: {agent.isOnNavMesh}, " +
        $"enabled: {agent.enabled}, " +
        $"stopped: {agent.isStopped}, " +
        $"hasPath: {agent.hasPath}, " +
        $"pathStatus: {agent.pathStatus}, " +
        $"remaining: {agent.remainingDistance}, " +
        $"velocity: {agent.velocity}"
    );

        if (shouldSelfDestruct)
        {
            selfDestructAfter -= Time.deltaTime;
            if (selfDestructAfter <= 0f)
            {
                Die();
            }
        }

        switch (currentState)
        {
            case EnemyState.Chasing:
                animator.SetInteger(AISTateHash, 1);
                UpdateChase();
                break;

            case EnemyState.Attacking:
                animator.SetInteger(AISTateHash, 2);
                UpdateAttack();
                break;

            case EnemyState.Electrocuted:
                animator.SetInteger(AISTateHash, 3);
                UpdateInBeam();
                break;
        }

        FieldOfViewCheck();

        if (health <= 0)
            Die();

        if (!isDead && currentState == EnemyState.Electrocuted && !exorcistLaser.isLaserActive && !demonLaser.isLaserActive)
        {
            ResumeEnemy();
        }
    }

    public virtual EnemyState GetCurrentState()
    {
        return currentState;
    }

    protected virtual void UpdateInBeam()
    {
        if (agent != null)
            agent.isStopped = true;
    }

    protected virtual void UpdateChase()
    {
        agent.isStopped = false;
        //Debug.Log($"{gameObject.name} current speed: {agent.speed} | Wanted speed: {chaseSpeed}");
        Transform target = GetClosestTarget();
        if (target == null) return;

        float distanceToTarget = Vector3.Distance(transform.position, target.position);

        float slowDownDistance = 1f;
        float startSlowingDistance = attackRange + slowDownDistance;

        if (distanceToTarget <= startSlowingDistance)
        {
            float t = (distanceToTarget - attackRange) / slowDownDistance;
            float minSpeed = baseSpeed * 0.3f;
            agent.speed = Mathf.Lerp(minSpeed, baseSpeed, t) * speedModifier;
        }
        else
        {
            agent.speed = chaseSpeed * speedModifier;
        }

        agent.SetDestination(target.position);
        //Debug.Log($"Dist: {distanceToTarget} | Target: {attackRange}");
        if (distanceToTarget < attackRange)
        {
            currentState = EnemyState.Attacking;
        }
    }

    protected virtual void UpdateAttack()
    {
        agent.isStopped = true;
        agent.velocity = Vector3.zero;
        agent.ResetPath();

        Transform target = GetClosestTarget();
        if (target == null)
        {
            currentState = EnemyState.Chasing; return;
        }

        float distanceToTarget = Vector3.Distance(transform.position, target.position);

        Vector3 dir = target.position - transform.position;
        dir.y = 0;
        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            Quaternion.LookRotation(dir),
            Time.deltaTime * 5f
        );

        if (distanceToTarget > attackRange + 0.5f)
            currentState = EnemyState.Chasing; return;
    }

    protected Transform GetClosestTarget()
    {

        Transform closest = null;
        float minDist = Mathf.Infinity;

        foreach (var target in targets)
        {
            float distance = Vector3.Distance(transform.position, target.position);
            if (distance < minDist)
            {
                minDist = distance;
                closest = target;
            }
        }
        return closest;
    }

    protected void FieldOfViewCheck()
    {
        Collider[] hits = Physics.OverlapSphere(transform.position, radius, targetMask);
        canSeePlayer = false;

        if (hits.Length == 0) return;

        Vector3 dir = (hits[0].transform.position - transform.position).normalized;
        if (Vector3.Angle(transform.forward, dir) < angle / 2 &&
            !Physics.Raycast(transform.position, dir,
                Vector3.Distance(transform.position, hits[0].transform.position),
                obstructionMask))
        {
            canSeePlayer = true;
        }
    }

    public virtual void TakeDamage(float damage)
    {
        health -= damage;
        onDamage?.Invoke();
    }

    public virtual void AffectedByLaser()
    {
        if (!canBeStunned || isStunned) return;

        DisaleEnemyCollider();

        Vector3 vfxPos = transform.position;
        float upOffset = 1f;
        if (capsuleCollider != null)
        {
            upOffset = capsuleCollider.bounds.extents.y + 0.25f;
        }
        else
        {
            upOffset = 1f;
        }

        float forwardOffset = 0.1f;
        vfxPos += Vector3.up * upOffset + transform.forward * forwardOffset;

        if (stunVFX != null)
            vfx = Instantiate(stunVFX, vfxPos, Quaternion.identity, this.transform);
        else
            vfx = null;

        if (vfx != null)
            vfx.transform.localScale = Vector3.one * 0.1f;

        isStunned = true;
        stateBeforeStun = currentState;
        currentState = EnemyState.Electrocuted;
    }

    public virtual void ResumeEnemy()
    {
        if (!isStunned || isDead) return;

        Destroy(vfx);
        isStunned = false;
        agent.isStopped = false;
        currentState = stateBeforeStun;
    }

    public virtual void Die()
    {
        if (isDead) return;
        isDead = true;

        if (isStunned) Instantiate(healthPack, this.transform.position, this.transform.rotation);

        EnemyCountDebug.instance.DecrementEnemyCount(this.gameObject.GetComponent<EnemyBase>());

        DisaleEnemyCollider();
        this.GetComponent<DeathNotifier>().NotifyDied();
        this.capsuleCollider.enabled = false;
        this.agent.updatePosition = false;
        this.agent.updateRotation = false;
        this.agent.enabled = false;
        this.animator.Play("Death");
        this.enabled = false;
        Destroy(this.gameObject, destroyAfter);
    }

    public void ActivateEnemyCollider()
    {
        handCollider.enabled = true;
    }

    public void DisaleEnemyCollider()
    {
        handCollider.enabled = false;
    }

    public void ForceResetState()
    {
        currentState = EnemyState.Chasing;
        if (agent != null && agent.isActiveAndEnabled)
        {
            agent.isStopped = false;
            agent.ResetPath();
        }
    }

    protected void PreventClimbing()
    {
        foreach (var target in targets)
        {
            if (target == null) continue;

            Vector3 horizontalDiff = target.position - transform.position;
            horizontalDiff.y = 0;

            float horizontalDist = horizontalDiff.magnitude;
            float verticalDist = target.position.y - transform.position.y;

            if (horizontalDist < 2f && verticalDist > 0.5f && verticalDist < 2.0f)
            {
                CharacterController cc = target.GetComponent<CharacterController>();
                if (cc != null)
                {
                    Vector3 pushDir = horizontalDiff.normalized;
                    if (pushDir == Vector3.zero) pushDir = target.forward;

                    float pushSpeed = 6.0f;
                    cc.Move(pushDir * pushSpeed * Time.deltaTime);
                }
            }
        }
    }
}