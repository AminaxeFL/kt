using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace CinematicCamera
{
    [Serializable]
    public class CinematicCameraBehaviour : PlayableBehaviour
    {
        public bool enableCinematicGrade = true;
        public CinematicTonemapMode tonemapMode = CinematicTonemapMode.AgX;

        public float exposureEV = 0.0f;
        public float temperature = 0.04f;
        public float tint = 0.0f;
        public float contrast = 1.08f;
        public float contrastPivot = 0.18f;
        public float saturation = 1.04f;
        public float vibrance = 0.14f;

        public Color lift = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        public Color gamma = Color.white;
        public Color gain = Color.white;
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

        public float focalLengthMm = 28.0f;
        public float apertureFStop = 2.8f;

        public void CopyFrom(CinematicCameraController controller)
        {
            enableCinematicGrade = controller.enableCinematicGrade;
            tonemapMode = controller.tonemapMode;
            exposureEV = controller.exposureEV;
            temperature = controller.temperature;
            tint = controller.tint;
            contrast = controller.contrast;
            contrastPivot = controller.contrastPivot;
            saturation = controller.saturation;
            vibrance = controller.vibrance;
            lift = controller.lift;
            gamma = controller.gamma;
            gain = controller.gain;
            shadowTint = controller.shadowTint;
            highlightTint = controller.highlightTint;
            splitBalance = controller.splitBalance;
            filmEmulationStrength = controller.filmEmulationStrength;
            lensDistortion = controller.lensDistortion;
            chromaticAberration = controller.chromaticAberration;
            vignetteIntensity = controller.vignetteIntensity;
            vignetteSmoothness = controller.vignetteSmoothness;
            halationIntensity = controller.halationIntensity;
            halationThreshold = controller.halationThreshold;
            halationSpread = controller.halationSpread;
            anamorphicStreak = controller.anamorphicStreak;
            anamorphicTint = controller.anamorphicTint;
            microSharpness = controller.microSharpness;
            filmGrainIntensity = controller.filmGrainIntensity;
            filmGrainSize = controller.filmGrainSize;
            filmGrainResponse = controller.filmGrainResponse;
            letterboxAmount = controller.letterboxAmount;
            focalLengthMm = controller.focalLengthMm;
            apertureFStop = controller.apertureFStop;
        }

        public void ApplyTo(CinematicCameraController controller)
        {
            controller.enableCinematicGrade = enableCinematicGrade;
            controller.tonemapMode = tonemapMode;
            controller.preset = CinematicLookPreset.Custom;
            controller.exposureEV = exposureEV;
            controller.temperature = temperature;
            controller.tint = tint;
            controller.contrast = contrast;
            controller.contrastPivot = contrastPivot;
            controller.saturation = saturation;
            controller.vibrance = vibrance;
            controller.lift = lift;
            controller.gamma = gamma;
            controller.gain = gain;
            controller.shadowTint = shadowTint;
            controller.highlightTint = highlightTint;
            controller.splitBalance = splitBalance;
            controller.filmEmulationStrength = filmEmulationStrength;
            controller.lensDistortion = lensDistortion;
            controller.chromaticAberration = chromaticAberration;
            controller.vignetteIntensity = vignetteIntensity;
            controller.vignetteSmoothness = vignetteSmoothness;
            controller.halationIntensity = halationIntensity;
            controller.halationThreshold = halationThreshold;
            controller.halationSpread = halationSpread;
            controller.anamorphicStreak = anamorphicStreak;
            controller.anamorphicTint = anamorphicTint;
            controller.microSharpness = microSharpness;
            controller.filmGrainIntensity = filmGrainIntensity;
            controller.filmGrainSize = filmGrainSize;
            controller.filmGrainResponse = filmGrainResponse;
            controller.letterboxAmount = letterboxAmount;
            controller.focalLengthMm = focalLengthMm;
            controller.apertureFStop = apertureFStop;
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
                    lift = Color.clear;
                    gamma = Color.white;
                    gain = Color.white;
                    shadowTint = Color.white;
                    highlightTint = Color.white;
                    splitBalance = 0.0f;
                    filmEmulationStrength = 0.0f;
                    lensDistortion = 0.0f;
                    chromaticAberration = 0.0f;
                    vignetteIntensity = 0.0f;
                    vignetteSmoothness = 1.0f;
                    halationIntensity = 0.0f;
                    halationThreshold = 1.2f;
                    halationSpread = 1.0f;
                    anamorphicStreak = 0.0f;
                    microSharpness = 0.0f;
                    filmGrainIntensity = 0.0f;
                    break;
            }
        }
    }

    public class CinematicCameraMixerBehaviour : PlayableBehaviour
    {
        private CinematicCameraController _boundController;
        private CinematicCameraBehaviour _defaultState = new CinematicCameraBehaviour();
        private CinematicLookPreset _defaultPreset;
        private bool _firstFrameHappened;

        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            CinematicCameraController controller = playerData as CinematicCameraController;

            if (!_firstFrameHappened)
            {
                _boundController = controller;
                _defaultState.CopyFrom(controller);
                _defaultPreset = controller.preset;
                _firstFrameHappened = true;
            }

            int inputCount = playable.GetInputCount();
            float totalWeight = 0.0f;
            float highestWeight = 0.0f;

            CinematicTonemapMode dominantTonemap = _defaultState.tonemapMode;
            bool dominantEnable = _defaultState.enableCinematicGrade;

            float exposureEV = 0.0f;
            float temperature = 0.0f;
            float tint = 0.0f;
            float contrast = 0.0f;
            float contrastPivot = 0.0f;
            float saturation = 0.0f;
            float vibrance = 0.0f;
            Color lift = Color.clear;
            Color gamma = Color.clear;
            Color gain = Color.clear;
            Color shadowTint = Color.clear;
            Color highlightTint = Color.clear;
            float splitBalance = 0.0f;
            float filmEmulationStrength = 0.0f;
            float lensDistortion = 0.0f;
            float chromaticAberration = 0.0f;
            float vignetteIntensity = 0.0f;
            float vignetteSmoothness = 0.0f;
            float halationIntensity = 0.0f;
            float halationThreshold = 0.0f;
            float halationSpread = 0.0f;
            float anamorphicStreak = 0.0f;
            Color anamorphicTint = Color.clear;
            float microSharpness = 0.0f;
            float filmGrainIntensity = 0.0f;
            float filmGrainSize = 0.0f;
            float filmGrainResponse = 0.0f;
            float letterboxAmount = 0.0f;
            float focalLengthMm = 0.0f;
            float apertureFStop = 0.0f;

            for (int i = 0; i < inputCount; i++)
            {
                float weight = playable.GetInputWeight(i);
                if (weight <= 0.0f)
                {
                    continue;
                }

                ScriptPlayable<CinematicCameraBehaviour> inputPlayable = (ScriptPlayable<CinematicCameraBehaviour>)playable.GetInput(i);
                CinematicCameraBehaviour input = inputPlayable.GetBehaviour();

                totalWeight += weight;
                if (weight > highestWeight)
                {
                    highestWeight = weight;
                    dominantTonemap = input.tonemapMode;
                    dominantEnable = input.enableCinematicGrade;
                }

                exposureEV += input.exposureEV * weight;
                temperature += input.temperature * weight;
                tint += input.tint * weight;
                contrast += input.contrast * weight;
                contrastPivot += input.contrastPivot * weight;
                saturation += input.saturation * weight;
                vibrance += input.vibrance * weight;
                lift += input.lift * weight;
                gamma += input.gamma * weight;
                gain += input.gain * weight;
                shadowTint += input.shadowTint * weight;
                highlightTint += input.highlightTint * weight;
                splitBalance += input.splitBalance * weight;
                filmEmulationStrength += input.filmEmulationStrength * weight;
                lensDistortion += input.lensDistortion * weight;
                chromaticAberration += input.chromaticAberration * weight;
                vignetteIntensity += input.vignetteIntensity * weight;
                vignetteSmoothness += input.vignetteSmoothness * weight;
                halationIntensity += input.halationIntensity * weight;
                halationThreshold += input.halationThreshold * weight;
                halationSpread += input.halationSpread * weight;
                anamorphicStreak += input.anamorphicStreak * weight;
                anamorphicTint += input.anamorphicTint * weight;
                microSharpness += input.microSharpness * weight;
                filmGrainIntensity += input.filmGrainIntensity * weight;
                filmGrainSize += input.filmGrainSize * weight;
                filmGrainResponse += input.filmGrainResponse * weight;
                letterboxAmount += input.letterboxAmount * weight;
                focalLengthMm += input.focalLengthMm * weight;
                apertureFStop += input.apertureFStop * weight;
            }

            float defaultWeight = Mathf.Max(0.0f, 1.0f - totalWeight);
            if (defaultWeight > 0.0f)
            {
                exposureEV += _defaultState.exposureEV * defaultWeight;
                temperature += _defaultState.temperature * defaultWeight;
                tint += _defaultState.tint * defaultWeight;
                contrast += _defaultState.contrast * defaultWeight;
                contrastPivot += _defaultState.contrastPivot * defaultWeight;
                saturation += _defaultState.saturation * defaultWeight;
                vibrance += _defaultState.vibrance * defaultWeight;
                lift += _defaultState.lift * defaultWeight;
                gamma += _defaultState.gamma * defaultWeight;
                gain += _defaultState.gain * defaultWeight;
                shadowTint += _defaultState.shadowTint * defaultWeight;
                highlightTint += _defaultState.highlightTint * defaultWeight;
                splitBalance += _defaultState.splitBalance * defaultWeight;
                filmEmulationStrength += _defaultState.filmEmulationStrength * defaultWeight;
                lensDistortion += _defaultState.lensDistortion * defaultWeight;
                chromaticAberration += _defaultState.chromaticAberration * defaultWeight;
                vignetteIntensity += _defaultState.vignetteIntensity * defaultWeight;
                vignetteSmoothness += _defaultState.vignetteSmoothness * defaultWeight;
                halationIntensity += _defaultState.halationIntensity * defaultWeight;
                halationThreshold += _defaultState.halationThreshold * defaultWeight;
                halationSpread += _defaultState.halationSpread * defaultWeight;
                anamorphicStreak += _defaultState.anamorphicStreak * defaultWeight;
                anamorphicTint += _defaultState.anamorphicTint * defaultWeight;
                microSharpness += _defaultState.microSharpness * defaultWeight;
                filmGrainIntensity += _defaultState.filmGrainIntensity * defaultWeight;
                filmGrainSize += _defaultState.filmGrainSize * defaultWeight;
                filmGrainResponse += _defaultState.filmGrainResponse * defaultWeight;
                letterboxAmount += _defaultState.letterboxAmount * defaultWeight;
                focalLengthMm += _defaultState.focalLengthMm * defaultWeight;
                apertureFStop += _defaultState.apertureFStop * defaultWeight;
            }

            controller.enableCinematicGrade = dominantEnable;
            controller.tonemapMode = dominantTonemap;
            controller.preset = CinematicLookPreset.Custom;
            controller.exposureEV = exposureEV;
            controller.temperature = temperature;
            controller.tint = tint;
            controller.contrast = contrast;
            controller.contrastPivot = contrastPivot;
            controller.saturation = saturation;
            controller.vibrance = vibrance;
            controller.lift = lift;
            controller.gamma = gamma;
            controller.gain = gain;
            controller.shadowTint = shadowTint;
            controller.highlightTint = highlightTint;
            controller.splitBalance = splitBalance;
            controller.filmEmulationStrength = filmEmulationStrength;
            controller.lensDistortion = lensDistortion;
            controller.chromaticAberration = chromaticAberration;
            controller.vignetteIntensity = vignetteIntensity;
            controller.vignetteSmoothness = vignetteSmoothness;
            controller.halationIntensity = halationIntensity;
            controller.halationThreshold = halationThreshold;
            controller.halationSpread = halationSpread;
            controller.anamorphicStreak = anamorphicStreak;
            controller.anamorphicTint = anamorphicTint;
            controller.microSharpness = microSharpness;
            controller.filmGrainIntensity = filmGrainIntensity;
            controller.filmGrainSize = filmGrainSize;
            controller.filmGrainResponse = filmGrainResponse;
            controller.letterboxAmount = letterboxAmount;
            controller.focalLengthMm = focalLengthMm;
            controller.apertureFStop = apertureFStop;
        }

        public override void OnPlayableDestroy(Playable playable)
        {
            if (!_firstFrameHappened)
            {
                return;
            }

            _firstFrameHappened = false;
            _defaultState.ApplyTo(_boundController);
            _boundController.preset = _defaultPreset;
        }
    }
}
