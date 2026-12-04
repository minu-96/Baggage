using System;
using UnityEngine;

namespace Baggage
{
    public readonly struct BeamSample
    {
        public readonly Pose Aim;
        public readonly BaggageItem Item;
        public readonly Vector3 Hit;
        public readonly bool Tracked;
        public readonly bool Held;
        public readonly bool Pressed;
        public readonly bool Released;
        public readonly Vector3 Velocity;

        public BeamSample(Pose aim, BaggageItem item, Vector3 hit, bool tracked, bool held, bool pressed,
            bool released, Vector3 velocity)
        {
            Aim = aim;
            Item = item;
            Hit = hit;
            Tracked = tracked;
            Held = held;
            Pressed = pressed;
            Released = released;
            Velocity = velocity;
        }
    }

    public enum BeamReleaseKind { Placement, Throw, Drop }
    public readonly struct BeamRelease
    {
        public readonly BaggageItem Item;
        public readonly BeamReleaseKind Kind;
        public readonly Pose Pose;
        public readonly Vector3 Velocity;
        public readonly double Time;
        public readonly float PositionError;

        public BeamRelease(BaggageItem item, BeamReleaseKind kind, Pose pose, Vector3 velocity, double time, float positionError = 0f)
        {
            Item = item;
            Kind = kind;
            Pose = pose;
            Velocity = velocity;
            Time = time;
            PositionError = positionError;
        }
    }

    public sealed class BeamGrips
    {
        private struct LightGrip
        {
            public BaggageItem Item;
            public Vector3 Offset;
            public Quaternion Rotation;
            public bool WaitingForTrigger;
        }

        private struct HeavyLatch
        {
            public BaggageItem Item;
            public Vector3 AimOffset;
            public Vector3 ContactOffset;

            public Vector3 Contact => Item.Body.position + Item.Body.rotation * ContactOffset;
        }

        private readonly HeavyLatch[] latches = new HeavyLatch[2];
        private readonly BeamTuning tuning;
        private readonly BeamSample[] hands = new BeamSample[2];
        private readonly LightGrip[] light = new LightGrip[2];
        private BaggageItem heavy;
        private HeavyRelease heavyRelease;
        private Pose heavyTarget;
        private Quaternion handOrientation;
        private Quaternion heavyRotationOffset;
        private Vector3 heavyOffset;
        private float spacing;
        private bool waitingForBothTriggers;

        private readonly float throwThreshold;
        private readonly float throwGain;
        private readonly float throwSpeedLimit;

        public event Action<int> Warn;
        public event Action<BeamRelease> Released;
        public Func<BeamRelease, bool> RetainRelease { get; set; }

        public Func<BaggageItem, Vector3, Vector3> AdjustThrow { get; set; }

        public BeamGrips(BeamTuning tuning, float threshold = -1f, float gain = 1f, float maximum = -1f)
        {
            this.tuning = tuning;
            throwThreshold = threshold >= 0f ? threshold : tuning.ThrowThreshold;
            throwGain = gain;
            throwSpeedLimit = maximum >= 0f ? maximum : tuning.ThrowSpeedLimit;
        }

        public float PlacementError(BaggageItem item) =>
            heavy != null && item == heavy ? Vector3.Distance(heavy.Body.position, heavyTarget.position) : 0f;

        public BaggageItem Occupied(int hand) => heavy != null ? heavy : light[hand].Item;
        public bool ActivelyHolding(int hand) =>
            heavy != null ? !waitingForBothTriggers && heavyRelease.State == HeavyGripState.BothHands :
                light[hand].Item != null && !light[hand].WaitingForTrigger;

        public bool TryGetStrain(int hand, out Vector3 contact, out float amplitude)
        {
            var latch = latches[hand];
            contact = default;
            amplitude = 0;
            if (latch.Item == null)
                return false;
            contact = latch.Contact;
            var aim = hands[hand].Aim;
            Vector3 demanded = aim.position + aim.rotation * latch.AimOffset;
            amplitude = tuning.StrainAmplitude(Vector3.Distance(demanded, contact));
            return true;
        }

