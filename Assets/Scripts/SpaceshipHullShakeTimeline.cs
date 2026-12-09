using System;
using UnityEngine;
using UnityEngine.Playables;

[Serializable]
public class SpaceshipHullShakeBehaviour : PlayableBehaviour
{
    public bool enableShake = true;
    public float thrust01 = 1f;
    public float atmosphereFactor = 0.6f;
    public float forwardAccelerationG = 0f;
    public float masterIntensity = 1f;

    public void CopyFrom(SpaceshipHullCameraShake shake)
    {
        enableShake = shake.enableShake;
        thrust01 = shake.thrust01;
        atmosphereFactor = shake.atmosphereFactor;
        forwardAccelerationG = shake.forwardAccelerationG;
        masterIntensity = shake.masterIntensity;
    }

    public void ApplyTo(SpaceshipHullCameraShake shake)
    {
        shake.enableShake = enableShake;
        shake.thrust01 = thrust01;
        shake.atmosphereFactor = atmosphereFactor;
        shake.forwardAccelerationG = forwardAccelerationG;
        shake.masterIntensity = masterIntensity;
    }
}

public class SpaceshipHullShakeMixerBehaviour : PlayableBehaviour
{
    private SpaceshipHullCameraShake _boundShake;
    private SpaceshipHullShakeBehaviour _defaultState = new SpaceshipHullShakeBehaviour();
    private bool _firstFrameHappened;

    public override void ProcessFrame(Playable playable, FrameData info, object playerData)
    {
        SpaceshipHullCameraShake shake = playerData as SpaceshipHullCameraShake;

        if (!_firstFrameHappened)
        {
            _boundShake = shake;
            _defaultState.CopyFrom(shake);
            _firstFrameHappened = true;
        }

        int inputCount = playable.GetInputCount();
        float totalWeight = 0f;
        float highestWeight = 0f;
        bool dominantEnable = _defaultState.enableShake;

        float thrust01 = 0f;
        float atmosphereFactor = 0f;
        float forwardAccelerationG = 0f;
        float masterIntensity = 0f;

        for (int i = 0; i < inputCount; i++)
        {
            float weight = playable.GetInputWeight(i);
            if (weight <= 0f)
            {
                continue;
            }

            ScriptPlayable<SpaceshipHullShakeBehaviour> inputPlayable = (ScriptPlayable<SpaceshipHullShakeBehaviour>)playable.GetInput(i);
            SpaceshipHullShakeBehaviour input = inputPlayable.GetBehaviour();

            totalWeight += weight;
            if (weight > highestWeight)
            {
                highestWeight = weight;
                dominantEnable = input.enableShake;
            }

            thrust01 += input.thrust01 * weight;
            atmosphereFactor += input.atmosphereFactor * weight;
            forwardAccelerationG += input.forwardAccelerationG * weight;
            masterIntensity += input.masterIntensity * weight;
        }

        float defaultWeight = Mathf.Max(0f, 1f - totalWeight);
        if (defaultWeight > 0f)
        {
            if (defaultWeight > highestWeight)
            {
                dominantEnable = _defaultState.enableShake;
            }

            thrust01 += _defaultState.thrust01 * defaultWeight;
            atmosphereFactor += _defaultState.atmosphereFactor * defaultWeight;
            forwardAccelerationG += _defaultState.forwardAccelerationG * defaultWeight;
            masterIntensity += _defaultState.masterIntensity * defaultWeight;
        }

        shake.enableShake = dominantEnable;
        shake.thrust01 = thrust01;
        shake.atmosphereFactor = atmosphereFactor;
        shake.forwardAccelerationG = forwardAccelerationG;
        shake.masterIntensity = masterIntensity;
    }

    public override void OnPlayableDestroy(Playable playable)
    {
        if (!_firstFrameHappened)
        {
            return;
        }

        _firstFrameHappened = false;
        _defaultState.ApplyTo(_boundShake);
    }
}
