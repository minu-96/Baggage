using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Baggage.Tests
{
    public sealed class BeamPhysicsTests
    {
        private BeamTuning tuning;
        private BeamGrips grips;
        private readonly List<GameObject> objects = new();
        private readonly List<BeamRelease> releases = new();

        [SetUp]
        public void Setup()
        {
            tuning = ScriptableObject.CreateInstance<BeamTuning>();
            grips = new BeamGrips(tuning);
            grips.Released += releases.Add;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var instance in objects)
                Object.Destroy(instance);
            Object.Destroy(tuning);
            objects.Clear();
            releases.Clear();
        }

        [Test]
        public void LightItemsHaveIndependentHandsAndKeepTheirIdentity()
        {
            var left = Bag(BaggageWeight.Light, new Vector3(-4f, 5f, 1f), 7);
            var right = Bag(BaggageWeight.Light, new Vector3(4f, 5f, 1f), 8);
            Step(On(left, true), On(right, true), 0);
            Assert.That(left.Body.mass, Is.EqualTo(10));
            Assert.That(grips.Occupied(0), Is.SameAs(left));
            Assert.That(grips.Occupied(1), Is.SameAs(right));
            Step(Off(left, new Vector3(3f, 2f, 0f)), On(right), 0.1);
            Assert.That(releases.Count, Is.EqualTo(1));
            Assert.That(releases[0].Kind, Is.EqualTo(BeamReleaseKind.Throw));
            Assert.That(releases[0].Time, Is.EqualTo(0.1));
            Assert.That(left.Body.linearVelocity.x, Is.EqualTo(3f).Within(0.001f));
            Assert.That(left.Motion, Is.EqualTo(BaggageMotion.Loose));
            Assert.That(left.Processing, Is.EqualTo(BaggageProcessing.Unprocessed));
            Assert.That(left.Id, Is.EqualTo(7));
            Assert.That(left.DropRound, Is.EqualTo(2));
            Assert.That(right.Motion, Is.EqualTo(BaggageMotion.Held));
        }

        [Test]
        public void HeavyNeedsBothFreeHandsOnTheSameBagAndCannotThrow()
        {
            var bag = Bag(BaggageWeight.Heavy, new Vector3(0, 5, 1));
            var other = Bag(BaggageWeight.Heavy, new Vector3(3, 5, 1), 2);
            Step(On(bag, true), Off(), 0);
            Assert.That(grips.TryGetStrain(0, out var contact, out var initial), Is.True);
            Assert.That(bag.Motion, Is.EqualTo(BaggageMotion.Loose));
            Step(On(null, false, 0.16f), On(other, true), 0.02);
            Assert.That(grips.TryGetStrain(0, out var movedContact, out var stronger), Is.True);
            Assert.That(movedContact, Is.EqualTo(contact));
            Assert.That(stronger, Is.GreaterThan(initial));
            Assert.That(grips.Occupied(1), Is.Null);
            Assert.That(bag.Body.isKinematic, Is.False);
            Step(On(null), Off(other), 0.03);
            grips.Update(On(null), On(bag, true, 0.3f), Vector3.forward, 0.04);
            Assert.That(grips.TryGetStrain(0, out _, out _), Is.False);
            Assert.That(grips.Occupied(0), Is.SameAs(bag));
            Assert.That(grips.Occupied(1), Is.SameAs(bag));
            Assert.That(bag.Body.mass, Is.EqualTo(23));

            Step(Off(bag, Vector3.one * 3), On(other, true), 0.2);
            Assert.That(other.Motion, Is.EqualTo(BaggageMotion.Loose));
            Assert.That(grips.Occupied(0), Is.SameAs(bag));
            Step(Off(), Off(bag, Vector3.one * 3), 0.3);
            Assert.That(releases.Count, Is.EqualTo(1));
            Assert.That(releases[0].Kind, Is.EqualTo(BeamReleaseKind.Placement));
            Assert.That(releases[0].Velocity, Is.EqualTo(Vector3.zero));
            Assert.That(bag.Body.linearVelocity, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void SingleHeavyLatchClearsOnTriggerReleaseOrTrackingLoss()
        {
            var bag = Bag(BaggageWeight.Heavy, new Vector3(0f, 5f, 1f));
            Step(On(bag, true), Off(), 0);
            Step(Off(bag), Off(), 0.04);
            Assert.That(grips.TryGetStrain(0, out _, out _), Is.False);
            Step(On(bag, true), Off(), 0.08);
            Step(default, Off(), 0.1);
            Assert.That(grips.TryGetStrain(0, out _, out _), Is.False);
            Assert.That(releases, Is.Empty);
            Assert.That(bag.Motion, Is.EqualTo(BaggageMotion.Loose));
        }

        [UnityTest]
        public IEnumerator HeavyGraceKeepsBothHandsOccupiedAndCanRecoverBeforeGravityDrop()
        {
            var bag = Bag(BaggageWeight.Heavy, new Vector3(0, 5, 1));
            Step(On(bag, true), On(bag, true, 0.25f), 0);
            Step(Off(), On(bag), 0.1);
            Step(Off(), On(bag), 0.3);
            Assert.That(bag.Body.isKinematic, Is.True);
            Assert.That(grips.ActivelyHolding(1), Is.False);
            Assert.That(grips.Occupied(1), Is.SameAs(bag));
            Step(On(null, true), On(bag), 0.4);
            Assert.That(grips.ActivelyHolding(1), Is.False);
            Step(On(bag, true), On(bag), 0.5);
            Assert.That(grips.ActivelyHolding(1), Is.True);
            Assert.That(releases, Is.Empty);

            Step(Off(), On(bag), 0.6);
            Step(Off(), On(bag), 1.26);
            Step(Off(), On(bag), 1.30);
            Assert.That(releases.Count, Is.EqualTo(1));
            Assert.That(releases[0].Kind, Is.EqualTo(BeamReleaseKind.Drop));
            Assert.That(grips.Occupied(0), Is.Null);
            yield return new WaitForFixedUpdate();
            Assert.That(bag.Body.linearVelocity.y, Is.LessThan(0));
        }

        [UnityTest]
        public IEnumerator HeldBodyUsesPhysicsStepToFollowTarget()
        {
            var bag = Bag(BaggageWeight.Light, new Vector3(0f, 5f, 1f));
            Step(On(bag, true), Off(), 0);
            Step(On(bag, false, 1f), Off(), 0.02);
            grips.Follow(Time.fixedUnscaledDeltaTime);
            yield return new WaitForFixedUpdate();
            float expected = BeamMath.FollowAlpha(Time.fixedUnscaledDeltaTime, tuning.LightTau);
            Assert.That(bag.Body.position.x, Is.EqualTo(expected).Within(0.01f));
        }

        [Test]
        public void TrackingLossDropsWithoutThrowOrPlacementAndClearsOccupancy()
        {
            var bag = Bag(BaggageWeight.Light, new Vector3(0f, 5f, 1f));
            Step(On(bag, true), Off(), 0);
            Step(default, Off(), 0.1);
            Assert.That(releases.Count, Is.EqualTo(1));
            Assert.That(releases[0].Kind, Is.EqualTo(BeamReleaseKind.Drop));
            Assert.That(grips.Occupied(0), Is.Null);
        }

        [UnityTest]
        public IEnumerator GeneratedLabSpawnsAllThreeBagsAndReusesThemOnRestart()
        {
            yield return SceneManager.LoadSceneAsync("BeamLab");
            var lab = Object.FindAnyObjectByType<BeamLab>();
            Assert.That(lab, Is.Not.Null);
            yield return new WaitForSecondsRealtime(7);
            var bags = Object.FindObjectsByType<BaggageItem>();
            Assert.That(bags.Length, Is.EqualTo(3));
            Assert.That(System.Array.FindAll(bags, bag => bag.Weight == BaggageWeight.Heavy).Length, Is.EqualTo(1));
            foreach (var bag in bags)
                Assert.That(bag.Motion, Is.EqualTo(BaggageMotion.Loose));
            lab.Restart();
            foreach (var bag in bags)
            {
                Assert.That(bag.Motion, Is.EqualTo(BaggageMotion.Parked));
                Assert.That(bag.gameObject.activeSelf, Is.False);
            }
            yield return new WaitForSecondsRealtime(2.5f);
            Assert.That(Object.FindObjectsByType<BaggageItem>().Length, Is.EqualTo(1));
        }

        private BaggageItem Bag(BaggageWeight weight, Vector3 position, int id = 1)
        {
            var instance = new GameObject($"Bag {id}");
            objects.Add(instance);
            var bag = instance.AddComponent<BaggageItem>();
            bag.Configure(weight, tuning);
            bag.Park(id, 2, new Pose(position, Quaternion.identity));
            bag.Drop(Vector3.zero);
            return bag;
        }

        private void Step(BeamSample left, BeamSample right, double time) =>
            grips.Update(left, right, Vector3.forward, time);

        private static BeamSample On(BaggageItem bag, bool press = false, float x = 0) =>
            new(new Pose(new Vector3(x, 5, 0), Quaternion.identity), bag, bag != null ? bag.Body.position : Vector3.zero, true, true, press, false, Vector3.zero);

        private static BeamSample Off(BaggageItem bag = null, Vector3 velocity = default) =>
            new(new Pose(Vector3.zero, Quaternion.identity), bag, Vector3.zero, true, false, false, bag != null, velocity);
    }
}
