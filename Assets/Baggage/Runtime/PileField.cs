using System.Collections.Generic;
using UnityEngine;

namespace Baggage
{
    public sealed class PileField : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float sampleRadius = 0.4f;
        [SerializeField, Min(0)] private float sleepDelay = 3f;
        [SerializeField, Min(0.01f)] private float restSpeed = 0.12f;
        [SerializeField] private float floorY;
        private readonly HashSet<BaggageItem> loose = new();
        internal bool AutomaticSleep { get; set; } = true;
        public int LooseCount => loose.Count;

        public void Track(BaggageItem item) => item.TrackRestOn(this);

        internal void SetLoose(BaggageItem item, bool present)
        {
            if (present)
                loose.Add(item);
            else
                loose.Remove(item);
        }

        private void FixedUpdate()
        {
            float after = AutomaticSleep ? sleepDelay : float.PositiveInfinity;
            foreach (var item in loose)
                item.ObserveRest(Time.fixedDeltaTime, after, restSpeed);
        }

        public float HeightToward(Vector3 position, Vector3 direction)
        {
            Vector3 center = position + direction * sampleRadius;
            float height = 0;
            foreach (var item in loose)
            {
                if (!item.Settled)
                    continue;
                Bounds box = item.SettledBounds;
                float x = Mathf.Clamp(center.x, box.min.x, box.max.x) - center.x;
                float z = Mathf.Clamp(center.z, box.min.z, box.max.z) - center.z;
                if (x * x + z * z <= sampleRadius * sampleRadius)
                    height = Mathf.Max(height, box.max.y - floorY);
            }
            return height;
        }
    }
}
