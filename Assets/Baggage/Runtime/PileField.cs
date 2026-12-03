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
        private readonly List<BaggageItem> items = new();

        public void Track(BaggageItem item)
        {
            item.Body.sleepThreshold = 0f;
            items.Add(item);
        }

        private void FixedUpdate()
        {
            foreach (var item in items)
                if (item != null && item.gameObject.activeInHierarchy)
                    item.ObserveRest(Time.fixedDeltaTime, sleepDelay, restSpeed);
        }

        public float HeightToward(Vector3 position, Vector3 direction)
        {
            Vector3 center = position + direction * sampleRadius;
            float height = 0;
            foreach (var item in items)
            {
                if (item == null || !item.gameObject.activeInHierarchy ||
                    item.Motion != BaggageMotion.Loose || !item.Settled)
                    continue;
                Bounds box = item.WorldBounds;
                float x = Mathf.Clamp(center.x, box.min.x, box.max.x) - center.x;
                float z = Mathf.Clamp(center.z, box.min.z, box.max.z) - center.z;
                if (x * x + z * z <= sampleRadius * sampleRadius)
                    height = Mathf.Max(height, box.max.y - floorY);
            }
            return height;
        }
    }
}
