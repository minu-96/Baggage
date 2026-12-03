using System.Collections.Generic;

namespace Baggage
{
    public sealed class ShiftLedger
    {
        private readonly Dictionary<int, (bool final, int origin, float mass)> entries = new();
        public int Round { get; private set; }
        public int Dropped { get; private set; }
        public int Processed { get; private set; }
        public float RoundMass { get; private set; }
        public float TotalMass { get; private set; }
        public float Rate => Dropped > 0 ? (float)Processed / Dropped : 0f;

        public void BeginRound(int round)
        {
            Round = round;
            Dropped = 0;
            Processed = 0;
            RoundMass = 0;
        }

        public void RegisterDrop() => Dropped++;

        public bool Admit(int id, int origin, float mass)
        {
            if (entries.ContainsKey(id))
                return false;
            entries.Add(id, (false, origin, mass));
            Add(origin, mass);
            return true;
        }

        public bool Confirm(int id)
        {
            if (!entries.TryGetValue(id, out var entry) || entry.final)
                return false;
            entries[id] = (true, entry.origin, entry.mass);
            return true;
        }

        public bool Cancel(int id)
        {
            if (!entries.TryGetValue(id, out var entry) || entry.final)
                return false;
            entries.Remove(id);
            Add(entry.origin, -entry.mass);
            return true;
        }

        private void Add(int origin, float mass)
        {
            RoundMass += mass;
            TotalMass += mass;
            if (origin == Round)
                Processed += mass > 0 ? 1 : -1;
        }

        public void Reset()
        {
            entries.Clear();
            TotalMass = 0;
            BeginRound(0);
        }
    }
}
