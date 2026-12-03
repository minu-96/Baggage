using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Baggage.Tests
{
    public sealed class CoreJourneyTests
    {
        [UnityTest]
        public IEnumerator CoreCompletesR3WithTwelveModelsAndResetsTheExpandedBay()
        {
            yield return SceneManager.LoadSceneAsync("Core");
            yield return null;
            var session = Object.FindAnyObjectByType<ShiftSession>();
            var loader = Object.FindAnyObjectByType<BeltLoader>();
            var zones = Object.FindAnyObjectByType<ShiftZones>();
            var loadingStation = GameObject.Find("Loading station").transform;
            var isolation = GameObject.Find("Lighter isolation bin").transform;
            var results = GameObject.Find("Pay and performance panel").transform.parent
                .Find("Pay and performance").GetComponent<TMP_Text>();
            float initialBeltX = loader.transform.position.x;
            float initialIsolationX = isolation.position.x;
            session.ResetSession(1000);

            session.Advance(1168);
            Assert.That(session.Ledger.Dropped, Is.EqualTo(37));
            var firstFlightBags = Object.FindObjectsByType<BaggageItem>();
            Assert.That(firstFlightBags.Select(bag => bag.name).Distinct().Count(), Is.EqualTo(12));
            Assert.That(firstFlightBags.Select(bag => bag.transform.Find("Replaceable Visual")
                .GetComponent<MeshFilter>().sharedMesh).Distinct().Count(), Is.EqualTo(12));
            var visuals = firstFlightBags.Select(bag => bag.transform.Find("Replaceable Visual")).ToArray();
            Assert.That(visuals.All(visual =>
            {
                var mesh = visual.GetComponent<MeshFilter>().sharedMesh;
                return mesh.subMeshCount == 1 && mesh.colors32.Length == mesh.vertexCount;
            }), Is.True);
            var materials = visuals.SelectMany(visual => visual.GetComponent<MeshRenderer>().sharedMaterials).Distinct().ToArray();
            Assert.That(materials.Length, Is.EqualTo(1));
            Assert.That(materials[0].enableInstancing, Is.True);
            Assert.That(firstFlightBags.Where(bag => bag.Weight == BaggageWeight.Heavy)
                .All(bag => bag.Body.mass == 23f), Is.True);
            Assert.That(firstFlightBags.Where(bag => bag.Weight == BaggageWeight.Light)
                .All(bag => bag.Body.mass == 10f), Is.True);
            Credit(session, 19);
            session.Advance(1198);
            Assert.That(session.Phase, Is.EqualTo(ShiftPhase.Settlement));
            session.Advance(1203);
            Assert.That(session.Phase, Is.EqualTo(ShiftPhase.Waiting));

            session.Advance(1376);
            Assert.That(session.Ledger.Round, Is.EqualTo(2));
            Assert.That(session.Ledger.Dropped, Is.EqualTo(53));
            Credit(session, 27);
            session.Advance(1434);
            Assert.That(session.Ledger.Round, Is.EqualTo(3));
            Assert.That(session.Phase, Is.EqualTo(ShiftPhase.Boarding));
            Assert.That(session.Flight.Flight, Is.EqualTo("JL0954"));
            Assert.That(session.Flight.WorkSeconds, Is.EqualTo(170f));
            Assert.That(session.Flight.Drops.Count(bag => bag.Seconds < 110), Is.EqualTo(40));
            Assert.That(session.Flight.Drops.Count(bag => bag.Seconds >= 110), Is.EqualTo(13));
            Assert.That(session.Flight.Drops.Last().Seconds, Is.LessThanOrEqualTo(139f));
            Assert.That(loader.transform.position.x, Is.EqualTo(initialBeltX + 0.5f).Within(0.001f));
            Assert.That(isolation.position.x, Is.EqualTo(initialIsolationX + 0.5f).Within(0.001f));
            Assert.That(loadingStation.position.x, Is.EqualTo(3.5f).Within(0.001f));

            session.Advance(1544);
            Assert.That(session.Phase, Is.EqualTo(ShiftPhase.FinalCall));
            session.Advance(1574);
            Assert.That(session.Phase, Is.EqualTo(ShiftPhase.DoorClose));
            Assert.That(session.Ledger.Dropped, Is.EqualTo(53));
            Assert.That(Object.FindObjectsByType<BaggageItem>()
                .Count(bag => bag.DropRound == 3 && bag.HasLighter), Is.EqualTo(11));
            session.Advance(1604);
            Assert.That(session.Phase, Is.EqualTo(ShiftPhase.Settlement));
            session.Advance(1609);
            Assert.That(session.Phase, Is.EqualTo(ShiftPhase.Finished));
            Assert.That(session.Ledger.EndReason, Is.EqualTo(ShiftEndReason.Completed));
            Assert.That(results.text, Does.Contain("REACHED R3").And.Contain("TOTAL PAY"));
            Assert.That(Object.FindObjectsByType<BaggageItem>().Length, Is.Positive);

            session.ResetSession(1610);
            Assert.That(session.Phase, Is.EqualTo(ShiftPhase.Calibration));
            Assert.That(Object.FindObjectsByType<BaggageItem>().Length, Is.Zero);
            Assert.That(loader.transform.position.x, Is.EqualTo(initialBeltX).Within(0.001f));
            Assert.That(loadingStation.position.x, Is.EqualTo(3f).Within(0.001f));
            Assert.That(loader.LoadedCount, Is.Zero);
            Assert.That(zones.StoredCount, Is.Zero);
            Assert.That(session.Ledger.TotalMass, Is.Zero);
            Assert.That(session.Ledger.EndReason, Is.EqualTo(ShiftEndReason.InProgress));
        }

        [UnityTest]
        public IEnumerator ConsecutiveShortfallsEndAtR2AndRetainTheFloor()
        {
            yield return SceneManager.LoadSceneAsync("Core");
            yield return null;
            var session = Object.FindAnyObjectByType<ShiftSession>();
            session.ResetSession(1000);
            session.Advance(1203);
            Assert.That(session.Phase, Is.EqualTo(ShiftPhase.Waiting));
            Assert.That(session.Ledger.ConsecutiveShortfalls, Is.EqualTo(1));
            session.Advance(1406);
            Assert.That(session.Phase, Is.EqualTo(ShiftPhase.Settlement));
            Assert.That(session.Ledger.EndReason, Is.EqualTo(ShiftEndReason.ConsecutiveShortfall));
            session.Advance(1411);
            Assert.That(session.Phase, Is.EqualTo(ShiftPhase.Finished));
            Assert.That(session.Ledger.Round, Is.EqualTo(2));
            session.Advance(1609);
            Assert.That(session.Ledger.Round, Is.EqualTo(2));
            Assert.That(Object.FindObjectsByType<BaggageItem>().Length, Is.EqualTo(90));
        }

        private static void Credit(ShiftSession session, int count)
        {
            var current = Object.FindObjectsByType<BaggageItem>()
                .Where(bag => bag.DropRound == session.Ledger.Round && !bag.HasLighter)
                .OrderBy(bag => bag.Id).Take(count).ToArray();
            Assert.That(current.Length, Is.EqualTo(count));
            foreach (var bag in current)
            {
                session.Ledger.Admit(bag.Id, bag.DropRound, bag.Body.mass);
                session.Ledger.Confirm(bag.Id);
                bag.CompleteLoading();
            }
        }
    }
}
