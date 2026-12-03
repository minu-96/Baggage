using UnityEngine;

namespace Baggage
{
    [CreateAssetMenu(menuName = "BAGGAGE/Beam Tuning")]
    public sealed class BeamTuning : ScriptableObject
    {
        [field: SerializeField, Min(0.01f)] public float LightMass { get; private set; } = 10f;
        [field: SerializeField, Min(0.01f)] public float HeavyMass { get; private set; } = 23f;
        [field: SerializeField, Min(0.001f)] public float LightTau { get; private set; } = 0.05f;
        [field: SerializeField, Min(0.001f)] public float HeavyTau { get; private set; } = 0.45f;
        [field: SerializeField, Min(0)] public float SpacingGain { get; private set; } = 1f;
        [field: SerializeField, Min(0)] public float TogetherWindow { get; private set; } = 0.15f;
        [field: SerializeField, Min(0)] public float RegripGrace { get; private set; } = 0.5f;
        [field: SerializeField, Min(0.01f)] public float RangeMultiplier { get; private set; } = 1.2f;
        [field: SerializeField, Min(0.01f)] public float DefaultArmLength { get; private set; } = 0.65f;
        [field: SerializeField, Min(0)] public float ShoulderWidth { get; private set; } = 0.36f;
        [field: SerializeField, Min(0.01f)] public float MinimumArmLength { get; private set; } = 0.35f;
        [field: SerializeField, Min(0.01f)] public float MaximumArmLength { get; private set; } = 0.95f;
        [field: SerializeField, Min(0.01f)] public float ThrowSampleSeconds { get; private set; } = 0.09f;
        [field: SerializeField, Min(0)] public float ThrowThreshold { get; private set; } = 1.25f;
        [field: SerializeField, Min(0)] public float ThrowSpeedLimit { get; private set; } = 8f;
        [field: SerializeField, Range(0, 1)] public float WarningAmplitude { get; private set; } = 0.55f;
        [field: SerializeField, Min(0.01f)] public float WarningSeconds { get; private set; } = 0.12f;
        [field: SerializeField, Range(0, 1)] public float HoldAmplitude { get; private set; } = 0.12f;
        [field: SerializeField, Min(0.01f)] public float HoldPulseInterval { get; private set; } = 0.20f;

        [field: SerializeField, Range(0, 1)] public float StrainMinimum { get; private set; } = 0.18f;
        [field: SerializeField, Range(0, 1)] public float StrainMaximum { get; private set; } = 0.78f;
        [field: SerializeField, Min(0f)] public float StrainDeadZone { get; private set; } = 0.025f;
        [field: SerializeField, Min(0.01f)] public float StrainFullDistance { get; private set; } = 0.22f;
        [field: SerializeField, Min(0.01f)] public float StrainPulseInterval { get; private set; } = 0.10f;

        public float StrainAmplitude(float displacement) =>
            Mathf.Lerp(StrainMinimum, StrainMaximum, Mathf.InverseLerp(StrainDeadZone, StrainFullDistance, displacement));

        public float MeasureArmLength(float controllerSpan)
        {
            return Mathf.Clamp((controllerSpan - ShoulderWidth) * 0.5f, MinimumArmLength, MaximumArmLength);
        }
    }
}