        public void Update(BeamSample left, BeamSample right, Vector3 forward, double now, float range = float.PositiveInfinity)
        {
            hands[0] = left;
            hands[1] = right;

            if (heavy != null)
            {
                UpdateHeavy(forward, now);
                return;
            }

            for (int index = 0; index < hands.Length; index++)
            {
                var sample = hands[index];
                var latch = latches[index];
                if (latch.Item != null && (!sample.Held || sample.Released || !sample.Tracked ||
                    !CanTake(latch.Item) || Vector3.Distance(sample.Aim.position, latch.Contact) > range + tuning.StrainFullDistance))
                    latches[index] = default;

                if (light[index].Item == null)
                    continue;
                if (sample.Tracked && light[index].WaitingForTrigger)
                {
                    if (sample.Held)
                    {
                        TakeLight(index, sample, light[index].Item);
                        light[index].WaitingForTrigger = false;
                    }
                    continue;
                }
                if (!sample.Tracked || (!sample.Held && !sample.Released))
                    ReleaseLight(index, true, now);
                else if (sample.Released)
                    ReleaseLight(index, false, now);
            }

            for (int index = 0; index < hands.Length; index++)
            {
                var sample = hands[index];
                if (!sample.Tracked || !sample.Pressed || !sample.Held || light[index].Item != null ||
                    latches[index].Item != null || !CanTake(sample.Item))
                    continue;
                if (sample.Item.Weight == BaggageWeight.Light)
                {
                    TakeLight(index, sample);
                    continue;
                }

                latches[index] = new HeavyLatch
                {
                    Item = sample.Item,
                    AimOffset = Quaternion.Inverse(sample.Aim.rotation) * (sample.Hit - sample.Aim.position),
                    ContactOffset = Quaternion.Inverse(sample.Item.Body.rotation) * (sample.Hit - sample.Item.Body.position)
                };
            }

            if (latches[0].Item != null && latches[0].Item == latches[1].Item)
            {
                heavy = latches[0].Item;
                Array.Clear(latches, 0, latches.Length);
                heavy.Take();
                heavyRelease = new HeavyRelease(tuning.TogetherWindow, tuning.RegripGrace);
                CaptureHeavy(forward);
            }
        }

        internal static bool CanTake(BaggageItem item) =>
            item != null && (item.Motion == BaggageMotion.Loose || item.Motion == BaggageMotion.Stored);

        private void TakeLight(int index, BeamSample sample, BaggageItem retained = null)
        {
            var inverse = Quaternion.Inverse(sample.Aim.rotation);
            var item = retained != null ? retained : sample.Item;
            light[index] = new LightGrip
            {
                Item = item,
                Offset = inverse * (item.Body.position - sample.Aim.position),
                Rotation = inverse * item.Body.rotation
            };
            if (retained == null)
                item.Take();
        }

        private void ReleaseLight(int index, bool lostTracking, double now)
        {
            BaggageItem item = light[index].Item;
            Vector3 velocity = lostTracking ? Vector3.zero : hands[index].Velocity;
            var kind = lostTracking ? BeamReleaseKind.Drop : BeamReleaseKind.Placement;
            if (!lostTracking && velocity.sqrMagnitude >= throwThreshold * throwThreshold)
            {
                velocity = Vector3.ClampMagnitude(velocity * throwGain, throwSpeedLimit);
                if (AdjustThrow != null)
                    velocity = AdjustThrow(item, velocity);
                kind = BeamReleaseKind.Throw;
            }
            else
            {
                velocity = Vector3.zero;
            }
            var release = CreateRelease(item, kind, velocity, now);
            if (kind == BeamReleaseKind.Placement && RetainRelease?.Invoke(release) == true)
            {
                light[index].WaitingForTrigger = true;
                Warn?.Invoke(index);
                return;
            }
            light[index] = default;
            Drop(release);
        }

