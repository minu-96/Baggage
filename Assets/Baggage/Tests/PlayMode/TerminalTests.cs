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
            Assert.That(guidance.text, Does.Contain("right A"));

            session.BeginShift(1200);
            session.Advance(1203);
            Assert.That(session.Phase, Is.EqualTo(ShiftPhase.Boarding));
            Assert.That(board.text, Does.Contain("03:00").And.Contain("KE1207"));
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
            Assert.That(mouth.size, Is.EqualTo(new Vector3(0.92f, 0.60f, 0.60f)));
            var bag = bags.First(candidate => candidate.Weight == BaggageWeight.Heavy);
            Vector3 aim = mouth.transform.position + Vector3.right * 0.45f;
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
