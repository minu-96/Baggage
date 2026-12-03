using NUnit.Framework;
using UnityEngine;

namespace Baggage.Tests
{
    public sealed class WorkshopRuleTests
    {
        [Test]
        public void TranslationStaysInCorridorBetweenTheStations()
        {
            var start = new Vector3(3f, 0f, 6f);
            var end = start + Vector3.right * 3f;
            Assert.That(WorkshopPath.Constrain(start - Vector3.right, start, end, 0.48f), Is.EqualTo(start));
            Assert.That(WorkshopPath.Constrain(end + Vector3.right, start, end, 0.48f), Is.EqualTo(end));
            var side = WorkshopPath.Constrain(start + new Vector3(1f, 1f, 3f), start, end, 0.48f);
            Assert.That(side.x, Is.EqualTo(4f).Within(0.0001f));
            Assert.That(side.y, Is.EqualTo(0f));
            Assert.That(side.z, Is.EqualTo(6.48f).Within(0.0001f));
        }
    }
}
