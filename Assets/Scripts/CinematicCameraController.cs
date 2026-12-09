using System.Collections.Generic;
using UnityEngine;

namespace CinematicCamera
{
    public enum CinematicLookPreset
    {
        PhotorealIMAX,
        Kodak2383,
        AnamorphicSciFi,
        BleachBypass,
        NeutralPhotoreal,
        Custom
    }

    public enum CinematicTonemapMode
    {
        AgX = 0,
        ACESFilmic = 1,
        None = 2
    }

    [ExecuteAlways]
    [RequireComponent(typeof(Camera))]
    public class CinematicCameraController : MonoBehaviour
    {
        public bool enableCinematicGrade = true;
        public bool applyInSceneView = false;
        public bool applyToAllGameCameras = true;

        public CinematicLookPreset preset = CinematicLookPreset.PhotorealIMAX;
        public CinematicTonemapMode tonemapMode = CinematicTonemapMode.AgX;

        public float exposureEV = 0.0f;
        public float temperature = 0.04f;
        public float tint = 0.0f;
        public float contrast = 1.08f;
        public float contrastPivot = 0.18f;
        public float saturation = 1.04f;
        public float vibrance = 0.14f;

        public Color lift = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        public Color gamma = new Color(1.0f, 1.0f, 1.0f, 1.0f);
        public Color gain = new Color(1.0f, 1.0f, 1.0f, 1.0f);
        public Color shadowTint = new Color(0.95f, 0.98f, 1.04f, 1.0f);
        public Color highlightTint = new Color(1.03f, 1.0f, 0.96f, 1.0f);
        public float splitBalance = 0.0f;
        public float filmEmulationStrength = 0.35f;

        public float lensDistortion = -0.05f;
        public float chromaticAberration = 0.32f;
        public float vignetteIntensity = 0.26f;
        public float vignetteSmoothness = 1.0f;

        public float halationIntensity = 0.22f;
        public float halationThreshold = 1.05f;
        public float halationSpread = 1.0f;
        public float anamorphicStreak = 0.16f;
        public Color anamorphicTint = new Color(0.45f, 0.72f, 1.0f, 1.0f);

        public float microSharpness = 0.16f;
        public float filmGrainIntensity = 0.022f;
        public float filmGrainSize = 1.25f;
        public float filmGrainResponse = 0.75f;
        public float letterboxAmount = 0.0f;

        public bool syncPhysicalCamera = false;
        public float focalLengthMm = 28.0f;
        public float apertureFStop = 2.8f;

        public float handheldSway = 0.0f;
        public float handheldSpeed = 1.1f;

        private static readonly Dictionary<Camera, CinematicCameraController> ControllersByCamera =
            new Dictionary<Camera, CinematicCameraController>();

        private static CinematicCameraController _fallbackController;

        private static readonly int ExposureEVId = Shader.PropertyToID("_ExposureEV");
        private static readonly int TemperatureId = Shader.PropertyToID("_Temperature");
        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private static readonly int ContrastId = Shader.PropertyToID("_Contrast");
        private static readonly int ContrastPivotId = Shader.PropertyToID("_ContrastPivot");
        private static readonly int SaturationId = Shader.PropertyToID("_Saturation");
        private static readonly int VibranceId = Shader.PropertyToID("_Vibrance");
        private static readonly int LiftId = Shader.PropertyToID("_Lift");
        private static readonly int GammaId = Shader.PropertyToID("_Gamma");
        private static readonly int GainId = Shader.PropertyToID("_Gain");
        private static readonly int ShadowTintId = Shader.PropertyToID("_ShadowTint");
        private static readonly int HighlightTintId = Shader.PropertyToID("_HighlightTint");
        private static readonly int SplitBalanceId = Shader.PropertyToID("_SplitBalance");
        private static readonly int TonemapModeId = Shader.PropertyToID("_TonemapMode");
        private static readonly int FilmEmulationStrengthId = Shader.PropertyToID("_FilmEmulationStrength");
        private static readonly int LensDistortionId = Shader.PropertyToID("_LensDistortion");
        private static readonly int ChromaticAberrationId = Shader.PropertyToID("_ChromaticAberration");
        private static readonly int VignetteIntensityId = Shader.PropertyToID("_VignetteIntensity");
        private static readonly int VignetteSmoothnessId = Shader.PropertyToID("_VignetteSmoothness");
        private static readonly int HalationIntensityId = Shader.PropertyToID("_HalationIntensity");
        private static readonly int HalationThresholdId = Shader.PropertyToID("_HalationThreshold");
        private static readonly int HalationSpreadId = Shader.PropertyToID("_HalationSpread");
        private static readonly int AnamorphicStreakId = Shader.PropertyToID("_AnamorphicStreak");
        private static readonly int AnamorphicTintId = Shader.PropertyToID("_AnamorphicTint");
        private static readonly int SharpnessId = Shader.PropertyToID("_Sharpness");
        private static readonly int GrainIntensityId = Shader.PropertyToID("_GrainIntensity");
        private static readonly int GrainSizeId = Shader.PropertyToID("_GrainSize");
        private static readonly int GrainResponseId = Shader.PropertyToID("_GrainResponse");
        private static readonly int LetterboxAmountId = Shader.PropertyToID("_LetterboxAmount");

