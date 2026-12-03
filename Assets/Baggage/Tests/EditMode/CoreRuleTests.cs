using NUnit.Framework;

namespace Baggage.Tests
{
    public sealed class CoreRuleTests
    {
        [TestCase(1, 1, 2, ShiftEndReason.ConsecutiveShortfall)]
        [TestCase(1, 2, 1, ShiftEndReason.Completed)]
        [TestCase(2, 1, 1, ShiftEndReason.ConsecutiveShortfall)]
        [TestCase(2, 2, 1, ShiftEndReason.Completed)]
        [TestCase(2, 2, 2, ShiftEndReason.Completed)]
        public void SettledFlightsApplyTheStrictHalfThresholdAndThreeRoundLimit(int first, int second, int third,
            ShiftEndReason expected)
        {
            var ledger = new ShiftLedger();
            int[] scores = { first, second, third };
            for (int i = 0; i < scores.Length && ledger.EndReason == ShiftEndReason.InProgress; i++)
            {
                ledger.BeginRound(i + 1);
                for (int drop = 0; drop < 4; drop++)
                    ledger.RegisterDrop();
                for (int placed = 0; placed < scores[i]; placed++)
                {
                    int id = i * 4 + placed;
                    ledger.Admit(id, i + 1, 10);
                    ledger.Confirm(id);
                }

                ledger.SettleRound(0.5f, ShiftSession.MaxRounds);
                int streak = ledger.ConsecutiveShortfalls;
                ledger.SettleRound(0.5f, ShiftSession.MaxRounds);
                Assert.That(ledger.ConsecutiveShortfalls, Is.EqualTo(streak));
            }

            Assert.That(ledger.EndReason, Is.EqualTo(expected));
            Assert.That(ledger.Round, Is.EqualTo(first < 2 && second < 2 ? 2 : 3));
            ledger.Reset();
            Assert.That(ledger.ConsecutiveShortfalls, Is.Zero);
            Assert.That(ledger.TotalMass, Is.Zero);
            Assert.That(ledger.EndReason, Is.EqualTo(ShiftEndReason.InProgress));
        }
    }
}
