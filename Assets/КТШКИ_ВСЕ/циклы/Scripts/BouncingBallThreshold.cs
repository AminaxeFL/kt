using System.Collections.Generic;
using UnityEngine;

public class BouncingBallThreshold : MonoBehaviour
{
    public float speedThreshold = 2.5f;
    public Rigidbody rb;
    public Renderer ballRenderer;

    private Color defaultColor;
    private Color lowSpeedColor = new Color(0.95f, 0.25f, 0.25f, 1f);
    private bool isBelowThreshold;
    private readonly List<float> lowSpeedSamples = new List<float>();

    private void Start()
    {
        defaultColor = ballRenderer.material.color;
        rb.constraints = RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;
    }

    private void FixedUpdate()
    {
        float speed = rb.linearVelocity.magnitude;

        if (speed < speedThreshold)
        {
            if (!isBelowThreshold)
            {
                isBelowThreshold = true;
                lowSpeedSamples.Clear();
                ballRenderer.material.color = lowSpeedColor;
            }

            lowSpeedSamples.Add(Time.fixedDeltaTime);
        }
        else if (isBelowThreshold)
        {
            isBelowThreshold = false;
            ballRenderer.material.color = defaultColor;

            float totalTime = 0f;
            int index = 0;
            do
            {
                totalTime += lowSpeedSamples[index];
                index++;
            }
            while (index < lowSpeedSamples.Count);

            Debug.Log("Low speed time: " + totalTime.ToString("0.000") + " s");
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        rb.linearVelocity = new Vector3(0f, 8.5f, 0f);
    }
}
