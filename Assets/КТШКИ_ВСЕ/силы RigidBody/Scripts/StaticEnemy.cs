using UnityEngine;

public class StaticEnemy : MonoBehaviour
{
    public Rigidbody rb;
    public Renderer enemyRenderer;
    public int contactDamage = 25;

    private bool isDead;
    private readonly Color deadColor = new Color(0.45f, 0.47f, 0.52f, 1f);

    private void Start()
    {
        rb.isKinematic = true;
    }

    public void Kill()
    {
        if (isDead)
            return;

        isDead = true;
        enemyRenderer.material.color = deadColor;
        rb.isKinematic = false;
        rb.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (isDead)
            return;

        PlayerController player = collision.gameObject.GetComponent<PlayerController>();
        if (player)
        {
            player.TakeDamage(contactDamage);
        }
    }
}
