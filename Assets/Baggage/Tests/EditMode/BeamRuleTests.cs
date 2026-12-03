using NUnit.Framework;
using UnityEngine;

namespace Baggage.Tests
{
    public sealed class BeamRuleTests
    {
        [TestCase(30, 0.05f)]
        [TestCase(72, 0.05f)]
        [TestCase(120, 0.05f)]
        [TestCase(30, 0.45f)]
        [TestCase(72, 0.45f)]
        [TestCase(120, 0.45f)]
        public void FollowMatchesClosedFormAtDifferentSampleRates(int ticks, float tau)
        {
            float position = 0f;
            const float duration = 0.27f;
            for (int tick = 0; tick < ticks; tick++)
                position += (1f - position) * BeamMath.FollowAlpha(duration / ticks, tau);
            Assert.That(position, Is.EqualTo(1f - Mathf.Exp(-duration / tau)).Within(0.00001f));
        }

        [Test]
        public void ClosingHandsMovesTargetForwardBySpacingDeltaAtGainOne()
        {
            var midpoint = new Vector3(1f, 1.5f, 2f);
            var result = BeamMath.HeavyTarget(midpoint - Vector3.right * 0.2f, midpoint + Vector3.right * 0.2f,
                0.5f, 1f, Vector3.forward);
            Assert.That(Vector3.Distance(result, midpoint + Vector3.forward * 0.1f), Is.LessThan(0.0001f));
        }

        [Test]
        public void RotatingHandAxisRotatesTheHeavyGrip()
        {
            Vector3 rotatedAxis = Quaternion.AngleAxis(35f, Vector3.forward) * Vector3.right;
            var rotation = BeamMath.HandOrientation(-rotatedAxis, rotatedAxis, Vector3.forward, Quaternion.identity);
            Assert.That(Vector3.Angle(rotation * Vector3.right, rotatedAxis), Is.LessThan(0.05f));
            Assert.That(BeamMath.HandOrientation(Vector3.zero, Vector3.zero, Vector3.forward, rotation),
                Is.EqualTo(rotation));
        }

        [Test]
        public void SecondReleaseAtWindowBoundaryIsIntentionalExactlyOnce()
        {
            var release = new HeavyRelease(0.15f, 0.5f);
            Assert.That(release.Release(1, 5), Is.EqualTo(HeavyReleaseResult.None));
            Assert.That(release.Release(0, 5 + (double)0.15f), Is.EqualTo(HeavyReleaseResult.Intentional));
            Assert.That(release.Release(0, 5.2), Is.EqualTo(HeavyReleaseResult.None));
            Assert.That(release.Advance(6), Is.EqualTo(HeavyReleaseResult.None));
        }

        [Test]
        public void RegripRequiresTheOriginalHandAndBeamContact()
        {
            var release = new HeavyRelease(0.15f, 0.5f);
            release.Release(0, 2);
            Assert.That(release.Advance(2.151), Is.EqualTo(HeavyReleaseResult.None));
            Assert.That(release.State, Is.EqualTo(HeavyGripState.Grace));
            Assert.That(release.TryRegrip(1, true, 2.3), Is.False);
            Assert.That(release.TryRegrip(0, false, 2.3), Is.False);
            Assert.That(release.TryRegrip(0, true, 2.3), Is.True);
            Assert.That(release.Advance(3), Is.EqualTo(HeavyReleaseResult.None));
            Assert.That(release.State, Is.EqualTo(HeavyGripState.BothHands));
        }

        [Test]
        public void ReleasingSecondHandAfterWindowDropsWithoutIntentionalRelease()
        {
            var release = new HeavyRelease(0.15f, 0.5f);
            release.Release(0, 0);
            Assert.That(release.Release(1, 0.16), Is.EqualTo(HeavyReleaseResult.Dropped));
            Assert.That(release.Advance(2), Is.EqualTo(HeavyReleaseResult.None));
        }

        [Test]
        public void GraceExpiryCannotBeRegrippedAndDropsOnce()
        {
            var release = new HeavyRelease(0.15f, 0.5f);
            release.Release(0, 0);
            Assert.That(release.Advance(0.64), Is.EqualTo(HeavyReleaseResult.None));
            double deadline = (double)0.15f + 0.5f;
            Assert.That(release.TryRegrip(0, true, deadline), Is.False);
            Assert.That(release.Advance(deadline), Is.EqualTo(HeavyReleaseResult.Dropped));
            Assert.That(release.Advance(1), Is.EqualTo(HeavyReleaseResult.None));
        }

        [Test]
        public void BeamRangeUsesMeasuredArmLengthAndMultiplier()
        {
            var tuning = ScriptableObject.CreateInstance<BeamTuning>();
            try
            {
                Assert.That(tuning.DefaultArmLength * tuning.RangeMultiplier, Is.EqualTo(0.78f).Within(0.0001f));
                Assert.That(tuning.MeasureArmLength(1.76f) * tuning.RangeMultiplier,
                    Is.EqualTo(0.84f).Within(0.0001f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tuning);
            }
        }
    }
}
