using System;
using System.Collections;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;
public class Vampire : EnemyBase
{
    [Header("Ethereal Settings")]
    [SerializeField] private float minStunTime = 2f;
    [SerializeField] private float maxStunTime = 5f;
    [SerializeField] private float stunTime;
    [SerializeField] private int canSeeLayer;
    [SerializeField] private int shiftingLayer;
    [SerializeField] private int cantSeeLayer;

    public CurrentLayer currentLayer;
    private CurrentLayer lastLayer;
    public enum CurrentLayer
    {
        Shifting,
        CantSee,
        CanSee
    }

    [Header("Stage Health Settings")]
    [SerializeField] public float healthPerStage;
    [Tooltip("Amount to increase health by each stage. Should be positive. Leave at zero if you want it to stay the same")]
    [SerializeField] private float increaseHealthPerStage;
    private float maxHealth;

    [Header("Material References")]
    [SerializeField] private Material shifting;
    [SerializeField] private Material cantSee;
    [SerializeField] private Material canSee;
    private SkinnedMeshRenderer[] cachedRenderers;

    [HideInInspector] public int currentStage;
    private int stageOne = 1;
    private int stageTwo = 2;
    private int stageThree = 3;

    public CapsuleCollider damageCollider;

    [HideInInspector] public bool isDemonHitting = false;
    [HideInInspector] public bool isExorcistHitting = false;

    public static event Action BossSpawned;

    private float stunTimer;
    private bool canStartStunTimer = true;

    [Header("If set to true, the enemy will shift if stunned continually for X amount of seconds")]
    public bool ShouldDemonShiftOnStun = false;
    public float shiftAfterSeconds;

    [Header("VFX prefabs")]
    public GameObject vfxExplosion;
    public GameObject smokeTrail;

    public event Action onVampDamage;

    private bool isTransitioning = false;
    private bool currentlyShifting = false;

    protected override void Start()
    {
        base.Start();
        damageCollider.enabled = false;
        maxHealth = healthPerStage;

        cachedRenderers = GetComponentsInChildren<SkinnedMeshRenderer>();

        currentStage = stageOne;
        SetLayerRecursively(this.gameObject, shiftingLayer);
        currentLayer = CurrentLayer.Shifting;
        ChangeMaterial(shifting);
    }

    private void OnEnable()
    {
        BossSpawned?.Invoke();
    }

    public void TakeTrapDamage(float damage)
    {
        this.health -= damage;
    }

    protected override void Update()
    {
        if (!stunnedByDemon)
        {
            isDemonHitting = false;
        }

        if (!stunnedByExorcist)
        {
            isExorcistHitting = false;
        }

        if (ShouldDemonShiftOnStun == true)
        {
            EscapeBeamShift();
        }
        if (!isTransitioning)
        {
            LayerLogic();
            StageTransitions();
        }

        base.Update();

        if (lastLayer != currentLayer)
        {
            UpdateMaterial();
            lastLayer = currentLayer;
        }
    }

    private void StageTransitions()
    {
        if (healthPerStage <= 0 && currentStage == stageOne)
        {
            isTransitioning = true;
            animator.Play("Roar");
            GameEvents.OnBossRoar?.Invoke(transform);
            StartCoroutine(TransitionToNextStage(stageTwo));
        }
        else if (healthPerStage <= 0 && currentStage == stageTwo)
        {
            isTransitioning = true;
            animator.Play("Roar");
            GameEvents.OnBossRoar?.Invoke(transform);
            StartCoroutine(TransitionToNextStage(stageThree));
        }
    }

    private void LayerLogic()
    {
        switch (currentStage)
        {
            case 1:
                if (!exorcistLaser.isLaserActive || !isExorcistHitting)
                {
                    isExorcistHitting = false;
                    SetLayerRecursively(this.gameObject, shiftingLayer);
                    currentLayer = CurrentLayer.Shifting;
                }
                break;
            case 2:
                if (!demonLaser.isLaserActive || !isDemonHitting)
                {
                    isDemonHitting = false;
                    SetLayerRecursively(this.gameObject, cantSeeLayer);
                    currentLayer = CurrentLayer.CantSee;
                }
                break;
            case 3:
                SetLayerRecursively(this.gameObject, canSeeLayer);
                currentLayer = CurrentLayer.CanSee;
                break;
        }
    }

