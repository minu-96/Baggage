using UnityEngine;

namespace Baggage
{
    public sealed class BeamSystem : MonoBehaviour
    {
        [SerializeField] private BeamTuning tuning;
        [SerializeField] private Transform head;
        [SerializeField] private BeamHandInput left;
        [SerializeField] private BeamHandInput right;
        [SerializeField] private Color availableColor = new(0.16f, 0.65f, 0.96f);
        [SerializeField] private Color heldColor = new(0.32f, 0.95f, 0.53f);
        [SerializeField] private Color warningColor = new(1f, 0.48f, 0.16f);
        [SerializeField] private bool targetingFeedback;
        [SerializeField, Range(0f, 0.05f)] private float assistRadius = 0.035f;
        [SerializeField, Min(0.01f)] private float terminalSampleSeconds = 0.055f;
        [SerializeField, Min(0.01f)] private float terminalThrowThreshold = 0.90f;
        [SerializeField, Min(0.01f)] private float terminalThrowGain = 2.15f;
        [SerializeField, Min(0.01f)] private float terminalDefaultArmLength = 0.76f;
        [SerializeField, Min(0.01f)] private float terminalThrowLimit = 9f;
        private readonly double[] warningUntil = new double[2];
        private readonly double[] nextPulse = new double[2];
        private BeamGrips grips;
        private float armLength;
        private bool calibrationHeld;

        public event System.Action Calibrated;

        private float DefaultArmLength => targetingFeedback ? terminalDefaultArmLength : tuning.DefaultArmLength;
        public float Range => armLength * tuning.RangeMultiplier;
        public BeamGrips Grips => grips;

        public void Configure(BeamTuning settings, Transform headPose, BeamHandInput leftHand, BeamHandInput rightHand)
        {
            tuning = settings;
            head = headPose;
            left = leftHand;
            right = rightHand;
        }

        public void ConfigureTerminalHandling() => targetingFeedback = true;

        private void Awake()
        {
            grips = targetingFeedback ? new BeamGrips(tuning, terminalThrowThreshold, terminalThrowGain, terminalThrowLimit) : new BeamGrips(tuning);
            grips.Warn += Warn;
            armLength = DefaultArmLength;
        }

        private void LateUpdate()
        {
            double time = Time.unscaledTimeAsDouble;
            left.Sample(time);
            right.Sample(time);
            UpdateCalibration();
            var leftSample = Read(left);
            var rightSample = Read(right);
            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.01f)
                forward = Vector3.forward;
            grips.Update(leftSample, rightSample, forward, time, Range);
            Feedback(0, left, leftSample, time);
            Feedback(1, right, rightSample, time);
        }

        private void UpdateCalibration()
        {
            bool requested = left.Calibrating && right.Calibrating;
            if (requested && !calibrationHeld && left.Tracked && right.Tracked &&
                grips.Occupied(0) == null && grips.Occupied(1) == null)
            {
                float span = Vector3.Distance(left.transform.position, right.transform.position);
                if (span >= 2f * tuning.MinimumArmLength + tuning.ShoulderWidth)
                {
                    armLength = tuning.MeasureArmLength(span);
                    left.Pulse(tuning.WarningAmplitude, tuning.WarningSeconds);
                    right.Pulse(tuning.WarningAmplitude, tuning.WarningSeconds);
                    Calibrated?.Invoke();
                }
            }
            calibrationHeld = requested;
        }

        private BeamSample Read(BeamHandInput hand)
        {
            var aim = new Pose(hand.transform.position, hand.transform.rotation);
            Vector3 direction = aim.rotation * Vector3.forward;
            Vector3 end = aim.position + direction * Range;
            BaggageItem item = null;
            bool tracked = hand.Tracked;
            if (tracked)
                item = ResolveTarget(aim.position, direction, Range, targetingFeedback ? assistRadius : 0f, out end);
            return new BeamSample(aim, item, end, tracked, hand.Held, hand.Pressed, hand.Released,
                hand.Velocity(targetingFeedback ? terminalSampleSeconds : tuning.ThrowSampleSeconds, targetingFeedback));
        }

        public static BaggageItem ResolveTarget(Vector3 origin, Vector3 direction, float range, float radius, out Vector3 end)
        {
            end = origin + direction * range;
            float assistDistance = range;
            if (Physics.Raycast(origin, direction, out var hit, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                end = hit.point;
                var direct = hit.collider.GetComponentInParent<BaggageItem>();
                if (direct != null)
                    return direct;
                assistDistance = hit.distance;
            }
            if (radius <= 0f || !Physics.SphereCast(origin, radius, direction, out hit, assistDistance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return null;

            var adjusted = hit.collider.GetComponentInParent<BaggageItem>();
            Vector3 offset = hit.point - hit.normal * 0.001f - origin;
            if (adjusted == null || offset.sqrMagnitude > range * range ||
                !Physics.Raycast(origin, offset.normalized, out var sight, range, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) || sight.collider != hit.collider)
                return null;

            end = sight.point;
            return adjusted;
        }

        private void Feedback(int index, BeamHandInput hand, BeamSample sample, double now)
        {
            if (grips.TryGetStrain(index, out Vector3 contact, out float amplitude))
            {
                hand.Draw(sample.Tracked, contact, warningColor, targetingFeedback);
                if (now >= nextPulse[index])
                {
                    hand.Pulse(amplitude, tuning.StrainPulseInterval);
                    nextPulse[index] = now + tuning.StrainPulseInterval;
                }
                return;
            }

            var bag = grips.Occupied(index);
            Vector3 end = bag != null ? bag.Body.worldCenterOfMass : sample.Hit;
            Color color = now < warningUntil[index] && warningUntil[index] > 0
                ? warningColor : bag != null ? heldColor : availableColor;
            bool aimed = bag != null || BeamGrips.CanTake(sample.Item);
            if (targetingFeedback && !aimed)
                color.a = 0.26f;
            hand.Draw(sample.Tracked, end, color, targetingFeedback && aimed);
            if (grips.ActivelyHolding(index) && now >= nextPulse[index])
            {
                hand.Pulse(tuning.HoldAmplitude, tuning.HoldPulseInterval);
                nextPulse[index] = now + tuning.HoldPulseInterval;
            }
        }

        private void Warn(int index)
        {
            double now = Time.unscaledTimeAsDouble;
            var hand = index == 0 ? left : right;
            hand.Pulse(tuning.WarningAmplitude, tuning.WarningSeconds);
            warningUntil[index] = now + tuning.WarningSeconds;
            nextPulse[index] = warningUntil[index];
        }

        public void ResetGrips() => ClearGrips(true);

        private void ClearGrips(bool resetCalibration)
        {
            grips?.Cancel(Time.unscaledTimeAsDouble);
            left.ClearVelocity();
            right.ClearVelocity();
            if (resetCalibration)
                armLength = DefaultArmLength;
            calibrationHeld = false;
            for (int index = 0; index < 2; index++)
            {
                warningUntil[index] = 0;
                nextPulse[index] = 0;
            }
        }

        private void FixedUpdate() => grips.Follow(Time.fixedUnscaledDeltaTime);
        private void OnApplicationPause(bool paused)
        {
            if (paused)
                ClearGrips(!targetingFeedback);
        }

        private void OnDisable() => ResetGrips();
    }
}
