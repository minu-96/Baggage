using System;
using UnityEngine;

namespace Baggage
{
    public enum BaggageWeight { Light, Heavy }
    public enum BaggageProcessing { Unprocessed, Provisional, Loaded, Isolated }
    public enum BaggageMotion { Parked, Loose, Held, Stored, Conveying }

    [RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
    public sealed class BaggageItem : MonoBehaviour
    {
        [SerializeField] private BaggageWeight weight;
        [SerializeField] private BeamTuning tuning;

        private Rigidbody body;
        private BoxCollider bounds;
        private GameObject hazardMark;
        private double lastSupport = double.NegativeInfinity;
        private float stillSeconds;

        public bool HasLighter { get; private set; }
        public bool Settled { get; private set; }
        public event Action<BaggageItem> Retrieved;
        public Bounds WorldBounds => bounds.bounds;
        public BaggageWeight Weight => weight;
        public int Id { get; private set; }
        public int DropRound { get; private set; }
        public BaggageProcessing Processing { get; private set; }
        public BaggageMotion Motion { get; private set; }
        public Rigidbody Body => body != null ? body : body = GetComponent<Rigidbody>();
        public float FollowTau => weight == BaggageWeight.Heavy ? tuning.HeavyTau : tuning.LightTau;

        public void Configure(BaggageWeight grade, BeamTuning settings)
        {
            weight = grade;
            tuning = settings;
            GetComponent<Rigidbody>().mass = grade == BaggageWeight.Heavy ? settings.HeavyMass : settings.LightMass;
        }

        private void Awake() => bounds = GetComponent<BoxCollider>();

        public void SetHazardMarker(GameObject marker) => hazardMark = marker;

        public void SetLighter(bool present)
        {
            HasLighter = present;
            if (hazardMark != null)
                hazardMark.SetActive(present);
        }

        public void ObserveRest(float delta, float sleepDelay, float speedTolerance)
        {
            if (Motion != BaggageMotion.Loose)
                return;
            var rigidbody = Body;
            if (rigidbody.IsSleeping() && Settled)
                return;
            bool supported = Time.fixedTimeAsDouble - lastSupport <= Time.fixedDeltaTime * 3;
            Settled = supported && rigidbody.linearVelocity.sqrMagnitude <= speedTolerance * speedTolerance;
            stillSeconds = Settled && rigidbody.angularVelocity.sqrMagnitude <= speedTolerance * speedTolerance
                ? stillSeconds + delta : 0f;
            if (Settled && stillSeconds >= sleepDelay)
                rigidbody.Sleep();
        }

        private void RecordSupport(Collision collision)
        {
            for (int index = 0; index < collision.contactCount; index++)
            {
                if (collision.GetContact(index).normal.y > 0.45f)
                {
                    lastSupport = Time.fixedTimeAsDouble;
                    return;
                }
            }
        }

        private void OnCollisionEnter(Collision collision) => RecordSupport(collision);
        private void OnCollisionStay(Collision collision) => RecordSupport(collision);

        private void ClearRest()
        {
            Settled = false;
            stillSeconds = 0f;
            lastSupport = double.NegativeInfinity;
        }

        public void Park(int id, int round, Pose pose)
        {
            Id = id;
            DropRound = round;
            Processing = BaggageProcessing.Unprocessed;
            SetLighter(false);
            ClearRest();
            Freeze();
            Body.position = pose.position;
            Body.rotation = pose.rotation;
            Motion = BaggageMotion.Parked;
        }

        public void Take()
        {
            bool retrieved = Motion == BaggageMotion.Stored;
            ClearRest();
            Freeze();
            Motion = BaggageMotion.Held;
            if (retrieved)
                Retrieved?.Invoke(this);
        }

        private void Freeze()
        {
            if (!Body.isKinematic)
            {
                Body.linearVelocity = Vector3.zero;
                Body.angularVelocity = Vector3.zero;
            }
            Body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            Body.isKinematic = true;
        }

        public void Drop(Vector3 velocity) => ReleaseToPhysics(weight == BaggageWeight.Light ? velocity : Vector3.zero);

        private void ReleaseToPhysics(Vector3 velocity)
        {
            ClearRest();
            Body.isKinematic = false;
            Body.collisionDetectionMode = velocity.sqrMagnitude > 0f
                ? CollisionDetectionMode.ContinuousDynamic : CollisionDetectionMode.Discrete;
            Body.linearVelocity = velocity;
            Body.angularVelocity = Vector3.zero;
            Body.WakeUp();
            Motion = BaggageMotion.Loose;
        }

        public bool BeginLoading()
        {
            if (Motion != BaggageMotion.Loose || Processing != BaggageProcessing.Unprocessed)
                return false;
            Freeze();
            Processing = BaggageProcessing.Provisional;
            Motion = BaggageMotion.Conveying;
            return true;
        }

        public void ReturnFromLoader(Vector3 velocity)
        {
            Processing = BaggageProcessing.Unprocessed;
            ReleaseToPhysics(velocity);
        }

        public void Store(Pose pose)
        {
            ClearRest();
            Freeze();
            Body.position = pose.position;
            Body.rotation = pose.rotation;
            Motion = BaggageMotion.Stored;
        }

        public void Isolate()
        {
            Freeze();
            Processing = BaggageProcessing.Isolated;
            Motion = BaggageMotion.Parked;
            gameObject.SetActive(false);
        }

        public void CompleteLoading()
        {
            Processing = BaggageProcessing.Loaded;
            Motion = BaggageMotion.Parked;
            gameObject.SetActive(false);
        }

        public void Follow(Pose target, float deltaTime)
        {
            float alpha = BeamMath.FollowAlpha(deltaTime, FollowTau);
            Body.MovePosition(Vector3.Lerp(Body.position, target.position, alpha));
            Body.MoveRotation(Quaternion.Slerp(Body.rotation, target.rotation, alpha));
        }
    }
}
