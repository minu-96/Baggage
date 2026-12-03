using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Baggage.Tests
{
    public sealed class ShiftSystemTests
    {
        private readonly List<GameObject> objects = new();
        private BeamTuning tuning;
        private static readonly Vector3 Intake = new(30f, 4f, 0f);

        [SetUp]
        public void SetUp() => tuning = ScriptableObject.CreateInstance<BeamTuning>();

        [TearDown]
        public void TearDown()
        {
            foreach (var instance in objects)
                Object.Destroy(instance);
            objects.Clear();
            Object.Destroy(tuning);
        }

        [Test]
        public void DetectedLighterReversesAndKeepsLoaderRedForEightSeconds()
        {
            var loader = Loader();
            var bag = Bag(1, Intake);
            bag.SetLighter(true);
            int cancellations = 0;
            int alarms = 0;
            int entries = 0;
            loader.Entered += _ => entries++;
            loader.Cancelled += _ => cancellations++;
            loader.DetectedHazard += () => alarms++;

            loader.OnRelease(Release(bag, 2));
            Assert.That(bag.Processing, Is.EqualTo(BaggageProcessing.Provisional));
            loader.Tick(2.7, 0.7f);
            Assert.That(cancellations, Is.EqualTo(1));
            Assert.That(alarms, Is.EqualTo(1));
            Assert.That(loader.Stopped(10.699), Is.True);
            Assert.That(loader.Ready(10.7), Is.True);
            loader.Tick(3.5, 0.8f);
            Assert.That(bag.Motion, Is.EqualTo(BaggageMotion.Loose));
            Assert.That(bag.Processing, Is.EqualTo(BaggageProcessing.Unprocessed));
            Assert.That(bag.Body.linearVelocity.z, Is.LessThan(0f));
            Assert.That(loader.LoadedCount, Is.Zero);
            Assert.That(entries, Is.EqualTo(1));
        }

        [Test]
        public void DepartureCommitsAdmittedSafeCargoAndRejectsCrossBoundaryFlights()
        {
            var loader = Loader();
            loader.SetWindow(0, 180);
            var launched = Bag(1, Intake - Vector3.forward * 2);
            var hazard = Bag(2, Intake);
            hazard.SetLighter(true);
            var accepted = Bag(3, Intake);
            int cancelled = 0;
            loader.Cancelled += _ => cancelled++;

            loader.OnRelease(Release(launched, 174, BeamReleaseKind.Throw, Vector3.forward * 5));
            loader.OnRelease(Release(hazard, 177));
            loader.OnRelease(Release(accepted, 179.99));
            launched.Body.position = Intake + Vector3.forward;
            loader.Tick(180, 0.02f);
            loader.SettleDeparture();
            Assert.That(accepted.Processing, Is.EqualTo(BaggageProcessing.Loaded));
            Assert.That(hazard.Processing, Is.EqualTo(BaggageProcessing.Unprocessed));
            Assert.That(launched.Processing, Is.EqualTo(BaggageProcessing.Unprocessed));
            Assert.That(loader.LoadedCount, Is.EqualTo(1));
            Assert.That(cancelled, Is.EqualTo(1));
            var atClosing = Bag(4, Intake);
            loader.OnRelease(Release(atClosing, 180));
            Assert.That(atClosing.Processing, Is.EqualTo(BaggageProcessing.Unprocessed));
        }

        [Test]
        public void IsolationRejectsNormalBagsAndPaysForLighterOnce()
        {
            var zones = Zones();
            zones.SetIsolationWindow(10, 30);
            var normal = Bag(1, Intake);
            var hazard = Bag(2, Intake);
            hazard.SetLighter(true);
            int isolated = 0;
            zones.Isolated += _ => isolated++;
            zones.OnRelease(Release(normal, 11));
            Assert.That(normal.Processing, Is.EqualTo(BaggageProcessing.Unprocessed));
            Assert.That(normal.Body.linearVelocity.z, Is.LessThan(0f));
            zones.OnRelease(Release(hazard, 12));
            zones.OnRelease(Release(hazard, 12.2));
            Assert.That(isolated, Is.EqualTo(1));
            Assert.That(hazard.Processing, Is.EqualTo(BaggageProcessing.Isolated));
            var closed = Bag(3, Intake);
            closed.SetLighter(true);
            zones.OnRelease(Release(closed, 30));
            Assert.That(closed.Processing, Is.EqualTo(BaggageProcessing.Unprocessed));
        }

        [Test]
        public void FullPalletKeepsTheTwentyFifthBagHeldUntilItIsReleasedAgain()
        {
            var zones = Zones();
            Vector3 storage = Intake + Vector3.right * 3;
            var bags = Enumerable.Range(1, 25).Select(index => Bag(index, storage)).ToArray();
            for (int index = 0; index < 24; index++)
                zones.OnRelease(Release(bags[index], 1));
            Assert.That(zones.StoredCount, Is.EqualTo(24));
            Assert.That(bags[0].Motion, Is.EqualTo(BaggageMotion.Stored));
            Assert.That(bags[0].Body.isKinematic, Is.True);

            var extra = bags[24];
            var grips = new BeamGrips(tuning) { RetainRelease = zones.KeepHeld };
            grips.Released += zones.OnRelease;
            var aim = new Pose(storage - Vector3.forward * 0.4f, Quaternion.identity);
            var pressed = new BeamSample(aim, extra, storage, true, true, true, false, Vector3.zero);
            var released = new BeamSample(aim, extra, storage, true, false, false, true, Vector3.zero);
            var resting = new BeamSample(aim, extra, storage, true, false, false, false, Vector3.zero);
            grips.Update(pressed, default, Vector3.forward, 2);
            grips.Update(released, default, Vector3.forward, 2.1);
            grips.Update(resting, default, Vector3.forward, 2.2);
            Assert.That(grips.Occupied(0), Is.SameAs(extra));
            Assert.That(extra.Motion, Is.EqualTo(BaggageMotion.Held));
            bags[0].Take();
            Assert.That(zones.StoredCount, Is.EqualTo(23));
            grips.Update(pressed, default, Vector3.forward, 2.3);
            grips.Update(released, default, Vector3.forward, 2.4);
            Assert.That(grips.Occupied(0), Is.Null);
            Assert.That(extra.Motion, Is.EqualTo(BaggageMotion.Stored));
            Assert.That(zones.StoredCount, Is.EqualTo(24));
        }

        [UnityTest]
        public IEnumerator RestingFloorBagContributesToPileButStoredBagDoesNot()
        {
            var floor = NewObject("Pile floor");
            floor.transform.position = new Vector3(36, -0.1f, 0);
            floor.AddComponent<BoxCollider>().size = new Vector3(2, 0.2f, 2);
            var pile = NewObject("Pile").AddComponent<PileField>();
            var bag = Bag(1, new Vector3(36, 0.7f, 0.4f));
            bag.GetComponent<BoxCollider>().size = Vector3.one * 0.25f;
            pile.Track(bag);
            Assert.That(pile.LooseCount, Is.EqualTo(1));
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.That(pile.HeightToward(new Vector3(36, 1.6f, 0), Vector3.forward),
                Is.EqualTo(0.25f).Within(0.04f));
            bag.Store(new Pose(bag.Body.position, bag.Body.rotation));
            Assert.That(pile.HeightToward(new Vector3(36, 1.6f, 0), Vector3.forward), Is.Zero);
            Assert.That(pile.LooseCount, Is.Zero);
            bag.Take();
            bag.Drop(Vector3.zero);
            Assert.That(pile.LooseCount, Is.EqualTo(1));
            bag.gameObject.SetActive(false);
            Assert.That(pile.LooseCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator ShiftRunsR1ThenR2WithCarryoverAndResetsAllGameplay()
        {
            yield return SceneManager.LoadSceneAsync("Shift");
            yield return null;
            var session = Object.FindAnyObjectByType<ShiftSession>();
            Assert.That(session, Is.Not.Null);
            var loader = Object.FindAnyObjectByType<BeltLoader>();
            var zones = Object.FindAnyObjectByType<ShiftZones>();
            session.ResetSession(1000);
            session.Advance(1018);
            Assert.That(session.Phase, Is.EqualTo(ShiftPhase.Boarding));
            Assert.That(session.Flight.Drops.Count(bag => bag.Seconds < 120), Is.EqualTo(28));
            Assert.That(session.Flight.Drops.Length, Is.EqualTo(37));
            Assert.That(session.Flight.Drops.Count(bag => bag.HasLighter), Is.Zero);
            session.Advance(1023);
            var first = Object.FindObjectsByType<BaggageItem>().Single();
            Assert.That(first.DropRound, Is.EqualTo(1));
            Assert.That(first.Weight, Is.EqualTo(BaggageWeight.Light));
            first.Body.position = GameObject.Find("Storage volume").transform.position;
            zones.OnRelease(Release(first, 1024));
            Assert.That(zones.StoredCount, Is.EqualTo(1));

            session.Advance(1138);
            Assert.That(session.Phase, Is.EqualTo(ShiftPhase.FinalCall));
            session.Advance(1168);
            Assert.That(session.Phase, Is.EqualTo(ShiftPhase.DoorClose));
            Assert.That(session.Ledger.Dropped, Is.EqualTo(37));
            session.Advance(1198);
            Assert.That(session.Phase, Is.EqualTo(ShiftPhase.Settlement));
            session.Advance(1203);
            Assert.That(session.Phase, Is.EqualTo(ShiftPhase.Waiting));
            session.Advance(1226);
            Assert.That(session.Ledger.Round, Is.EqualTo(2));
            Assert.That(session.Flight.Drops.Length, Is.EqualTo(53));
            Assert.That(session.Flight.Drops.Count(bag => bag.Seconds >= 120), Is.EqualTo(13));
            Assert.That(session.Flight.Drops.Count(bag => bag.HasLighter), Is.EqualTo(11));
            Assert.That(zones.StoredCount, Is.EqualTo(1));

            first.Take();
            first.Body.position = GameObject.Find("Intake volume").transform.position;
            first.Drop(Vector3.zero);
            loader.OnRelease(Release(first, 1227));
            Assert.That(session.Ledger.RoundMass, Is.EqualTo(10f));
            Assert.That(session.Ledger.Processed, Is.Zero);
            loader.Tick(1229, 1.6f);
            session.Advance(1376);
            Assert.That(session.Ledger.Dropped, Is.EqualTo(53));
            Assert.That(Object.FindObjectsByType<BaggageItem>().Count(bag => bag.HasLighter), Is.EqualTo(11));
            session.Advance(1411);
            Assert.That(session.Phase, Is.EqualTo(ShiftPhase.Finished));
            session.ResetSession(1420);
            Assert.That(session.Phase, Is.EqualTo(ShiftPhase.Calibration));
            Assert.That(session.Ledger.TotalMass, Is.Zero);
            Assert.That(loader.LoadedCount, Is.Zero);
            Assert.That(zones.StoredCount, Is.Zero);
            Assert.That(Object.FindObjectsByType<BaggageItem>().Length, Is.Zero);
        }

        private BeltLoader Loader()
        {
            var loader = NewObject("Test loader").AddComponent<BeltLoader>();
            var mouth = Trigger("Intake", Intake);
            var exit = NewObject("Cargo exit").transform;
            exit.position = Intake + Vector3.forward * 2f;
            loader.Configure(null, mouth, exit, null, null, null);
            return loader;
        }

        private ShiftZones Zones()
        {
            var zones = NewObject("Test destinations").AddComponent<ShiftZones>();
            var storage = Trigger("Storage", Intake + Vector3.right * 3);
            zones.Configure(null, Trigger("Isolation", Intake), storage, storage.transform, null);
            return zones;
        }

        private BoxCollider Trigger(string name, Vector3 position)
        {
            var obj = NewObject(name);
            obj.transform.position = position;
            var collider = obj.AddComponent<BoxCollider>();
            collider.isTrigger = true;
            return collider;
        }

        private BaggageItem Bag(int id, Vector3 position)
        {
            var bag = NewObject($"Bag {id}").AddComponent<BaggageItem>();
            bag.Configure(BaggageWeight.Light, tuning);
            bag.Park(id, 1, new Pose(position, Quaternion.identity));
            bag.Drop(Vector3.zero);
            return bag;
        }

        private GameObject NewObject(string name)
        {
            var instance = new GameObject(name);
            objects.Add(instance);
            return instance;
        }

        private static BeamRelease Release(BaggageItem item, double now, BeamReleaseKind kind = BeamReleaseKind.Placement,
            Vector3 velocity = default) => new(item, kind, new Pose(item.Body.position, item.Body.rotation), velocity, now);
    }
}
