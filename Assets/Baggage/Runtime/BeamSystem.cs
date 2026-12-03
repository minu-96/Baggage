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
        private readonly double[] warningUntil = new double[2];
        private readonly double[] nextPulse = new double[2];
        private BeamGrips grips;
        private float armLength;
        private bool calibrationHeld;

        public event System.Action Calibrated;

        public float Range => armLength * tuning.RangeMultiplier;
        public BeamGrips Grips => grips;

        public void Configure(BeamTuning settings, Transform headPose, BeamHandInput leftHand, BeamHandInput rightHand)
        {
            tuning = settings;
            head = headPose;
            left = leftHand;
            right = rightHand;
        }

        private void Awake()
        {
            grips = new BeamGrips(tuning);
            grips.Warn += Warn;
            armLength = tuning.DefaultArmLength;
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
            if (tracked && Physics.Raycast(aim.position, direction, out var hit, Range, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore))
            {
                item = hit.collider.GetComponentInParent<BaggageItem>();
                end = hit.point;
            }
            return new BeamSample(aim, item, end, tracked, hand.Held, hand.Pressed, hand.Released,
                hand.Velocity(tuning.ThrowSampleSeconds));
        }

        private void Feedback(int index, BeamHandInput hand, BeamSample sample, double now)
        {
            if (grips.TryGetStrain(index, out Vector3 contact, out float amplitude))
            {
                hand.Draw(sample.Tracked, contact, warningColor);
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
            hand.Draw(sample.Tracked, end, color);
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

        public void ResetGrips()
        {
            grips?.Cancel(Time.unscaledTimeAsDouble);
            left.ClearVelocity();
            right.ClearVelocity();
            armLength = tuning.DefaultArmLength;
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
                ResetGrips();
        }

        private void OnDisable() => ResetGrips();
    }
}