        private void UpdateHeavy(Vector3 forward, double now)
        {
            if (!hands[0].Tracked || !hands[1].Tracked)
            {
                ReleaseHeavy(HeavyReleaseResult.Dropped, now);
                return;
            }

            if (waitingForBothTriggers)
            {
                if (hands[0].Held && hands[1].Held)
                {
                    waitingForBothTriggers = false;
                    heavyRelease = new HeavyRelease(tuning.TogetherWindow, tuning.RegripGrace);
                    CaptureHeavy(forward);
                }
                return;
            }

            var previousState = heavyRelease.State;
            for (int index = 0; index < hands.Length; index++)
            {
                if (!hands[index].Released && hands[index].Held)
                    continue;
                if (heavyRelease.State != HeavyGripState.BothHands && heavyRelease.ReleasedHand == index)
                    continue;

                var result = heavyRelease.Release(index, now);
                if (result == HeavyReleaseResult.None)
                    continue;
                ReleaseHeavy(result, now);
                return;
            }

            if (heavyRelease.State != HeavyGripState.BothHands)
            {
                var result = heavyRelease.Advance(now);
                if (result != HeavyReleaseResult.None)
                {
                    ReleaseHeavy(result, now);
                    return;
                }

                int released = heavyRelease.ReleasedHand;
                if (hands[released].Pressed && hands[released].Held &&
                    heavyRelease.TryRegrip(released, hands[released].Item == heavy, now))
                {
                    CaptureHeavy(forward);
                    return;
                }

                if (previousState != HeavyGripState.Grace && heavyRelease.State == HeavyGripState.Grace)
                    Warn?.Invoke(1 - released);
                return;
            }

            UpdateHeavyTarget(forward);
        }

        private void CaptureHeavy(Vector3 forward)
        {
            Vector3 left = hands[0].Aim.position;
            Vector3 right = hands[1].Aim.position;
            spacing = Vector3.Distance(left, right);
            handOrientation = BeamMath.HandOrientation(left, right, forward, Quaternion.identity);
            Quaternion inverse = Quaternion.Inverse(handOrientation);
            heavyOffset = inverse * (heavy.Body.position - (left + right) * 0.5f);
            heavyRotationOffset = inverse * heavy.Body.rotation;
            UpdateHeavyTarget(forward);
        }

        private void UpdateHeavyTarget(Vector3 forward)
        {
            Vector3 left = hands[0].Aim.position;
            Vector3 right = hands[1].Aim.position;
            handOrientation = BeamMath.HandOrientation(left, right, forward, handOrientation);
            heavyTarget = new Pose(BeamMath.HeavyTarget(left, right, spacing, tuning.SpacingGain, forward) +
                handOrientation * heavyOffset, handOrientation * heavyRotationOffset);
        }

        private void ReleaseHeavy(HeavyReleaseResult result, double now)
        {
            var release = CreateRelease(heavy,
                result == HeavyReleaseResult.Intentional ? BeamReleaseKind.Placement : BeamReleaseKind.Drop,
                Vector3.zero, now, Vector3.Distance(heavy.Body.position, heavyTarget.position));
            if (result == HeavyReleaseResult.Intentional && RetainRelease?.Invoke(release) == true)
            {
                waitingForBothTriggers = true;
                heavyTarget = release.Pose;
                Warn?.Invoke(0);
                Warn?.Invoke(1);
                return;
            }
            heavy = null;
            heavyRelease = null;
            waitingForBothTriggers = false;
            Drop(release);
        }

        private static BeamRelease CreateRelease(BaggageItem item, BeamReleaseKind kind, Vector3 velocity,
            double now, float positionError = 0f) =>
            new(item, kind, new Pose(item.Body.position, item.Body.rotation), velocity, now, positionError);

        private void Drop(BeamRelease release)
        {
            release.Item.Drop(release.Velocity);
            Released?.Invoke(release);
        }

        public void Follow(float deltaTime)
        {
            if (heavy != null)
            {
                heavy.Follow(heavyTarget, deltaTime);
                return;
            }

            for (int index = 0; index < hands.Length; index++)
            {
                var grip = light[index];
                if (grip.Item == null || grip.WaitingForTrigger)
                    continue;
                var aim = hands[index].Aim;
                grip.Item.Follow(new Pose(aim.position + aim.rotation * grip.Offset, aim.rotation * grip.Rotation),
                    deltaTime);
            }
        }

        public void Cancel(double now)
        {
            Array.Clear(latches, 0, latches.Length);
            if (heavy != null)
                ReleaseHeavy(HeavyReleaseResult.Dropped, now);
            for (int index = 0; index < hands.Length; index++)
                if (light[index].Item != null)
                    ReleaseLight(index, true, now);
        }
    }
}
