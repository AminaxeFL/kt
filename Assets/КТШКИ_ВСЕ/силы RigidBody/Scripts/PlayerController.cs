using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class PlayerController : MonoBehaviour
{
    public Rigidbody rb;
    public Bullet bulletPrefab;
    public Transform firePoint;
    public TextMeshProUGUI hpText;

    public float moveForce = 35f;
    public float maxSpeed = 7f;
    public float jumpForce = 6.2f;
    public int maxHealth = 100;

    private int currentHealth;
    private int groundContacts;
    private float facingDirection = 1f;
    private float damageCooldown;

    private void Start()
    {
        currentHealth = maxHealth;
        rb.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;
        UpdateHealthUI();
    }

    private void Update()
    {
        if (damageCooldown > 0f)
        {
            damageCooldown -= Time.deltaTime;
        }

        float moveInput = Input.GetAxis("Horizontal");
        if (moveInput > 0.05f)
        {
            facingDirection = 1f;
        }
        else if (moveInput < -0.05f)
        {
            facingDirection = -1f;
        }

        firePoint.localPosition = new Vector3(0.75f * facingDirection, 0.1f, 0f);

        if (Input.GetButtonDown("Jump") && groundContacts > 0)
        {
            rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
        }

        if (Input.GetKeyDown(KeyCode.F) || Input.GetButtonDown("Fire1"))
        {
            Shoot();
        }
    }

    private void FixedUpdate()
    {
        float moveInput = Input.GetAxis("Horizontal");
        rb.AddForce(Vector3.right * (moveInput * moveForce), ForceMode.Force);

        Vector3 vel = rb.linearVelocity;
        if (Mathf.Abs(vel.x) > maxSpeed)
        {
            vel.x = Mathf.Sign(vel.x) * maxSpeed;
            rb.linearVelocity = vel;
        }
    }

    private void Shoot()
    {
        Bullet bullet = Instantiate(bulletPrefab, firePoint.position, Quaternion.identity);
        bullet.Launch(Vector3.right * facingDirection);
    }

    public void TakeDamage(int amount)
    {
        if (damageCooldown > 0f)
            return;

        damageCooldown = 0.6f;
        currentHealth -= amount;
        if (currentHealth < 0)
        {
            currentHealth = 0;
        }

        UpdateHealthUI();

        if (currentHealth <= 0)
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }

    private void UpdateHealthUI()
    {
        hpText.text = "HP: " + currentHealth;
    }

    private void OnCollisionEnter(Collision collision)
    {
        for (int i = 0; i < collision.contactCount; i++)
        {
            if (collision.GetContact(i).normal.y > 0.5f)
            {
                groundContacts++;
                break;
            }
        }
    }

    private void OnCollisionExit(Collision collision)
    {
        if (groundContacts > 0)
        {
            groundContacts--;
        }
    }
}