    private IEnumerator TransitionToNextStage(int nextStage)
    {
        yield return new WaitForSeconds(2.3f);
        currentStage = nextStage;
        ResetStageHealth();

        if (currentStage == stageThree)
        {
            SetLayerRecursively(this.gameObject, canSeeLayer);
            currentLayer = CurrentLayer.CanSee;
            OnHitShiftToNewPos(GetClosestTarget());
            yield break; 
        }

        OnHitShiftToNewPos(GetClosestTarget());
        isTransitioning = false;
    }

    private void ResetStageHealth() {
        healthPerStage = maxHealth + increaseHealthPerStage;
    }
    private void ChangeMaterial(Material newMat)
    {
        if (cachedRenderers == null || cachedRenderers.Length == 0) return;
        foreach (SkinnedMeshRenderer rend in cachedRenderers)
        {
            rend.material = newMat;
        }
    }

    private void UpdateMaterial()
    {
        switch (currentLayer)
        {
            case CurrentLayer.Shifting:
                ChangeMaterial(shifting);
                break;
            case CurrentLayer.CantSee:
                ChangeMaterial(cantSee);
                break;
            case CurrentLayer.CanSee:
                ChangeMaterial(canSee);
                break;
        }
    }

    public override void AffectedByLaser()
    {
        if (stunnedByDemon)
        {
            isDemonHitting = true;
        }
        if (stunnedByExorcist)
        {
            isExorcistHitting = true;
        }

        switch (currentStage)
        {
            case 1:
                if (stunnedByExorcist)
                {
                    SetLayerRecursively(this.gameObject, canSeeLayer);
                    currentLayer = CurrentLayer.CanSee;
                }
                else
                {
                    SetLayerRecursively(this.gameObject, shiftingLayer);
                    currentLayer = CurrentLayer.Shifting;
                }
                break;
            case 2:
                if (stunnedByDemon)
                {
                    SetLayerRecursively(this.gameObject, canSeeLayer);
                    currentLayer = CurrentLayer.CanSee;
                }
                else
                {
                    SetLayerRecursively(this.gameObject, cantSeeLayer);
                    currentLayer = CurrentLayer.CantSee;
                }
                break;
            case 3:
                break;
        }
    }

    public void OnSwordSwing()
    {
        GameEvents.OnBossSwordSwing?.Invoke(transform);
    }

    public override void TakeDamage(float damage)
    {
        if (currentStage == stageOne || currentStage == stageTwo)
        {
            if (gameObject.layer == canSeeLayer)
            {
                healthPerStage -= damage;
                onVampDamage?.Invoke();
            }
            else
            {
                animator.Play("GetHit");
                Transform closestTarget = GetClosestTarget();
                if (closestTarget != null)
                {
                    OnHitShiftToNewPos(closestTarget);
                }
            }
        }
        else if (currentStage == stageThree)
        {
            base.TakeDamage(damage);
            onVampDamage?.Invoke();
        }
    }
    //Use if you want enemy to shift to a new position if the one the lasers is on it for a certain amount of time.
    private void EscapeBeamShift()
    {
        if (isExorcistHitting || isDemonHitting)
        {
            canStartStunTimer = false;
            Debug.Log("Should start timer");
            stunTimer += Time.deltaTime;
            if (stunTimer >= shiftAfterSeconds)
            {
                Transform closestTarget = GetClosestTarget();
                if (closestTarget != null)
                {
                    OnHitShiftToNewPos(closestTarget);
                }
                stunTimer = 0f;
            }
        }
        else {
            stunTimer = 0f;
            canStartStunTimer = true;
        }
    }

    public override void ResumeEnemy()
    {
        isDemonHitting = false;
        isExorcistHitting = false;

        stunnedByDemon = false;
        stunnedByExorcist = false;

        base.ResumeEnemy();
    }

