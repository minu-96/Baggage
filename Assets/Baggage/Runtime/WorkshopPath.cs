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

        private void OnEnable()
        {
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
                Vector3 next = before + (right * stick.x + forward * stick.y).normalized * (speed * Time.deltaTime);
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

        public void ResetPosition()
        {
            transform.position = unloading.position;
            SetVignette(false);
        }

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
