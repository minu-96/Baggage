using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Baggage
{
    internal enum LoaderSignal { Placed, Thrown, Busy, Unsettled, Missed }

    public sealed class BeltLoader : MonoBehaviour
    {
        private struct Flight
        {
            public BaggageItem Item;
            public int BagId;
            public bool Eligible;
            public double Expires;
            public Vector3 Previous;
        }

        private struct Cargo
        {
            public BaggageItem Item;
            public Pose Origin;
            public float Elapsed;
            public bool Returning;
        }

        [SerializeField] private BeamSystem beamSystem;
        [SerializeField] private BoxCollider mouth;
        [SerializeField] private Transform cargoExit;
        [SerializeField] private GameObject readyLamp;
        [SerializeField] private GameObject busyLamp;
        [SerializeField] private TMP_Text tally;
        [SerializeField, Min(0)] private float cooldown = 1.2f;
        [SerializeField, Min(0)] private float settleTolerance = 0.07f;
        [SerializeField, Range(0, 90)] private float throwIntentHalfAngle = 55f;
        [SerializeField, Min(0.01f)] private float flightSeconds = 4f;
        [SerializeField, Min(0.01f)] private float transitSeconds = 1.5f;
        [SerializeField, Min(0)] private float rejectSpeed = 1.1f;
        [SerializeField, Min(0)] private float hazardStopSeconds = 8f;
        [SerializeField, Range(0f, 1f)] private float inspectionProgress = 0.42f;
        [SerializeField, Min(0.01f)] private float reverseSpeed = 1.1f;
        [SerializeField, Min(0)] private float contactAllowance;
        [SerializeField, Range(0, 15)] private float throwAssistDegrees;
        [SerializeField] private bool koreanTally;
        private double opensAt = double.NegativeInfinity;
        private double closesAt = double.PositiveInfinity;
        private double stoppedUntil;

        private readonly List<Flight> flights = new();
        private readonly List<Cargo> cargo = new();
        private double readyAt;
        private bool lampReady;
        private bool hideReadyForTutorial;

        public int LoadedCount { get; private set; }
        public int ThrowAttempts { get; private set; }
        public int ThrowHits { get; private set; }
        public event Action<BaggageItem> Entered;
        public event Action<BaggageItem> Completed;
        public event Action<BaggageItem> Cancelled;
        public event Action DetectedHazard;
        internal event Action<LoaderSignal> Feedback;

        public void Configure(BeamSystem beams, BoxCollider intake, Transform exit, GameObject ready,
            GameObject busy, TMP_Text counter)
        {
            beamSystem = beams;
            mouth = intake;
            cargoExit = exit;
            readyLamp = ready;
            busyLamp = busy;
            tally = counter;
        }

        public void ConfigureTerminalIntake(float allowance, float assistDegrees)
        {
            contactAllowance = allowance;
            throwAssistDegrees = assistDegrees;
            koreanTally = true;
        }

        public bool HasHeldBagInIntake(out bool settled)
        {
            settled = false;
            if (beamSystem == null || beamSystem.Grips == null)
                return false;
            var grips = beamSystem.Grips;
            bool found = false;
            for (int hand = 0; hand < 2; hand++)
            {
                var item = grips.Occupied(hand);
                if (item == null || !IntersectsMouth(item.Body.position, item.Body.position, item,
                        item.Body.rotation, contactAllowance))
                    continue;
                found = true;
                settled |= grips.ActivelyHolding(hand) && grips.PlacementError(item) <= settleTolerance;
            }
            return found;
        }

        private void OnEnable()
        {
            BindBeams();
            RefreshSignals(Time.unscaledTimeAsDouble, true);
        }

        private void Start() => BindBeams();

        private void BindBeams()
        {
            if (beamSystem == null || beamSystem.Grips == null)
                return;
            beamSystem.Grips.Released -= OnRelease;
            beamSystem.Grips.Released += OnRelease;
            if (throwAssistDegrees > 0f)
                beamSystem.Grips.AdjustThrow = AdjustThrow;
        }

        private void OnDisable()
        {
            if (beamSystem == null || beamSystem.Grips == null)
                return;
            beamSystem.Grips.Released -= OnRelease;
            if (beamSystem.Grips.AdjustThrow == AdjustThrow)
                beamSystem.Grips.AdjustThrow = null;
        }

        public bool Stopped(double now) => now < stoppedUntil;
        public bool Open(double now) => now >= opensAt && now < closesAt;
        public bool Ready(double now) => Open(now) && now >= readyAt && !Stopped(now);

        public void GuideReady(bool hide)
        {
            if (hideReadyForTutorial == hide)
                return;
            hideReadyForTutorial = hide;
            RefreshSignals(Time.unscaledTimeAsDouble, true);
        }

        public void SetWindow(double start, double departure)
        {
            opensAt = start;
            closesAt = departure;
            readyAt = start;
        }

        public void SettleDeparture()
        {
            flights.Clear();
            for (int index = cargo.Count - 1; index >= 0; index--)
            {
                var entry = cargo[index];
                if (entry.Returning)
                    continue;
                cargo.RemoveAt(index);
                if (!entry.Item.HasLighter)
                {
                    Finish(entry.Item);
                    continue;
                }
                Cancelled?.Invoke(entry.Item);
                Return(entry, false);
            }
        }

        public void OnRelease(BeamRelease release)
        {
            var item = release.Item;
            flights.RemoveAll(flight => flight.Item == item);
            if (!Open(release.Time) || item.Motion != BaggageMotion.Loose || item.Processing != BaggageProcessing.Unprocessed)
                return;

            if (release.Kind == BeamReleaseKind.Placement &&
                IntersectsMouth(release.Pose.position, release.Pose.position, item, release.Pose.rotation, contactAllowance))
            {
                if (release.PositionError > settleTolerance)
                {
                    Feedback?.Invoke(LoaderSignal.Unsettled);
                    return;
                }
                bool accepted = ResolveEntry(item, RecordAttempt(release.Time), release.Time);
                Feedback?.Invoke(accepted ? LoaderSignal.Placed : LoaderSignal.Busy);
            }
            else if (release.Kind == BeamReleaseKind.Throw && IsThrowAttempt(release))
            {
                ThrowAttempts++;
                flights.Add(new Flight
                {
                    Item = item,
                    BagId = item.Id,
                    Eligible = RecordAttempt(release.Time),
                    Expires = release.Time + flightSeconds,
                    Previous = release.Pose.position
                });
            }
        }

        private bool RecordAttempt(double time)
        {
            if (!Ready(time))
                return false;
            readyAt = time + cooldown;
            return true;
        }

        private bool IsThrowAttempt(BeamRelease release)
        {
            Vector3 toward = Vector3.ProjectOnPlane(mouth.transform.TransformPoint(mouth.center) -
                release.Pose.position, Vector3.up);
            Vector3 travel = Vector3.ProjectOnPlane(release.Velocity, Vector3.up);
            return IntersectsMouth(release.Pose.position, release.Pose.position) ||
                travel.sqrMagnitude > 0.0001f && Vector3.Angle(travel, toward) <= throwIntentHalfAngle;
        }

        private Vector3 AdjustThrow(BaggageItem item, Vector3 velocity) =>
            AssistTrajectory(velocity, mouth.transform.TransformPoint(mouth.center) - item.Body.position,
                -Physics.gravity.y, throwAssistDegrees);

        public static Vector3 AssistTrajectory(Vector3 velocity, Vector3 targetOffset, float gravity, float assistDegrees)
        {
            Vector3 toward = Vector3.ProjectOnPlane(targetOffset, Vector3.up);
            Vector3 travel = Vector3.ProjectOnPlane(velocity, Vector3.up);
            float speed = velocity.magnitude;
            float horizontal = toward.magnitude;
            if (gravity <= 0f || horizontal < 0.15f || travel.sqrMagnitude < 0.001f ||
                Vector3.Angle(travel, toward) > 26f || velocity.y < -0.48f * speed)
                return velocity;

            float energy = speed * speed;
            float discriminant = energy * energy - gravity *
                (gravity * horizontal * horizontal + 2f * targetOffset.y * energy);
            float angle = discriminant >= 0f
                ? Mathf.Atan((energy - Mathf.Sqrt(discriminant)) / (gravity * horizontal))
                : 0.65f;
            Vector3 ideal = toward.normalized * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle);
            return Vector3.RotateTowards(velocity, ideal * speed, assistDegrees * Mathf.Deg2Rad, 0f);
        }

        private bool IntersectsMouth(Vector3 start, Vector3 end, BaggageItem item = null,
            Quaternion rotation = default, float allowance = 0f)
        {
            start = mouth.transform.InverseTransformPoint(start) - mouth.center;
            end = mouth.transform.InverseTransformPoint(end) - mouth.center;
            var bounds = new Bounds(Vector3.zero, mouth.size);
            if (allowance > 0f && item != null && item.InteractionBounds != null)
            {
                var collider = item.InteractionBounds;
                Vector3 center = mouth.transform.InverseTransformVector(rotation * collider.center);
                start += center;
                end += center;
                Vector3 half = collider.size * 0.5f;
                Vector3 extents = Abs(mouth.transform.InverseTransformVector(rotation * Vector3.right * half.x)) +
                    Abs(mouth.transform.InverseTransformVector(rotation * Vector3.up * half.y)) +
                    Abs(mouth.transform.InverseTransformVector(rotation * Vector3.forward * half.z));
                var cap = Vector3.one * allowance;
                bounds.extents += Vector3.Min(extents, cap);
            }
            Vector3 segment = end - start;
            return bounds.Contains(start) || bounds.Contains(end) ||
                segment.sqrMagnitude > 0.000001f && bounds.IntersectRay(new Ray(start, segment.normalized),
                    out float distance) && distance <= segment.magnitude;
        }

        private static Vector3 Abs(Vector3 v) => new(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        private void FixedUpdate() => Tick(Time.unscaledTimeAsDouble, Time.fixedDeltaTime);

        public void Tick(double now, float delta)
        {
        for (int index = cargo.Count - 1; index >= 0; index--)
        {
            var entry = cargo[index];
            if (entry.Returning)
            {
                entry.Elapsed -= delta * reverseSpeed;
                if (entry.Elapsed <= 0)
                {
                    cargo.RemoveAt(index);
                    Return(entry, true);
                    continue;
                }
            }
            else if (!Stopped(now) && Open(now))
            {
                entry.Elapsed += delta;
                if (entry.Item.HasLighter && entry.Elapsed >= transitSeconds * inspectionProgress)
                {
                    entry.Elapsed = transitSeconds * inspectionProgress;
                    entry.Returning = true;
                    stoppedUntil = now + hazardStopSeconds;
                    Cancelled?.Invoke(entry.Item);
                    DetectedHazard?.Invoke();
                }
                else if (entry.Elapsed >= transitSeconds)
                {
                    cargo.RemoveAt(index);
                    Finish(entry.Item);
                    continue;
                }
            }

            float t = Mathf.Clamp01(entry.Elapsed / transitSeconds);
            entry.Item.Body.MovePosition(Vector3.Lerp(entry.Origin.position, cargoExit.position, t));
            entry.Item.Body.MoveRotation(Quaternion.Slerp(entry.Origin.rotation, cargoExit.rotation, t));
            cargo[index] = entry;
        }

            for (int index = flights.Count - 1; index >= 0; index--)
            {
                var flight = flights[index];
                var item = flight.Item;
                if (item == null || item.Id != flight.BagId || item.Motion != BaggageMotion.Loose)
                {
                    flights.RemoveAt(index);
                    continue;
                }
                if (now >= flight.Expires)
                {
                    flights.RemoveAt(index);
                    if (Open(now))
                        Feedback?.Invoke(LoaderSignal.Missed);
                    continue;
                }

                Vector3 position = item.Body.position;
                if (IntersectsMouth(flight.Previous, position, item, item.Body.rotation, contactAllowance))
                {
                    flights.RemoveAt(index);
                    if (ResolveEntry(item, flight.Eligible, now))
                    {
                        ThrowHits++;
                        Feedback?.Invoke(LoaderSignal.Thrown);
                    }
                    else if (Open(now))
                        Feedback?.Invoke(LoaderSignal.Busy);
                }
                else
                {
                    flight.Previous = position;
                    flights[index] = flight;
                }
            }

            RefreshSignals(now);
        }

        private bool ResolveEntry(BaggageItem item, bool eligible, double now)
        {
            if (!Open(now))
                return false;
            if (!eligible || Stopped(now))
            {
                var local = mouth.transform.InverseTransformPoint(item.Body.position) - mouth.center;
                float side = local.x < 0f ? -1f : 1f;
                item.Body.linearVelocity = mouth.transform.right * (side * rejectSpeed) -
                    mouth.transform.forward * (rejectSpeed * 0.5f) + Vector3.up * 0.25f;
                return false;
            }

            if (!item.BeginLoading())
                return false;
            cargo.Add(new Cargo { Item = item, Origin = new Pose(item.Body.position, item.Body.rotation) });
            Entered?.Invoke(item);
            return true;
        }

        private void Finish(BaggageItem item)
        {
            item.CompleteLoading();
            LoadedCount++;
            RefreshTally();
            Completed?.Invoke(item);
        }

        private void Return(Cargo entry, bool reverse)
        {
            entry.Item.Body.position = entry.Origin.position - mouth.transform.forward * (reverse ? 0.18f : 0f);
            entry.Item.Body.rotation = entry.Origin.rotation;
            entry.Item.ReturnFromLoader(-mouth.transform.forward * rejectSpeed + Vector3.up * 0.10f);
        }

        private void RefreshSignals(double now, bool force = false)
        {
            bool ready = Ready(now);
            if (!force && lampReady == ready)
                return;
            lampReady = ready;
            if (readyLamp != null)
                readyLamp.SetActive(ready && !hideReadyForTutorial);
            if (busyLamp != null)
                busyLamp.SetActive(!ready);
        }

        private void RefreshTally()
        {
            if (tally != null)
                tally.SetText(koreanTally ? "적재 {0:0}개" : "LOADED  {0:0}", LoadedCount);
        }

        public void ResetLoader()
        {
            flights.Clear();
            cargo.Clear();
            LoadedCount = 0;
            ThrowAttempts = 0;
            ThrowHits = 0;
            readyAt = 0;
            stoppedUntil = 0;
            hideReadyForTutorial = false;
            opensAt = double.NegativeInfinity;
            closesAt = double.PositiveInfinity;
            RefreshTally();
            RefreshSignals(0, true);
        }
    }
}
