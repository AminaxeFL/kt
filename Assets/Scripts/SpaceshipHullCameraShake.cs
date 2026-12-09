using UnityEngine;

public class SpaceshipHullCameraShake : MonoBehaviour
{
    public bool enableShake = true;
    public float toggleEaseDuration = 0.065f;

    public float thrust01 = 0f;
    public float atmosphereFactor = 0.6f;
    public float forwardAccelerationG = 0f;

    public float masterIntensity = 1f;

    public float lowFreqSpeed = 1.8f;
    public Vector3 lowFreqRotDeg = new Vector3(0.20f, 0.14f, 0.06f);
    public Vector3 lowFreqPosMeters = new Vector3(0.0012f, 0.0012f, 0.0025f);

    public float buzzIntensityAtFullThrust = 1f;
    public Vector3 highFreqRotDeg = new Vector3(0.12f, 0.10f, 0.04f);
    public Vector3 highFreqPosMeters = new Vector3(0.0006f, 0.0006f, 0.0012f);

    public float springFrequencyHz = 7.5f;
    public float dampingRatio = 0.22f;
    public float thrustDeltaKick = 1.4f;
    public Vector3 gForceFlexRotDeg = new Vector3(-0.32f, 0f, 0f);
    public Vector3 gForceFlexPosMeters = new Vector3(0f, 0f, -0.0035f);

    public float traumaDecayPerSec = 1.5f;
    public Vector3 traumaMaxRotDeg = new Vector3(0.75f, 0.55f, 0.30f);
    public Vector3 traumaMaxPosMeters = new Vector3(0.004f, 0.004f, 0.008f);

    private Vector3 _baseLocalPos;
    private Quaternion _baseLocalRot;

    private float _prevThrust01;
    private float _trauma;
    private float _time;
    private float _easeProgress;

    private Vector3 _springDisp;
    private Vector3 _springVel;

    private float _seedX;
    private float _seedY;
    private float _seedZ;

    private void Awake()
    {
        _baseLocalPos = transform.localPosition;
        _baseLocalRot = transform.localRotation;

        _seedX = Random.Range(10f, 100f);
        _seedY = Random.Range(110f, 200f);
        _seedZ = Random.Range(210f, 300f);
        _easeProgress = enableShake ? 1f : 0f;
    }

    private void OnDisable()
    {
        transform.localPosition = _baseLocalPos;
        transform.localRotation = _baseLocalRot;
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0.00001f)
        {
            return;
        }

        _time += dt;

        float targetEase = enableShake ? 1f : 0f;
        float easeDuration = Mathf.Max(0.0001f, toggleEaseDuration);
        _easeProgress = Mathf.MoveTowards(_easeProgress, targetEase, dt / easeDuration);
        float easeWeight = _easeProgress * _easeProgress * (3f - 2f * _easeProgress);

        float thrust = Mathf.Clamp01(thrust01);
        float atmo = Mathf.Clamp01(atmosphereFactor);
        float master = Mathf.Clamp(masterIntensity, 0f, 2f) * easeWeight;
        float damp = Mathf.Clamp(dampingRatio, 0.08f, 1f);

        float thrustDelta = (thrust - _prevThrust01) / dt;
        _prevThrust01 = thrust;

        if (Mathf.Abs(thrustDelta) > 0.35f)
        {
            float kick = Mathf.Clamp(thrustDelta * 0.12f, -1.5f, 1.5f) * thrustDeltaKick;
            AddBracketImpulse(new Vector3(-kick, Random.Range(-0.25f, 0.25f) * Mathf.Abs(kick), kick * 0.6f));
        }

        _trauma = Mathf.Max(0f, _trauma - traumaDecayPerSec * dt);
        float shakeTrauma = _trauma * _trauma;

        Vector3 targetFlex = new Vector3(
            Mathf.Clamp(forwardAccelerationG * 0.25f, -1.5f, 2.0f),
            0f,
            Mathf.Clamp(forwardAccelerationG * 0.25f, -1.5f, 2.0f)
        );

        StepSpring(targetFlex, damp, dt);

