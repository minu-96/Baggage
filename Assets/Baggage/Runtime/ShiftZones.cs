using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Baggage
{
    public sealed class ShiftZones : MonoBehaviour
    {
        [SerializeField] private BeamSystem beamSystem;
        [SerializeField] private BoxCollider isolationMouth;
        [SerializeField] private BoxCollider storageMouth;
        [SerializeField] private Transform storageOrigin;
        [SerializeField] private TMP_Text storageLabel;
        [SerializeField, Min(1)] private int capacity = 24;
        [SerializeField, Min(1)] private int columns = 4;
        [SerializeField, Min(1)] private int rowsPerLayer = 3;
        [SerializeField] private Vector3 cellSize = new(0.40f, 0.30f, 0.35f);
        [SerializeField, Min(0)] private float positionTolerance = 0.07f;
        [SerializeField] private bool koreanStorage;
        private readonly Dictionary<BaggageItem, int> stored = new();
        private double isolationOpensAt = double.PositiveInfinity;
        private double isolationClosesAt = double.PositiveInfinity;

        public int StoredCount => stored.Count;
        public event Action<BaggageItem> Isolated;

        public void Configure(BeamSystem beams, BoxCollider isolation, BoxCollider storage, Transform origin,
            TMP_Text label)
        {
            beamSystem = beams;
            isolationMouth = isolation;
            storageMouth = storage;
            storageOrigin = origin;
            storageLabel = label;
        }

        public void ConfigureTerminalStorage(Vector3 storageCellSize)
        {
            cellSize = storageCellSize;
            koreanStorage = true;
        }

        private void Start()
        {
            if (beamSystem != null)
            {
                beamSystem.Grips.RetainRelease = KeepHeld;
                beamSystem.Grips.Released += OnRelease;
            }
            RefreshLabel();
        }

        private void OnDestroy()
        {
            ClearStorage();
            if (beamSystem != null && beamSystem.Grips != null)
            {
                beamSystem.Grips.Released -= OnRelease;
                if (beamSystem.Grips.RetainRelease == KeepHeld)
                    beamSystem.Grips.RetainRelease = null;
            }
        }

        public void SetIsolationWindow(double opensAt, double closesAt)
        {
            isolationOpensAt = opensAt;
            isolationClosesAt = closesAt;
        }

        public bool KeepHeld(BeamRelease release) =>
            release.Kind == BeamReleaseKind.Placement && stored.Count >= capacity &&
            Inside(storageMouth, release.Pose.position);

        public void OnRelease(BeamRelease release)
        {
            if (release.Kind != BeamReleaseKind.Placement || release.PositionError > positionTolerance)
                return;
            var item = release.Item;
            if (item.Motion != BaggageMotion.Loose || item.Processing != BaggageProcessing.Unprocessed)
                return;

            if (Inside(storageMouth, release.Pose.position))
            {
                if (stored.Count < capacity)
                    Add(item);
                return;
            }

            if (!Inside(isolationMouth, release.Pose.position))
                return;
            if (item.HasLighter && release.Time >= isolationOpensAt && release.Time < isolationClosesAt)
            {
                item.Isolate();
                Isolated?.Invoke(item);
            }
            else
            {
                item.Body.linearVelocity = -isolationMouth.transform.forward * 0.9f + Vector3.up * 0.22f;
            }
        }

        private static bool Inside(BoxCollider zone, Vector3 point) => zone != null &&
            new Bounds(zone.center, zone.size).Contains(zone.transform.InverseTransformPoint(point));

        private void Add(BaggageItem item)
        {
            int slot = 0;
            while (stored.ContainsValue(slot))
                slot++;

            int layerSize = columns * rowsPerLayer;
            var offset = new Vector3((slot % columns - (columns - 1) * 0.5f) * cellSize.x,
                slot / layerSize * cellSize.y + item.GetComponent<BoxCollider>().size.y * 0.5f,
                (slot % layerSize / columns - (rowsPerLayer - 1) * 0.5f) * cellSize.z);
            var rotation = storageOrigin.rotation;
            item.Store(new Pose(storageOrigin.TransformPoint(offset), rotation));
            stored.Add(item, slot);
            item.Retrieved += Remove;
            RefreshLabel();
        }

        private void Remove(BaggageItem item)
        {
            stored.Remove(item);
            item.Retrieved -= Remove;
            RefreshLabel();
        }

        public void ClearStorage()
        {
            foreach (var item in stored.Keys)
                if (item != null)
                    item.Retrieved -= Remove;
            stored.Clear();
            RefreshLabel();
        }

        private void RefreshLabel()
        {
            if (storageLabel != null)
                storageLabel.SetText(koreanStorage ? "보관 {0:0}/{1:0}" : "STORAGE  {0:0}/{1:0}", (float)StoredCount, (float)capacity);
        }
    }
}
