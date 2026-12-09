using UnityEngine;

public class Bullet : MonoBehaviour
{
    public Rigidbody rb;
    public float launchForce = 18f;
    public float lifeTime = 4f;

    public void Launch(Vector3 direction)
    {
        rb.AddForce(direction.normalized * launchForce, ForceMode.Impulse);
        Destroy(gameObject, lifeTime);
    }

    private void OnCollisionEnter(Collision collision)
    {
        StaticEnemy enemy = collision.gameObject.GetComponent<StaticEnemy>();
        if (enemy)
        {
            enemy.Kill();
        }

        Destroy(gameObject);
    }
}
