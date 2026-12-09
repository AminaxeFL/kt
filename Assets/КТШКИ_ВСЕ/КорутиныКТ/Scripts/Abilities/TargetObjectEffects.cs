using System.Collections;
using UnityEngine;

public class TargetObjectEffects : MonoBehaviour
{
    public Renderer targetRenderer;

    private int colorIndex;
    private Vector3 startScale;
    private Vector3 startPos;
    private Quaternion startRot;

    private void Awake()
    {
        startScale = transform.localScale;
        startPos = transform.position;
        startRot = transform.rotation;
    }

    public void ChangeColor()
    {
        Color[] colors =
        {
            new Color(0.2f, 0.75f, 0.95f),
            new Color(0.95f, 0.35f, 0.55f),
            new Color(0.95f, 0.75f, 0.2f),
            new Color(0.35f, 0.85f, 0.45f)
        };

        colorIndex = (colorIndex + 1) % colors.Length;
        targetRenderer.material.color = colors[colorIndex];
    }

    public void ScalePulse()
    {
        StopCoroutine("ScaleRoutine");
        StartCoroutine("ScaleRoutine");
    }

    public void SpinJump()
    {
        StopCoroutine("JumpRoutine");
        StartCoroutine("JumpRoutine");
    }

    private IEnumerator ScaleRoutine()
    {
        Vector3 bigScale = startScale * 1.8f;
        float t = 0f;

        while (t < 0.4f)
        {
            t += Time.deltaTime;
            transform.localScale = Vector3.Lerp(startScale, bigScale, t / 0.4f);
            yield return null;
        }

        t = 0f;
        while (t < 0.4f)
        {
            t += Time.deltaTime;
            transform.localScale = Vector3.Lerp(bigScale, startScale, t / 0.4f);
            yield return null;
        }

        transform.localScale = startScale;
    }

    private IEnumerator JumpRoutine()
    {
        float t = 0f;

        while (t < 0.9f)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / 0.9f);
            float y = Mathf.Sin(p * Mathf.PI) * 1.5f;
            transform.position = startPos + Vector3.up * y;
            transform.rotation = startRot * Quaternion.Euler(0f, 360f * p, 0f);
            yield return null;
        }

        transform.position = startPos;
        transform.rotation = startRot;
    }
}
