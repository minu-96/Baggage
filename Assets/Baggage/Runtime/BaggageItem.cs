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

        public BaggageWeight Weight => weight;
        public int Id { get; private set; }
        public int DropRound { get; private set; }
        public BaggageProcessing Processing { get; private set; }
        public BaggageMotion Motion { get; private set; }
        public Rigidbody Body { get; private set; }
        public float FollowTau => weight == BaggageWeight.Heavy ? tuning.HeavyTau : tuning.LightTau;

        public void Configure(BaggageWeight grade, BeamTuning settings)
        {
            weight = grade;
            tuning = settings;
            GetComponent<Rigidbody>().mass = grade == BaggageWeight.Heavy ? settings.HeavyMass : settings.LightMass;
        }

        private void Awake() => Body = GetComponent<Rigidbody>();

        public void Park(int id, int round, Pose pose)
        {
            Id = id;
            DropRound = round;
            Processing = BaggageProcessing.Unprocessed;
            Freeze();
            Body.position = pose.position;
            Body.rotation = pose.rotation;
            Motion = BaggageMotion.Parked;
        }

        public void Take()
        {
            Freeze();
            Motion = BaggageMotion.Held;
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

        public void Drop(Vector3 velocity)
        {
            Body.isKinematic = false;
            Body.collisionDetectionMode = velocity.sqrMagnitude > 0f
                ? CollisionDetectionMode.ContinuousDynamic : CollisionDetectionMode.Discrete;
            Body.linearVelocity = weight == BaggageWeight.Light ? velocity : Vector3.zero;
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
