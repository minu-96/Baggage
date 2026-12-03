using NUnit.Framework;
using UnityEngine;

namespace Baggage.Tests
{
    public sealed class ShiftRuleTests
    {
        [Test]
        public void FinalCallAndDoorCloseUseActualSecondsAndDisplayMinutes()
        {
            var flight = ScriptableObject.CreateInstance<ShiftSchedule>();
            try
            {
                flight.Configure("KE1207", 9 * 60 + 21, System.Array.Empty<ScheduledBag>());
                Assert.That(flight.DuringWork(119.999), Is.EqualTo(ShiftPhase.Boarding));
                Assert.That(flight.DuringWork(120), Is.EqualTo(ShiftPhase.FinalCall));
                Assert.That(flight.DuringWork(150), Is.EqualTo(ShiftPhase.DoorClose));
                Assert.That(flight.DuringWork(180), Is.EqualTo(ShiftPhase.Settlement));
                Assert.That(flight.DisplayTime(0), Is.EqualTo("09:00"));
                Assert.That(flight.DisplayTime(120), Is.EqualTo("09:14"));
                Assert.That(flight.DisplayTime(180), Is.EqualTo("09:21"));
            }
            finally
            {
                Object.DestroyImmediate(flight);
            }
        }

        [Test]
        public void ProvisionalCreditsRollBackAndFinalBagIdsCannotPayTwice()
        {
            var ledger = new ShiftLedger();
            ledger.BeginRound(1);
            ledger.RegisterDrop();
            Assert.That(ledger.Admit(1, 1, 23), Is.True);
            Assert.That(ledger.Rate, Is.EqualTo(1f));
            Assert.That(ledger.Cancel(1), Is.True);
            Assert.That(ledger.Cancel(1), Is.False);
            Assert.That(ledger.RoundMass, Is.Zero);
            Assert.That(ledger.Processed, Is.Zero);
            Assert.That(ledger.Admit(1, 1, 23), Is.True);
            Assert.That(ledger.Confirm(1), Is.True);
            Assert.That(ledger.Admit(1, 1, 23), Is.False);
            Assert.That(ledger.Cancel(1), Is.False);
            Assert.That(ledger.TotalMass, Is.EqualTo(23f));
        }

        [Test]
        public void CarryoverPaysWithoutChangingTheNextFlightsRate()
        {
            var ledger = new ShiftLedger();
            ledger.BeginRound(2);
            ledger.RegisterDrop();
            ledger.RegisterDrop();
            ledger.Admit(10, 1, 23);
            ledger.Confirm(10);
            Assert.That(ledger.Rate, Is.Zero);
            Assert.That(ledger.RoundMass, Is.EqualTo(23f));
            ledger.Admit(11, 2, 10);
            ledger.Confirm(11);
            Assert.That(ledger.Rate, Is.EqualTo(0.5f));
            Assert.That(ledger.RoundMass, Is.EqualTo(33f));
        }

        [TestCase(0f, 1.5f)]
        [TestCase(0.25f, 1.2f)]
        [TestCase(0.5f, 0.9f)]
        [TestCase(0.75f, 0.6f)]
        [TestCase(2f, 0.6f)]
        public void PileSpeedUsesTheHeightFormulaAndFloor(float height, float expected)
        {
            Assert.That(WorkshopPath.SpeedForHeight(1.5f, height, 0.8f, 0.4f),
                Is.EqualTo(expected).Within(0.0001f));
        }
    }
}