        float lowAmp = thrust * (0.45f + 0.85f * atmo);
        float tLow = _time * lowFreqSpeed;

        Vector3 pogoNoise = new Vector3(
            SignedPerlin(_seedX, tLow),
            SignedPerlin(_seedY, tLow * 1.13f),
            SignedPerlin(_seedZ, tLow * 0.87f)
        );

        Vector3 lowRot = Vector3.Scale(pogoNoise, lowFreqRotDeg) * lowAmp;
        Vector3 lowPos = Vector3.Scale(pogoNoise, lowFreqPosMeters) * lowAmp;

        float buzzEnvelope = Mathf.Pow(thrust, 0.7f) * buzzIntensityAtFullThrust;
        float mod = 0.75f + 0.25f * SignedPerlin(_seedX + 50f, _time * 4.5f);

        Vector3 buzzWave = new Vector3(
            0.55f * Mathf.Sin(_time * 213.6f) + 0.45f * Mathf.Sin(_time * 341.2f + 1.3f),
            0.55f * Mathf.Sin(_time * 247.1f + 0.7f) + 0.45f * Mathf.Sin(_time * 389.5f),
            0.60f * Mathf.Sin(_time * 191.4f + 2.1f) + 0.40f * Mathf.Sin(_time * 312.8f)
        ) * (buzzEnvelope * mod);

        Vector3 highRot = Vector3.Scale(buzzWave, highFreqRotDeg);
        Vector3 highPos = Vector3.Scale(buzzWave, highFreqPosMeters);

        Vector3 springRot = new Vector3(
            _springDisp.x * gForceFlexRotDeg.x,
            _springDisp.y * 0.25f,
            _springDisp.y * 0.10f
        );
        Vector3 springPos = new Vector3(
            _springDisp.y * 0.001f,
            _springDisp.x * 0.0015f,
            _springDisp.z * gForceFlexPosMeters.z
        );

        Vector3 traumaNoise = new Vector3(
            SignedPerlin(_seedX + 12f, _time * 26f),
            SignedPerlin(_seedY + 24f, _time * 29f),
            SignedPerlin(_seedZ + 36f, _time * 23f)
        );

        Vector3 traumaRot = Vector3.Scale(traumaNoise, traumaMaxRotDeg) * shakeTrauma;
        Vector3 traumaPos = Vector3.Scale(traumaNoise, traumaMaxPosMeters) * shakeTrauma;

        Vector3 finalRot = (lowRot + highRot + springRot + traumaRot) * master;
        Vector3 finalPos = (lowPos + highPos + springPos + traumaPos) * master;

        transform.localPosition = _baseLocalPos + finalPos;
        transform.localRotation = _baseLocalRot * Quaternion.Euler(finalRot);
    }

    private void StepSpring(Vector3 target, float damp, float dt)
    {
        const float maxSubstep = 0.008f;
        float omega = 2f * Mathf.PI * springFrequencyHz;
        float remaining = Mathf.Min(dt, 0.05f);

        while (remaining > 0f)
        {
            float step = Mathf.Min(remaining, maxSubstep);
            Vector3 force = (target - _springDisp) * (omega * omega)
                          - _springVel * (2f * damp * omega);
            _springVel += force * step;
            _springDisp += _springVel * step;
            remaining -= step;
        }
    }

    private float SignedPerlin(float seed, float t)
    {
        return Mathf.PerlinNoise(seed, t) * 2f - 1f;
    }

    public void TriggerIgnition(float strength = 0.75f)
    {
        _trauma = Mathf.Clamp01(_trauma + strength);
        AddBracketImpulse(new Vector3(-1.2f * strength, Random.Range(-0.3f, 0.3f) * strength, 0.9f * strength));
    }

    public void TriggerRCSBurst(Vector3 localDirection, float strength = 0.25f)
    {
        _trauma = Mathf.Clamp01(_trauma + strength * 0.4f);
        AddBracketImpulse(localDirection.normalized * strength * 0.8f);
    }

    public void AddBracketImpulse(Vector3 impulse)
    {
        _springVel += impulse * 12f;
    }
}
