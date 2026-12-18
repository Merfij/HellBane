using System.Collections;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.AI;

public class EnemyFSM_Shifting_New : EnemyBase
{
    private bool laserVoPlayed;
    private bool shootVoPlayed;

    public GameObject shifterTrail;
    private bool currentlyShifting = false;
    public override void TakeDamage(float damage)
    {
        if (isStunned == false)
        {
            Transform closestTarget = GetClosestTarget();
            OnHitShiftToNewPos(closestTarget);
            if (!shootVoPlayed)
            {
                GameEvents.OnShootShiftingVO?.Invoke();
                shootVoPlayed = true;
            }
        }
        else base.TakeDamage(damage);
    }

    public override void AffectedByLaser()
    {
        base.AffectedByLaser();
        if (!laserVoPlayed)
        {
            GameEvents.OnExorcistStunningVO?.Invoke();
            laserVoPlayed = true;
        }
    }

    public void OnHitShiftToNewPos(Transform target)
    {
        if (currentlyShifting) return;

        Vector3 startPos = transform.position;
        currentlyShifting = true;

        float sign = (Random.value > 0.5f) ? 1f : -1f;
        float randomfloat = Random.Range(5f, 20f) * sign;

        Vector3 desiredPos = new Vector3(
            target.position.x + randomfloat,
            target.position.y,
            transform.position.z
        );

        if (NavMesh.SamplePosition(desiredPos, out NavMeshHit hit, 5f, NavMesh.AllAreas))
        {
            Vector3 navMeshPos = hit.position;

            StartCoroutine(SmokeTrailRoutine(
                new Vector3(startPos.x, startPos.y + 1f, startPos.z),
                navMeshPos
            ));

            GameEvents.OnShiftSound?.Invoke(transform);
        }
        else
        {
            currentlyShifting = false;
        }
    }

    private IEnumerator SmokeTrailRoutine(Vector3 start, Vector3 end)
    {
        GameObject smokeObj = Instantiate(shifterTrail, start, Quaternion.identity);
        ParticleSystem ps = smokeObj.GetComponent<ParticleSystem>();

        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;


        float duration = 0.1f;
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

}
