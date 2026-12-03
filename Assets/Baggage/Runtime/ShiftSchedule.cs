using System;
using UnityEngine;

namespace Baggage
{
    public enum ShiftPhase { Calibration, Assignment, Boarding, FinalCall, DoorClose, Settlement, Waiting, Finished }

    [Serializable]
    public struct ScheduledBag
    {
        [Min(0)] public float Seconds;
        public BaggageWeight Weight;
        public bool HasLighter;
        [Range(0, 2)] public int Outlet;
        public float Yaw;
    }

    [CreateAssetMenu(menuName = "BAGGAGE/Flight Schedule")]
    public sealed class ShiftSchedule : ScriptableObject
    {
        [field: SerializeField] public string Flight { get; private set; }
        [field: SerializeField, Range(0, 1439)] public int DepartureMinute { get; private set; }
        [field: SerializeField, Min(1)] public float WorkDistance { get; private set; } = 3f;
        [field: SerializeField, Min(1)] public float WorkSeconds { get; private set; } = 180;
        [field: SerializeField, Min(0)] public float FinalCallLead { get; private set; } = 60;
        [field: SerializeField, Min(0)] public float DoorCloseLead { get; private set; } = 30;
        [field: SerializeField, Min(0)] public float AssignmentSeconds { get; private set; } = 3;
        [field: SerializeField, Min(0)] public float SettlementSeconds { get; private set; } = 5;
        [field: SerializeField, Min(0)] public float WaitingSeconds { get; private set; } = 20;
        [field: SerializeField, Min(1)] public float ClockScale { get; private set; } = 7;
        [field: SerializeField, Min(0)] public float WarningSeconds { get; private set; } = 0.7f;
        [field: SerializeField] public ScheduledBag[] Drops { get; private set; }

        public void Configure(string flight, int departureMinute, ScheduledBag[] drops,
            float workSeconds = 180, float workDistance = 3f)
        {
            Flight = flight;
            DepartureMinute = departureMinute;
            Drops = drops;
            WorkSeconds = workSeconds;
            WorkDistance = workDistance;
        }

        public ShiftPhase DuringWork(double elapsed)
        {
            if (elapsed >= WorkSeconds)
                return ShiftPhase.Settlement;
            if (elapsed >= WorkSeconds - DoorCloseLead)
                return ShiftPhase.DoorClose;
            return elapsed >= WorkSeconds - FinalCallLead ? ShiftPhase.FinalCall : ShiftPhase.Boarding;
        }

        public string DisplayTime(double elapsed)
        {
            double remaining = Math.Max(0, WorkSeconds - Math.Max(0, elapsed));
            int minutes = (DepartureMinute - (int)Math.Ceiling(remaining * ClockScale / 60d) + 1440) % 1440;
            return $"{minutes / 60:00}:{minutes % 60:00}";
        }
    }
}
