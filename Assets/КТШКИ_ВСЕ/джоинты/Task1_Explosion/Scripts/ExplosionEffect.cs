using System.Collections;
using UnityEngine;

public class ExplosionEffect : MonoBehaviour
{
    public SpriteRenderer explosionSprite;
    public float duration = 0.6f;
    public float explosionForce = 22f;
    public float explosionRadius = 6f;
    public LayerMask affectedLayers = ~0;

    private bool isExploding;

    private void Start()
    {
        explosionSprite.enabled = false;
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0))
        {
            TriggerExplosion();
        }
    }

    public void TriggerExplosion()
    {
        if (isExploding)
            return;

        Collider[] hits = Physics.OverlapSphere(transform.position, explosionRadius, affectedLayers);
        for (int i = 0; i < hits.Length; i++)
        {
            Rigidbody rb = hits[i].attachedRigidbody;
            if (!rb || rb.isKinematic)
                continue;

            rb.AddExplosionForce(explosionForce, transform.position, explosionRadius, 1.2f, ForceMode.Impulse);
        }

        StartCoroutine(AnimateSprite());
    }

    private IEnumerator AnimateSprite()
    {
        isExploding = true;
        explosionSprite.enabled = true;

        float elapsed = 0f;
        Color c = explosionSprite.color;
        float maxScale = explosionRadius * 1.4f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            float scale = Mathf.Lerp(0.5f, maxScale, t);
            explosionSprite.transform.localScale = Vector3.one * scale;

            c.a = Mathf.Lerp(1f, 0f, t);
            explosionSprite.color = c;
            yield return null;
        }

        explosionSprite.enabled = false;
        isExploding = false;
    }
}
