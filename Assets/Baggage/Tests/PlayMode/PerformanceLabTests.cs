using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Baggage.Tests
{
    public sealed class PerformanceLabTests
    {
        [UnityTest]
        public IEnumerator CapturesAllTwelveCasesAndReturnsThePoolToIdle()
        {
            yield return SceneManager.LoadSceneAsync("Performance");
            yield return null;
            var lab = UnityEngine.Object.FindAnyObjectByType<PerformanceLab>();
            var pile = UnityEngine.Object.FindAnyObjectByType<PileField>();
            Assert.That(lab, Is.Not.Null);
            Assert.That(pile, Is.Not.Null);

            string path = Environment.GetEnvironmentVariable("BAGGAGE_PERF_CSV") ??
                Path.Combine(Application.temporaryCachePath, "baggage-editor-benchmark.csv");
            yield return lab.Run(0.35f, 0.35f, path);
            string[] lines = File.ReadAllLines(path);
            Assert.That(lines[0], Is.EqualTo(PerformanceLab.CsvHeader));
            Assert.That(lines.Length, Is.EqualTo(13));
            var rows = lines.Skip(1).Select(line => line.Split(',')).ToArray();
            Assert.That(rows.All(row => row.Length == 16 && int.Parse(row[7]) > 0), Is.True);
            foreach (int count in PerformanceLab.Counts)
            {
                var group = rows.Where(row => int.Parse(row[2]) == count).ToArray();
                Assert.That(group.Length, Is.EqualTo(3));
                Assert.That(group.Single(row => row[3] == "Awake")[4], Is.EqualTo(count.ToString()));
                Assert.That(group.Single(row => row[3] == "Sleeping")[4], Is.EqualTo("0"));
                Assert.That(group.Single(row => row[3] == "Impact")[4], Is.EqualTo("0"));
            }
            Assert.That(rows.Where(row => row[3] == "Impact").Any(row => int.Parse(row[5]) > 0), Is.True,
                "The physical probe should wake at least one sleeping bag.");
            Assert.That(lab.ActiveCount, Is.Zero);
            Assert.That(pile.LooseCount, Is.Zero);
        }
    }
}
