using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;

namespace Baggage
{
    public sealed class WorkshopPath : MonoBehaviour, ITunnelingVignetteProvider
    {
        [SerializeField] private Transform head;
        [SerializeField] private Transform unloading;
        [SerializeField] private Transform loading;
        [SerializeField] private TunnelingVignetteController vignette;
        [SerializeField, Min(0)] private float speed = 1.5f;
        [SerializeField, Min(0)] private float halfWidth = 0.48f;
        [SerializeField, Range(0f, 0.99f)] private float deadZone = 0.2f;
        [SerializeField, Range(0, 2)] private int comfortLevel = 1;
        [SerializeField, Range(0f, 1f)] private float mildAperture = 0.82f;
        [SerializeField, Range(0f, 1f)] private float strongAperture = 0.66f;
        [SerializeField] private InputAction move;
        [SerializeField] private InputAction comfort;
        [SerializeField] private PileField pile;
        [SerializeField, Min(0)] private float heightPenalty = 0.8f;
        [SerializeField, Range(0, 1)] private float minSpeedRatio = 0.4f;
        [SerializeField, Min(0)] private float speedTransition = 0.3f;
        [SerializeField] private bool analogMove;
        private float movementSpeed;
        private float transitionFrom;
        private float transitionTarget;
        private float elapsedTransition;
        private bool moving;

        public VignetteParameters vignetteParameters { get; } = new VignetteParameters();

        public void Configure(Transform trackedHead, Transform start, Transform end, TunnelingVignetteController tunnel)
        {
            head = trackedHead;
            unloading = start;
            loading = end;
            vignette = tunnel;
            move = new InputAction("Workshop Move", InputActionType.Value, "<XRController>{LeftHand}/thumbstick");
            comfort = new InputAction("Change Vignette", InputActionType.Button, "<XRController>{LeftHand}/thumbstickClicked");
        }

        public void ConfigureTerminalMovement(float routeHalfWidth)
        {
            analogMove = true;
            halfWidth = routeHalfWidth;
        }

        public void SetPileField(PileField field) => pile = field;

        private void OnEnable()
        {
            movementSpeed = transitionFrom = transitionTarget = speed;
            move.Enable();
            comfort.Enable();
        }

        private void OnDisable()
        {
            move.Disable();
            comfort.Disable();
            SetVignette(false);
        }

        private void Update()
        {
            if (comfort.WasPressedThisFrame())
                comfortLevel = (comfortLevel + 1) % 3;

            Vector2 stick = move.ReadValue<Vector2>();
            Vector3 before = transform.position;
            if (stick.sqrMagnitude > deadZone * deadZone)
            {
                Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
                if (forward.sqrMagnitude < 0.01f)
                    forward = (loading.position - unloading.position).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, forward);
                Vector3 direction = (right * stick.x + forward * stick.y).normalized;
                float height = pile != null ? pile.HeightToward(head.position, direction) : 0f;
                float target = SpeedForHeight(speed, height, heightPenalty, minSpeedRatio);
                if (Mathf.Abs(transitionTarget - target) > 0.01f)
                {
                    transitionFrom = movementSpeed;
                    transitionTarget = target;
                    elapsedTransition = 0f;
                }
                elapsedTransition += Time.deltaTime;
                movementSpeed = Mathf.Lerp(transitionFrom, transitionTarget,
                    speedTransition > 0 ? elapsedTransition / speedTransition : 1f);
                float input = analogMove ? StickScale(stick, deadZone) : 1f;
                Vector3 next = before + direction * (movementSpeed * input * Time.deltaTime);
                transform.position = Constrain(next, unloading.position, loading.position, halfWidth);
            }

            SetVignette(comfortLevel > 0 && (transform.position - before).sqrMagnitude > 0.0000001f);
        }

        private void SetVignette(bool active)
        {
            vignetteParameters.apertureSize = comfortLevel == 1 ? mildAperture : strongAperture;
            if (vignette == null || moving == active)
                return;
            moving = active;
            if (active)
                vignette.BeginTunnelingVignette(this);
            else
                vignette.EndTunnelingVignette(this);
        }

        public void SetLoadingDistance(float distance, Transform equipment)
        {
            Vector3 start = unloading.position;
            Vector3 axis = Vector3.ProjectOnPlane(loading.position - start, Vector3.up).normalized;
            Vector3 newStation = start + axis * distance;
            equipment.position += newStation - loading.position;
            loading.position = newStation;
            transform.position = Constrain(transform.position, start, newStation, halfWidth);
        }

        public void ResetPosition()
        {
            transform.position = unloading.position;
            movementSpeed = transitionFrom = transitionTarget = speed;
            SetVignette(false);
        }

        public static float StickScale(Vector2 stick, float deadZone) =>
            Mathf.InverseLerp(deadZone, 1f, stick.magnitude);

        public static float SpeedForHeight(float baseSpeed, float height, float penalty, float minimum) =>
            baseSpeed * Mathf.Max(minimum, 1f - penalty * Mathf.Max(0f, height));

        public static Vector3 Constrain(Vector3 desired, Vector3 start, Vector3 end, float width)
        {
            Vector3 corridor = Vector3.ProjectOnPlane(end - start, Vector3.up);
            float length = corridor.magnitude;
            if (length < 0.001f)
                return start;
            Vector3 forward = corridor / length;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 delta = desired - start;
            return start + forward * Mathf.Clamp(Vector3.Dot(delta, forward), 0f, length) +
                right * Mathf.Clamp(Vector3.Dot(delta, right), -width, width);
        }
    }
}
