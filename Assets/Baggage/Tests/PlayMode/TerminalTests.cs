using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Baggage.Tests
{
    public sealed class TerminalTests
    {
        [UnityTearDown]
        public IEnumerator UnloadTerminal()
        {
            var terminal = SceneManager.GetSceneByName("Terminal");
            if (!terminal.isLoaded)
                yield break;
            var empty = SceneManager.CreateScene("After Terminal test");
            SceneManager.SetActiveScene(empty);
            yield return SceneManager.UnloadSceneAsync(terminal);
        }

        [Test]
        public void AnalogTravelPreservesFullSpeedAndScalesPrecisionInput()
        {
            Assert.That(WorkshopPath.StickScale(new Vector2(0.1f, 0.1f), 0.2f), Is.Zero);
            Assert.That(WorkshopPath.StickScale(new Vector2(0.6f, 0), 0.2f), Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(WorkshopPath.StickScale(Vector2.one, 0.2f), Is.EqualTo(1f));
        }

        [Test]
        public void NearEdgeBeamAssistanceStopsAtWallsAndRange()
        {
            var surface = new GameObject("Beam target");
            var obstruction = new GameObject("Beam obstruction");
            try
            {
                Vector3 origin = new Vector3(20f, 12f, 20f);
                surface.transform.position = origin + new Vector3(0.068f, 0f, 0.50f);
                surface.AddComponent<BoxCollider>().size = Vector3.one * 0.1f;
                var bag = surface.AddComponent<BaggageItem>();
                var wall = obstruction.AddComponent<BoxCollider>();
                wall.size = new Vector3(0.015f, 0.12f, 0.03f);
                obstruction.transform.position = origin + new Vector3(0.009f, 0, 0.24f);
                wall.enabled = false;
                Physics.SyncTransforms();

                Assert.That(BeamSystem.ResolveTarget(origin, Vector3.forward, 1f, 0f, out _), Is.Null);
                Assert.That(BeamSystem.ResolveTarget(origin, Vector3.forward, 0.4f, 0.022f, out _), Is.Null);
                Assert.That(BeamSystem.ResolveTarget(origin, Vector3.forward, 1f, 0.022f, out _), Is.SameAs(bag));
                obstruction.transform.position = origin + new Vector3(0f, 0, 0.80f);
                wall.enabled = true;
                Physics.SyncTransforms();
                Assert.That(BeamSystem.ResolveTarget(origin, Vector3.forward, 1f, 0.022f, out _), Is.SameAs(bag));
                obstruction.transform.position = origin + new Vector3(0.009f, 0, 0.24f);
                Physics.SyncTransforms();
                Assert.That(BeamSystem.ResolveTarget(origin, Vector3.forward, 1f, 0.022f, out _), Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(surface);
                Object.DestroyImmediate(obstruction);
            }
        }

        [Test]
        public void ThrowAssistAddsBoundedLiftAndPreservesReleaseSpeed()
        {
            var velocity = Vector3.right * 7;
            var toward = new Vector3(3.0f, 0.10f, 0.2f);
            var launch = BeltLoader.AssistTrajectory(velocity, toward, 9.81f, 12);
            Assert.That(launch.y, Is.GreaterThan(0.3f));
            Assert.That(launch.magnitude, Is.EqualTo(velocity.magnitude).Within(0.001f));
            Assert.That(Vector3.Angle(launch, velocity), Is.LessThanOrEqualTo(12.01f));
            Assert.That(BeltLoader.AssistTrajectory(Vector3.back * 6, toward, 9.81f, 12), Is.EqualTo(Vector3.back * 6));
            Assert.That(BeltLoader.AssistTrajectory(Vector3.down * 5, toward, 9.81f, 12), Is.EqualTo(Vector3.down * 5));
        }

        [UnityTest]
        public IEnumerator ForwardThrowReachesABeltThreeMetersAwayInPhysics()
        {
            var gear = new GameObject("Throwing test belt");
            var bagRoot = new GameObject("Throwing test bag");
            var tuning = ScriptableObject.CreateInstance<BeamTuning>();
            try
            {
                Vector3 start = new Vector3(16f, 9f, 8f);
                var trigger = new GameObject("Throwing test mouth");
                trigger.transform.SetParent(gear.transform);
                trigger.transform.position = start + Vector3.right * 3f;
                var intake = trigger.AddComponent<BoxCollider>();
                intake.size = new Vector3(0.93f, 0.75f, 1.18f);
                intake.isTrigger = true;

                var belt = gear.AddComponent<BeltLoader>();
                belt.Configure(null, intake, trigger.transform, null, null, null);
                belt.ConfigureTerminalIntake(0.10f, 12f);
                var bag = bagRoot.AddComponent<BaggageItem>();
                bagRoot.GetComponent<BoxCollider>().size = new Vector3(0.345f, 0.396f, 0.285f);
                bag.Configure(BaggageWeight.Light, tuning);
                var pose = new Pose(start, Quaternion.identity);
                bag.Park(91, 1, pose);
                Vector3 swing = Vector3.right * 3.3f;
                Vector3 velocity = BeltLoader.AssistTrajectory(swing * 2.15f, intake.transform.position - start, 9.81f, 12f);
                bag.Drop(velocity);
                belt.OnRelease(new BeamRelease(bag, BeamReleaseKind.Throw, pose, velocity, Time.unscaledTimeAsDouble));

                yield return new WaitForSecondsRealtime(1.25f);
                Assert.That(belt.ThrowAttempts, Is.EqualTo(1));
                Assert.That(belt.ThrowHits, Is.EqualTo(1));
            }
            finally
            {
                Object.Destroy(gear);
                Object.Destroy(bagRoot);
                Object.Destroy(tuning);
            }
        }

        [UnityTest]
        public IEnumerator TerminalWaitsForStartAndR1UsesTwelveBakedModels()
        {
            yield return SceneManager.LoadSceneAsync("Terminal");
            yield return null;
            var session = Object.FindAnyObjectByType<ShiftSession>();
            var belt = Object.FindAnyObjectByType<BeltLoader>();
            var board = GameObject.Find("Departures").GetComponent<TMP_Text>();
            var guidance = GameObject.Find("Station instructions").GetComponent<TMP_Text>();
            session.ResetSession(1000);
            session.Advance(1200);
            Assert.That(session.Phase, Is.EqualTo(ShiftPhase.Calibration));
            Assert.That(session.Ledger.Dropped, Is.Zero);
            Assert.That(belt.Open(1200), Is.False);
            Assert.That(guidance.text, Does.Contain("오른쪽 A"));
            Assert.That(guidance.font.HasCharacter('근'), Is.True);
            Assert.That(guidance.font.HasCharacter('무'), Is.True);

            session.BeginShift(1200);
            session.Advance(1203);
            Assert.That(session.Phase, Is.EqualTo(ShiftPhase.Boarding));
            Assert.That(board.text, Does.Contain("03:00").And.Contain("화물 적재").And.Contain("KE1207"));
            session.Advance(1352);
            var bags = Object.FindObjectsByType<BaggageItem>();
            Assert.That(bags.Length, Is.EqualTo(37));
            var models = bags.Select(bag => bag.transform.Find("Replaceable Visual")).ToArray();
            Assert.That(models.Select(model => model.GetComponent<MeshFilter>().sharedMesh).Distinct().Count(), Is.EqualTo(12));
            Assert.That(models.All(model =>
            {
                var mesh = model.GetComponent<MeshFilter>().sharedMesh;
                return mesh.subMeshCount == 1 && mesh.colors32.Length == mesh.vertexCount &&
                    model.GetComponent<MeshRenderer>().sharedMaterials.Length == 1;
            }));

            session.Advance(1353);
            Assert.That(session.Phase, Is.EqualTo(ShiftPhase.DoorClose));
            Assert.That(board.text, Does.Contain("00:30"));
            var mouth = belt.transform.Find("Intake volume").GetComponent<BoxCollider>();
            Assert.That(mouth.size, Is.EqualTo(new Vector3(1.18f, 0.75f, 0.93f)));
            var guide = mouth.GetComponentInChildren<LineRenderer>(true);
            Assert.That(guide.positionCount, Is.EqualTo(16));
            Assert.That(guide.GetPosition(0), Is.EqualTo(mouth.center - mouth.size * 0.5f));
            float tallest = bags.Max(candidate => candidate.GetComponent<BoxCollider>().size.y);
            Assert.That(tallest, Is.GreaterThan(0.45f));
            var chute = GameObject.Find("Chute").transform;
            float outletHeight = chute.Find("Outlet 1").position.y;
            float hoodBottom = chute.Find("Overhead chute").GetComponent<BoxCollider>().bounds.min.y;
            Assert.That(outletHeight + tallest * 0.5f, Is.LessThan(hoodBottom));
            Assert.That(chute.Find("Outlet 1/Drop indicator").position.y, Is.EqualTo(0.015f).Within(0.001f));
            var bag = bags.First(candidate => candidate.Weight == BaggageWeight.Heavy);
            // The shell contacts the guide although its center sits a few centimeters outside.
            Vector3 aim = mouth.transform.position + Vector3.right * 0.65f;
            bag.Body.position = aim;
            belt.OnRelease(new BeamRelease(bag, BeamReleaseKind.Placement, new Pose(aim, Quaternion.identity), Vector3.zero, 1354, 0.08f));
            Assert.That(belt.Ready(1354), Is.True);
            belt.OnRelease(new BeamRelease(bag, BeamReleaseKind.Placement, new Pose(aim, Quaternion.identity), Vector3.zero, 1354, 0.02f));
            Assert.That(belt.Ready(1354), Is.False);
            Assert.That(bag.Processing, Is.EqualTo(BaggageProcessing.Provisional));
            session.Advance(1383);
            Assert.That(bag.Processing, Is.EqualTo(BaggageProcessing.Loaded));
            Assert.That(session.Ledger.Processed, Is.EqualTo(1));

            session.ResetSession(1384);
            Assert.That(session.Phase, Is.EqualTo(ShiftPhase.Calibration));
            Assert.That(belt.LoadedCount, Is.Zero);
            Assert.That(Object.FindObjectsByType<BaggageItem>().Length, Is.Zero);
        }
    }
}
