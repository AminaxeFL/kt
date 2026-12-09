using UnityEngine;

public class MovingAnchorPlatform : MonoBehaviour
{
    public Rigidbody rb;
    public float horizontalRange = 4.5f;
    public float horizontalSpeed = 1.4f;
    public float verticalRange = 0.8f;
    public float verticalSpeed = 2.2f;

    private Vector3 startPos;

    private void Start()
    {
        startPos = rb.position;
        rb.isKinematic = true;
    }

    private void FixedUpdate()
    {
        float x = Mathf.Sin(Time.time * horizontalSpeed) * horizontalRange;
        float y = Mathf.Sin(Time.time * verticalSpeed) * verticalRange;
        rb.MovePosition(startPos + new Vector3(x, y, 0f));
    }
}