        private Camera _camera;
        private CinematicLookPreset _lastAppliedPreset = CinematicLookPreset.PhotorealIMAX;
        private Quaternion _baseLocalRotation;
        private bool _hasBaseRotation;

        private void OnEnable()
        {
            _camera = GetComponent<Camera>();
            ControllersByCamera[_camera] = this;
            _fallbackController = this;
            _baseLocalRotation = transform.localRotation;
            _hasBaseRotation = true;
            _lastAppliedPreset = preset;
            ApplyPhysicalLens();
        }

        private void OnDisable()
        {
            ControllersByCamera.Remove(_camera);

            if (_fallbackController == this)
            {
                foreach (KeyValuePair<Camera, CinematicCameraController> kvp in ControllersByCamera)
                {
                    _fallbackController = kvp.Value;
                    break;
                }
            }

            if (Application.isPlaying && _hasBaseRotation && handheldSway > 0.0f)
            {
                transform.localRotation = _baseLocalRotation;
            }
        }

        private void OnValidate()
        {
            if (preset != _lastAppliedPreset)
            {
                ApplyPreset(preset);
                _lastAppliedPreset = preset;
            }

            ApplyPhysicalLens();
        }

        private void LateUpdate()
        {
            ApplyPhysicalLens();

            if (!Application.isPlaying || handheldSway <= 1e-4f)
            {
                return;
            }

            if (!_hasBaseRotation)
            {
                _baseLocalRotation = transform.localRotation;
                _hasBaseRotation = true;
            }

            float t = Time.time * handheldSpeed;
            float pitch = (Mathf.PerlinNoise(t * 0.7f, 1.3f) - 0.5f) * handheldSway * 0.85f;
            float yaw = (Mathf.PerlinNoise(3.7f, t * 0.55f) - 0.5f) * handheldSway * 1.1f;
            float roll = (Mathf.PerlinNoise(t * 0.4f, 9.1f) - 0.5f) * handheldSway * 0.45f;
            transform.localRotation = _baseLocalRotation * Quaternion.Euler(pitch, yaw, roll);
        }

        public static CinematicCameraController ResolveForCamera(Camera targetCamera, CameraType cameraType)
        {
            if (ControllersByCamera.TryGetValue(targetCamera, out CinematicCameraController direct))
            {
                return direct;
            }

            return _fallbackController;
        }

