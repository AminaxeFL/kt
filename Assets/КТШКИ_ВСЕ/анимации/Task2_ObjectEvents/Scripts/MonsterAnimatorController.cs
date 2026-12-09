using UnityEngine;

public class MonsterAnimatorController : MonoBehaviour
{
    public Animator animator;

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Alpha1))
        {
            animator.SetTrigger("AttackTrigger");
        }

        if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Alpha2))
        {
            animator.SetTrigger("SpinTrigger");
        }
    }

    public void OnAttackHit()
    {
        Debug.Log("Animation Event: Attack Hit!");
    }
}
