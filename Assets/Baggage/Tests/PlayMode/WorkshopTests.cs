using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Baggage.Tests
{
    public sealed class WorkshopTests
    {
        private readonly List<GameObject> objects = new();
        private BeamTuning tuning;
        private BeltLoader loader;
        private static readonly Vector3 Mouth = new(0f, 5f, 2f);

        [SetUp]
        public void SetUp()
        {
            tuning = ScriptableObject.CreateInstance<BeamTuning>();
            loader = NewObject("Loader").AddComponent<BeltLoader>();
            var collider = NewObject("Mouth").AddComponent<BoxCollider>();
            collider.transform.position = Mouth;
            collider.size = new Vector3(0.8f, 0.6f, 0.25f);
            collider.isTrigger = true;
            var exit = NewObject("Exit").transform;
            exit.position = Mouth + Vector3.forward * 2f;
            loader.Configure(null, collider, exit, null, null, null);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var instance in objects)
                Object.Destroy(instance);
            objects.Clear();
            Object.Destroy(tuning);
        }

        [Test]
        public void AHeavyPlacementMustBeSettledAndIntentional()
        {
            var bag = Bag(1, Mouth, BaggageWeight.Heavy);
            loader.OnRelease(Release(bag, BeamReleaseKind.Drop, 2));
            loader.OnRelease(Release(bag, BeamReleaseKind.Placement, 2, positionError: 0.08f));
            Assert.That(loader.Ready(2), Is.True);
            Assert.That(bag.Processing, Is.EqualTo(BaggageProcessing.Unprocessed));
            loader.OnRelease(Release(bag, BeamReleaseKind.Placement, 2, positionError: 0.06f));
            Assert.That(bag.Processing, Is.EqualTo(BaggageProcessing.Provisional));
            Assert.That(loader.Ready(2.5), Is.False);
            loader.OnRelease(Release(bag, BeamReleaseKind.Placement, 2.6));
            loader.Tick(3.6, 1.6f);
            loader.Tick(5, 2f);
            Assert.That(loader.LoadedCount, Is.EqualTo(1));
            Assert.That(bag.Processing, Is.EqualTo(BaggageProcessing.Loaded));
        }

        [Test]
        public void AThrowMissConsumesTheReleaseCooldownAndABlockedPlacementFallsAside()
        {
            var thrown = Bag(1, Mouth - Vector3.forward * 2f);
            loader.OnRelease(Release(thrown, BeamReleaseKind.Throw, 2, Vector3.forward * 3f));
            var blocked = Bag(2, Mouth);
            loader.OnRelease(Release(blocked, BeamReleaseKind.Placement, 2.2));
            Assert.That(loader.ThrowAttempts, Is.EqualTo(1));
            Assert.That(loader.Ready(3.19), Is.False);
            Assert.That(loader.Ready(3.21), Is.True);
            Assert.That(blocked.Body.linearVelocity.x, Is.Not.Zero);
            Assert.That(blocked.Processing, Is.EqualTo(BaggageProcessing.Unprocessed));
            loader.Tick(7, 0.02f);
            Assert.That(loader.ThrowHits, Is.Zero);
        }

        [Test]
        public void FlightValidityStaysBoundToReleaseEvenWhenTheSignalTurnsGreen()
        {
            var first = Bag(1, Mouth - Vector3.forward * 2f);
            var late = Bag(2, Mouth - Vector3.forward * 2f);
            loader.OnRelease(Release(first, BeamReleaseKind.Throw, 1, Vector3.forward * 3f));
            loader.OnRelease(Release(late, BeamReleaseKind.Throw, 1.1, Vector3.forward * 3f));
            first.Body.position = Mouth + Vector3.forward;
            late.Body.position = Mouth + Vector3.forward;
            loader.Tick(2.5, 0.02f);
            Assert.That(loader.Ready(2.5), Is.True);
            Assert.That(first.Processing, Is.EqualTo(BaggageProcessing.Provisional));
            Assert.That(late.Processing, Is.EqualTo(BaggageProcessing.Unprocessed));
            Assert.That(loader.ThrowHits, Is.EqualTo(1));
            loader.Tick(4, 1.6f);
            Assert.That(loader.LoadedCount, Is.EqualTo(1));
        }

        [Test]
        public void UnrelatedReReleaseOrRestartClearsAnOldThrow()
        {
            var bag = Bag(1, Mouth - Vector3.forward);
            loader.OnRelease(Release(bag, BeamReleaseKind.Throw, 1, Vector3.forward * 3f));
            loader.OnRelease(Release(bag, BeamReleaseKind.Throw, 1.15, Vector3.left * 3f));
            bag.Body.position = Mouth + Vector3.forward;
            loader.Tick(1.2, 0.02f);
            Assert.That(loader.ThrowAttempts, Is.EqualTo(1));
            Assert.That(loader.ThrowHits, Is.Zero);
            loader.ResetLoader();
            Assert.That(loader.Ready(0), Is.True);
            Assert.That(loader.ThrowAttempts, Is.Zero);
        }

        [UnityTest]
        public IEnumerator APhysicalThrowCrossingTheMouthLoadsOnce()
        {
            var bag = Bag(1, Mouth - Vector3.forward * 2f);
            var velocity = new Vector3(0f, 1.2f, 8f);
            bag.Drop(velocity);
            loader.OnRelease(Release(bag, BeamReleaseKind.Throw, Time.unscaledTimeAsDouble, velocity));
            yield return new WaitForSecondsRealtime(2.2f);
            Assert.That(loader.ThrowHits, Is.EqualTo(1));
            Assert.That(loader.LoadedCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator WorkshopSceneHasControllerModelsAndConnectedSystems()
        {
            yield return SceneManager.LoadSceneAsync("Workshop");
            var path = Object.FindAnyObjectByType<WorkshopPath>();
            var sceneLoader = Object.FindAnyObjectByType<BeltLoader>();
            Assert.That(path, Is.Not.Null);
            Assert.That(sceneLoader, Is.Not.Null);
            var start = GameObject.Find("Unloading station").transform.position;
            var end = GameObject.Find("Loading station").transform.position;
            Assert.That(Vector3.Distance(start, end), Is.EqualTo(3f).Within(0.0001f));
            Assert.That(Physics.Linecast(start + Vector3.up * 0.82f, end + Vector3.up * 0.82f), Is.False);
            var rig = path.transform.Find("Camera Offset");
            var leftModel = rig.Find("LeftHand Grip Pose/Controller Model").gameObject;
            var rightModel = rig.Find("RightHand Grip Pose/Controller Model").gameObject;
            var leftHand = rig.Find("LeftHand").GetComponent<BeamHandInput>();
            Assert.That(leftModel.activeSelf, Is.False);
            Assert.That(rightModel.activeSelf, Is.False);
            leftHand.Draw(true, Vector3.forward, Color.white);
            Assert.That(leftModel.activeSelf, Is.True);
            Assert.That(rightModel.activeSelf, Is.False);
            leftHand.Draw(false, Vector3.forward, Color.white);
            Assert.That(leftModel.activeSelf, Is.False);
        }

        private GameObject NewObject(string name)
        {
            var instance = new GameObject(name);
            objects.Add(instance);
            return instance;
        }

        private BaggageItem Bag(int id, Vector3 position, BaggageWeight weight = BaggageWeight.Light)
        {
            var bag = NewObject($"Bag {id}").AddComponent<BaggageItem>();
            bag.Configure(weight, tuning);
            bag.Park(id, 2, new Pose(position, Quaternion.identity));
            bag.Drop(Vector3.zero);
            return bag;
        }

        private static BeamRelease Release(BaggageItem bag, BeamReleaseKind kind, double time,
            Vector3 velocity = default, float positionError = 0f) =>
            new(bag, kind, new Pose(bag.Body.position, bag.Body.rotation), velocity, time, positionError);
    }
}