        public void ApplyPreset(CinematicLookPreset targetPreset)
        {
            switch (targetPreset)
            {
                case CinematicLookPreset.PhotorealIMAX:
                    tonemapMode = CinematicTonemapMode.AgX;
                    exposureEV = 0.0f;
                    temperature = 0.04f;
                    tint = 0.0f;
                    contrast = 1.08f;
                    contrastPivot = 0.18f;
                    saturation = 1.04f;
                    vibrance = 0.14f;
                    lift = new Color(0.0f, 0.0f, 0.0f, 0.0f);
                    gamma = Color.white;
                    gain = Color.white;
                    shadowTint = new Color(0.95f, 0.98f, 1.04f, 1.0f);
                    highlightTint = new Color(1.03f, 1.0f, 0.96f, 1.0f);
                    splitBalance = 0.0f;
                    filmEmulationStrength = 0.35f;
                    lensDistortion = -0.05f;
                    chromaticAberration = 0.32f;
                    vignetteIntensity = 0.26f;
                    vignetteSmoothness = 1.0f;
                    halationIntensity = 0.22f;
                    halationThreshold = 1.05f;
                    halationSpread = 1.0f;
                    anamorphicStreak = 0.16f;
                    anamorphicTint = new Color(0.45f, 0.72f, 1.0f, 1.0f);
                    microSharpness = 0.16f;
                    filmGrainIntensity = 0.022f;
                    filmGrainSize = 1.25f;
                    filmGrainResponse = 0.75f;
                    break;

                case CinematicLookPreset.Kodak2383:
                    tonemapMode = CinematicTonemapMode.AgX;
                    exposureEV = 0.05f;
                    temperature = 0.12f;
                    tint = -0.04f;
                    contrast = 1.15f;
                    contrastPivot = 0.18f;
                    saturation = 1.06f;
                    vibrance = 0.18f;
                    lift = new Color(-0.02f, 0.0f, 0.03f, 0.0f);
                    gamma = new Color(1.0f, 1.0f, 0.98f, 1.0f);
                    gain = new Color(1.04f, 1.01f, 0.96f, 1.0f);
                    shadowTint = new Color(0.90f, 0.99f, 1.06f, 1.0f);
                    highlightTint = new Color(1.06f, 0.99f, 0.91f, 1.0f);
                    splitBalance = -0.08f;
                    filmEmulationStrength = 0.75f;
                    lensDistortion = -0.04f;
                    chromaticAberration = 0.25f;
                    vignetteIntensity = 0.32f;
                    vignetteSmoothness = 1.1f;
                    halationIntensity = 0.38f;
                    halationThreshold = 0.95f;
                    halationSpread = 1.25f;
                    anamorphicStreak = 0.08f;
                    microSharpness = 0.12f;
                    filmGrainIntensity = 0.035f;
                    filmGrainSize = 1.35f;
                    filmGrainResponse = 0.8f;
                    break;

                case CinematicLookPreset.AnamorphicSciFi:
                    tonemapMode = CinematicTonemapMode.AgX;
                    exposureEV = 0.0f;
                    temperature = -0.10f;
                    tint = -0.05f;
                    contrast = 1.12f;
                    contrastPivot = 0.18f;
                    saturation = 0.98f;
                    vibrance = 0.22f;
                    lift = new Color(-0.01f, 0.01f, 0.04f, 0.0f);
                    gamma = Color.white;
                    gain = new Color(0.98f, 1.02f, 1.05f, 1.0f);
                    shadowTint = new Color(0.88f, 0.98f, 1.08f, 1.0f);
                    highlightTint = new Color(1.05f, 0.98f, 0.92f, 1.0f);
                    splitBalance = 0.0f;
                    filmEmulationStrength = 0.40f;
                    lensDistortion = -0.09f;
                    chromaticAberration = 0.48f;
                    vignetteIntensity = 0.35f;
                    vignetteSmoothness = 0.95f;
                    halationIntensity = 0.18f;
                    halationThreshold = 1.1f;
                    halationSpread = 1.0f;
                    anamorphicStreak = 0.55f;
                    anamorphicTint = new Color(0.35f, 0.70f, 1.0f, 1.0f);
                    microSharpness = 0.20f;
                    filmGrainIntensity = 0.020f;
                    filmGrainSize = 1.15f;
                    filmGrainResponse = 0.75f;
                    break;

                case CinematicLookPreset.BleachBypass:
                    tonemapMode = CinematicTonemapMode.ACESFilmic;
                    exposureEV = -0.05f;
                    temperature = -0.06f;
                    tint = 0.03f;
                    contrast = 1.28f;
                    contrastPivot = 0.16f;
                    saturation = 0.62f;
                    vibrance = -0.15f;
                    lift = new Color(-0.03f, -0.02f, -0.01f, 0.0f);
                    gamma = new Color(0.98f, 1.0f, 0.99f, 1.0f);
                    gain = new Color(1.05f, 1.05f, 1.04f, 1.0f);
                    shadowTint = new Color(0.92f, 0.96f, 0.99f, 1.0f);
                    highlightTint = new Color(1.02f, 1.02f, 0.98f, 1.0f);
                    splitBalance = 0.0f;
                    filmEmulationStrength = 0.45f;
                    lensDistortion = -0.04f;
                    chromaticAberration = 0.22f;
                    vignetteIntensity = 0.40f;
                    vignetteSmoothness = 0.9f;
                    halationIntensity = 0.14f;
                    halationThreshold = 1.15f;
                    anamorphicStreak = 0.10f;
                    microSharpness = 0.25f;
                    filmGrainIntensity = 0.042f;
                    filmGrainSize = 1.4f;
                    filmGrainResponse = 0.85f;
                    break;

                case CinematicLookPreset.NeutralPhotoreal:
                    tonemapMode = CinematicTonemapMode.AgX;
                    exposureEV = 0.0f;
                    temperature = 0.0f;
                    tint = 0.0f;
                    contrast = 1.0f;
                    contrastPivot = 0.18f;
                    saturation = 1.0f;
                    vibrance = 0.0f;
                    lift = new Color(0, 0, 0, 0);
                    gamma = Color.white;
                    gain = Color.white;
                    shadowTint = Color.white;
                    highlightTint = Color.white;
                    splitBalance = 0.0f;
                    filmEmulationStrength = 0.0f;
                    lensDistortion = 0.0f;
                    chromaticAberration = 0.08f;
                    vignetteIntensity = 0.12f;
                    vignetteSmoothness = 1.0f;
                    halationIntensity = 0.08f;
                    halationThreshold = 1.25f;
                    anamorphicStreak = 0.0f;
                    microSharpness = 0.10f;
                    filmGrainIntensity = 0.010f;
                    filmGrainSize = 1.1f;
                    filmGrainResponse = 0.7f;
                    break;
            }
        }

