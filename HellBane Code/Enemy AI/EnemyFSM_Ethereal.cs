using Unity.VisualScripting;
using UnityEngine;

public class EnemyFSM_Ethereal : EnemyBase
{
    [Header("Minimum stun time")]
    [SerializeField] private float minStunTime;
    [SerializeField] private float maxStunTime;
    [SerializeField] private float stunTime;

    [Header("Layers")]
    [SerializeField] private int canSeeLayer;
    [SerializeField] private int cantSeeLayer;
    private int currentLayerCache = -1;

    private bool voPlayed;

    private new void Update()
    {
        base.Update();

        if (isDead) return;
        HandleStunTimer();
    }
    public override void TakeDamage(float damage)
    {
        if (gameObject.layer == cantSeeLayer)
        {
            return;
        }
        else
        {
            base.TakeDamage(damage);
        }
    }

    public override void AffectedByLaser()
    {
        if (!canBeStunned || isDead) return;

        isStunned = true;
        if (stunTime <= 0)
        {
            stunTime += minStunTime;
        }
    }

    public override void ResumeEnemy()
    {
        base.ResumeEnemy();

        if (agent == null || !agent.enabled || !agent.isOnNavMesh)
        {
            return;
        }

        Transform target = GetClosestTarget();
        if (target != null)
        {
            this.agent.isStopped = false;
            this.agent.SetDestination(target.position);
        }
    }

    private void HandleStunTimer()
    {
        if (isStunned)
        {
            stunTime = Mathf.Clamp(stunTime + (Time.deltaTime * 2), 0, maxStunTime);

            if (!voPlayed)
            {
                GameEvents.OnDemonRvealingVO?.Invoke();
                voPlayed = true;
            }
            isStunned = false;
        }
        else
        {
            stunTime = Mathf.Max(0, stunTime - Time.deltaTime);
        }

        int targetLayer = stunTime > 0 ? canSeeLayer : cantSeeLayer;
        if (currentLayerCache != targetLayer)
        {
            SetLayerRecursively(this.gameObject, targetLayer);
            currentLayerCache = targetLayer;  
        }
    }

    private void SetLayerRecursively(GameObject obj, int layer)
    {
        obj.layer = layer;
        foreach (Transform child in obj.transform)
            SetLayerRecursively(child.gameObject, layer);
    }
}
