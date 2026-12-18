using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class EnemyDamage : MonoBehaviour
{
    public float givenDamage;

    public UnityEvent VampireShift;

    public bool canAttack;
    private bool voPlayed;

    private void Start()
    {
        canAttack = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if ((other.CompareTag("Exorcist") || other.CompareTag("Demon")) && canAttack == true)
        {
            PlayerHealth health = other.GetComponent<PlayerHealth>();
            if (health != null)
            {
                Debug.Log("Damage given to player");
                health.TakeDamage(givenDamage);
                VampireShift?.Invoke();
            }
            if(!voPlayed&&gameObject.layer == LayerMask.NameToLayer("Etherial")&& other.CompareTag("Exorcist"))
            {
                GameEvents.OnEtherealAttackVO?.Invoke();
                voPlayed = true;
            }
            Debug.Log("Damage given to player");
            canAttack = false;
            StartCoroutine(ResetAttack());
        }
    }

    IEnumerator ResetAttack()
    {
        yield return new WaitForSeconds(1);
        canAttack = true;
    }
}
