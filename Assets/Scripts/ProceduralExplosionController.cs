using UnityEngine;

namespace VolumetricEffects
{
    public enum ExplosionStyle
    {
        SpaceStationBurst3D = 0,
        GroundFromBottom = 1
    }

    [ExecuteAlways]
    public class ProceduralExplosionController : MonoBehaviour
    {
        public ExplosionStyle style = ExplosionStyle.SpaceStationBurst3D;
        public Material explosionMaterial;
        public Light flashLight;
        public bool autoCreateFlashLight = false;
        public float duration = 3.5f;
        public float startScale = 2.0f;
        public float maxScale = 12.0f;
        public float peakLightIntensity = 95.0f;
        public float lightRange = 28.0f;
        public Color lightColor = new Color(1.0f, 0.52f, 0.16f, 1.0f);
        public bool loop = true;
        public bool destroyOnFinish = false;
        public float progress = 0.25f;

        private static readonly int ProgressId = Shader.PropertyToID("_Progress");
        private static readonly int FromBottomId = Shader.PropertyToID("_FromBottom");

        private Material _runtimeMaterial;
        private Light _spawnedLight;
        private float _elapsed;

        private void OnEnable()
        {
            Renderer rend = GetComponent<Renderer>();
            if (Application.isPlaying)
            {
                _runtimeMaterial = new Material(explosionMaterial);
                rend.sharedMaterial = _runtimeMaterial;
            }
            else
            {
                _runtimeMaterial = rend.sharedMaterial;
            }

            if (autoCreateFlashLight)
            {
                GameObject lightGo = new GameObject("ExplosionFlashLight");
                lightGo.hideFlags = HideFlags.DontSave;
                lightGo.transform.SetParent(transform, false);
                _spawnedLight = lightGo.AddComponent<Light>();
                _spawnedLight.type = LightType.Point;
                _spawnedLight.shadows = LightShadows.None;
                flashLight = _spawnedLight;
            }

            _elapsed = progress * duration;
            ApplyState();
        }

        private void OnDisable()
        {
            if (Application.isPlaying)
            {
                Destroy(_runtimeMaterial);
            }

            if (Application.isPlaying)
            {
                Destroy(_spawnedLight.gameObject);
            }
            else
            {
                DestroyImmediate(_spawnedLight.gameObject);
            }
        }

        private void Update()
        {
            if (Application.isPlaying)
            {
                _elapsed += Time.deltaTime;
                if (_elapsed >= duration)
                {
                    if (loop)
                    {
                        _elapsed = 0.0f;
                    }
                    else
                    {
                        progress = 1.0f;
                        ApplyState();
                        if (destroyOnFinish)
                        {
                            Destroy(gameObject);
                        }
                        return;
                    }
                }

                progress = Mathf.Clamp01(_elapsed / Mathf.Max(duration, 0.01f));
            }

            ApplyState();
        }

        [ContextMenu("Apply Space Station Preset")]
        public void ApplySpaceStationPreset()
        {
            style = ExplosionStyle.SpaceStationBurst3D;
            duration = 4.0f;
            startScale = 2.5f;
            maxScale = 16.0f;
            _runtimeMaterial.SetFloat("_NoiseScale", 6.2f);
            _runtimeMaterial.SetFloat("_SpikeCount", 12.0f);
            _runtimeMaterial.SetFloat("_SpikeLength", 0.28f);
            _runtimeMaterial.SetFloat("_SpikeSharpness", 6.0f);
            _runtimeMaterial.SetFloat("_SmokeDensity", 56.0f);
            _runtimeMaterial.SetFloat("_EmissionHDR", 34.0f);
            _runtimeMaterial.SetFloat("_CreviceFireStrength", 2.0f);
            _runtimeMaterial.SetFloat("_CavityDarkening", 0.82f);
        }

        public void Trigger()
        {
            _elapsed = 0.0f;
            progress = 0.0f;
            ApplyState();
        }

        private void ApplyState()
        {
            float p = Mathf.Clamp01(progress);
            float scaleT = Mathf.Pow(p, 0.45f);
            float currentScale = Mathf.Lerp(startScale, maxScale, scaleT);
            transform.localScale = Vector3.one * currentScale;

            _runtimeMaterial.SetFloat(ProgressId, p);
            _runtimeMaterial.SetFloat(FromBottomId, style == ExplosionStyle.GroundFromBottom ? 1.0f : 0.0f);

            float flashCurve = Mathf.Exp(-p * 5.0f) * (1.0f - p);
            flashLight.transform.localPosition = (style == ExplosionStyle.GroundFromBottom) ? new Vector3(0.0f, -0.32f, 0.0f) : Vector3.zero;
            flashLight.color = lightColor;
            flashLight.range = lightRange;
            flashLight.intensity = peakLightIntensity * flashCurve;
        }
    }
}