        public void ApplyToMaterial(Material material)
        {
            material.SetFloat(ExposureEVId, exposureEV);
            material.SetFloat(TemperatureId, temperature);
            material.SetFloat(TintId, tint);
            material.SetFloat(ContrastId, contrast);
            material.SetFloat(ContrastPivotId, contrastPivot);
            material.SetFloat(SaturationId, saturation);
            material.SetFloat(VibranceId, vibrance);

            material.SetColor(LiftId, lift);
            material.SetColor(GammaId, gamma);
            material.SetColor(GainId, gain);
            material.SetColor(ShadowTintId, shadowTint);
            material.SetColor(HighlightTintId, highlightTint);
            material.SetFloat(SplitBalanceId, splitBalance);

            material.SetFloat(TonemapModeId, (float)tonemapMode);
            material.SetFloat(FilmEmulationStrengthId, filmEmulationStrength);

            material.SetFloat(LensDistortionId, lensDistortion);
            material.SetFloat(ChromaticAberrationId, chromaticAberration);
            material.SetFloat(VignetteIntensityId, vignetteIntensity);
            material.SetFloat(VignetteSmoothnessId, vignetteSmoothness);

            material.SetFloat(HalationIntensityId, halationIntensity);
            material.SetFloat(HalationThresholdId, halationThreshold);
            material.SetFloat(HalationSpreadId, halationSpread);
            material.SetFloat(AnamorphicStreakId, anamorphicStreak);
            material.SetColor(AnamorphicTintId, anamorphicTint);

            material.SetFloat(SharpnessId, microSharpness);
            material.SetFloat(GrainIntensityId, filmGrainIntensity);
            material.SetFloat(GrainSizeId, filmGrainSize);
            material.SetFloat(GrainResponseId, filmGrainResponse);
            material.SetFloat(LetterboxAmountId, letterboxAmount);
        }

        private void ApplyPhysicalLens()
        {
            if (!syncPhysicalCamera)
            {
                return;
            }

            _camera.usePhysicalProperties = true;
            _camera.focalLength = focalLengthMm;
            _camera.aperture = apertureFStop;
        }
    }
}