    public void OnHitShiftToNewPos(Transform target)
    {
        if (currentlyShifting) return;

        Vector3 startPos = transform.position;
        currentlyShifting = true;

        Vector3 randomPOS;

        if (!TryGetValidShiftPosition(target, out randomPOS))
        {
            currentlyShifting = false;
            return;
        }

        StartCoroutine(SmokeTrailRoutine(
            new Vector3(startPos.x, startPos.y + 1f, startPos.z),
            randomPOS
        ));

        GameEvents.OnShiftSound?.Invoke(transform);
    }

    private bool TryGetValidShiftPosition(Transform target, out Vector3 validPos)
    {
        validPos = Vector3.zero;

        const int maxAttempts = 10;
        const float minDistance = 5f;
        const float maxDistance = 20f;
        const float navMeshSearchRadius = 5f;

        for (int i = 0; i < maxAttempts; i++)
        {
            float sign = Random.value > 0.5f ? 1f : -1f;
            float randomOffset = Random.Range(minDistance, maxDistance) * sign;

            Vector3 desiredPos = new Vector3(
                target.position.x + randomOffset,
                target.position.y,
                transform.position.z
            );

            if (!NavMesh.SamplePosition(
                    desiredPos,
                    out NavMeshHit hit,
                    navMeshSearchRadius,
                    NavMesh.AllAreas))
            {
                continue;
            }

            Vector3 candidatePos = hit.position;

            NavMeshPath path = new NavMeshPath();

            bool hasPath = NavMesh.CalculatePath(
                transform.position,
                candidatePos,
                NavMesh.AllAreas,
                path
            );

            if (!hasPath || path.status != NavMeshPathStatus.PathComplete)
            {
                continue;
            }

            validPos = candidatePos;
            return true;
        }

        return false;
    }
    private IEnumerator SmokeTrailRoutine(Vector3 start, Vector3 end)
    {
        GameObject smokeObj = Instantiate(smokeTrail, start, Quaternion.identity);
        ParticleSystem ps = smokeObj.GetComponent<ParticleSystem>();

        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;


        float duration = 0.1f; // Very fast
        float elapsed = 0f;

        ps.Play();

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            smokeObj.transform.position = Vector3.Lerp(start, end, t);
            yield return null;
        }

        if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            agent.Warp(end);
        }

        ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        currentlyShifting = false;
        Destroy(smokeObj, main.startLifetime.constantMax);
    }

    public void OnHitShiftToNewPos()
    {
        Transform closestTarget = GetClosestTarget();
        if (closestTarget != null)
        {
            OnHitShiftToNewPos(closestTarget);
        }
    }

    private void SetLayerRecursively(GameObject obj, int layer)
    {
        if (obj.layer == layer) return;
        obj.layer = layer;
        foreach (Transform child in obj.transform)
            SetLayerRecursively(child.gameObject, layer);
    }

    public override void Die()
    {
        if (isDead) return;
        isDead = true;

        if (isStunned) Instantiate(healthPack, this.transform.position, this.transform.rotation);

        EnemyCountDebug.instance.DecrementEnemyCount(this.gameObject.GetComponent<EnemyBase>());
        this.animator.Play("Roar");
        GameEvents.OnBossRoar?.Invoke(transform);
        agent.velocity = Vector3.zero;
        agent.isStopped = true;
        agent.ResetPath();
        agent.enabled = false;
        StartCoroutine(WaitForAnim());

    }

    public void EnableDamageCollider()
    {
        if (damageCollider != null)
            damageCollider.enabled = true;
    }

    public void DisableDamageCollider()
    {
        if (damageCollider != null)
            damageCollider.enabled = false;
    }

    private IEnumerator WaitForAnim()
    {
        yield return new WaitForSeconds(2.2f);
        DisaleEnemyCollider();
        this.GetComponent<DeathNotifier>().NotifyDied();
        this.capsuleCollider.enabled = false;
        this.agent.updatePosition = false;
        this.agent.updateRotation = false;
        this.agent.enabled = false;
        this.animator.Play("Death");
        GameEvents.OnBossDeath?.Invoke(transform);
        vfxExplosion.SetActive(true);
        StartCoroutine(DisableAnimator());
        this.enabled = false;
    }

    private IEnumerator DisableAnimator()
    {
        yield return new WaitForSeconds(2.2f);
        this.animator.enabled = false;
        playerDemon.GetComponent<GameUI>().OnWin();
    }
}