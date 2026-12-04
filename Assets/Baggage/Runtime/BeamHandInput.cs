using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

namespace Baggage
{
    [RequireComponent(typeof(TrackedPoseDriver), typeof(LineRenderer), typeof(HapticImpulsePlayer))]
    public sealed class BeamHandInput : MonoBehaviour
    {
        [SerializeField] private InputAction trigger;
        [SerializeField] private InputAction tracking;
        [SerializeField] private InputAction calibration;
        [SerializeField] private InputAction restart;
        [SerializeField] private InputAction startShift;
        [SerializeField] private Renderer reticle;
        [SerializeField] private GameObject trackedVisual;
        private LineRenderer line;
        private MaterialPropertyBlock reticleColor;
        private HapticImpulsePlayer haptics;
        private readonly Vector3[] positions = new Vector3[32];
        private readonly double[] times = new double[32];
        private int sampleCount;
        private int nextSample;

        public bool Tracked => (tracking.ReadValue<int>() & 3) == 3;
        public bool Pressed => trigger.WasPressedThisFrame();
        public bool Released => trigger.WasReleasedThisFrame();
        public bool Held => trigger.IsPressed();
        public bool Calibrating => calibration.IsPressed();
        public bool StartPressed => startShift?.WasPressedThisFrame() == true;
        public bool RestartHeld => restart.IsPressed();
        public bool RestartPressed => restart.WasPressedThisFrame();

        public void Configure(string usage)
        {
            string prefix = $"<XRController>{{{usage}}}/";
            trigger = new InputAction("Beam Trigger", InputActionType.Button, prefix + "triggerPressed");
            tracking = new InputAction("Beam Tracking", InputActionType.PassThrough, prefix + "trackingState");
            calibration = new InputAction("Arm Calibration", InputActionType.Button, prefix + "gripPressed");
            restart = new InputAction("Restart Lab", InputActionType.Button, prefix + "secondaryButton");

            var pose = GetComponent<TrackedPoseDriver>();
            pose.positionInput = new InputActionProperty(new InputAction("Aim Position", InputActionType.PassThrough, prefix + "pointerPosition"));
            pose.rotationInput = new InputActionProperty(new InputAction("Aim Rotation", InputActionType.PassThrough, prefix + "pointerRotation"));
            pose.trackingStateInput = new InputActionProperty(new InputAction("Tracking State", InputActionType.PassThrough, prefix + "trackingState"));
            GetComponent<HapticImpulsePlayer>().hapticOutput = new XRInputHapticImpulseProvider(
                "Beam Haptics", inputSourceMode: XRInputHapticImpulseProvider.InputSourceMode.InputAction)
            {
                inputAction = new InputAction("Beam Haptics", InputActionType.PassThrough, prefix + "haptic")
            };
        }

        public void ConfigureReticle(Renderer target, string usage)
        {
            reticle = target;
            startShift = new InputAction("Start Shift", InputActionType.Button, $"<XRController>{{{usage}}}/primaryButton");
        }

        public void SetTrackedVisual(GameObject visual) => trackedVisual = visual;

        private void Awake()
        {
            line = GetComponent<LineRenderer>();
            if (reticle != null)
                reticleColor = new MaterialPropertyBlock();
            haptics = GetComponent<HapticImpulsePlayer>();
        }

        private void OnEnable()
        {
            trigger.Enable();
            tracking.Enable();
            calibration.Enable();
            restart.Enable();
            startShift?.Enable();
        }

        private void OnDisable()
        {
            trigger.Disable();
            tracking.Disable();
            calibration.Disable();
            restart.Disable();
            startShift?.Disable();
            if (reticle != null)
                reticle.enabled = false;
            if (trackedVisual != null)
                trackedVisual.SetActive(false);
        }

        public void Sample(double time)
        {
            if (!Tracked)
            {
                ClearVelocity();
                return;
            }
            positions[nextSample] = transform.localPosition;
            times[nextSample] = time;
            nextSample = (nextSample + 1) % positions.Length;
            sampleCount = Mathf.Min(sampleCount + 1, positions.Length);
        }

        public void ClearVelocity()
        {
            sampleCount = 0;
            nextSample = 0;
        }

        public Vector3 Velocity(float window, bool keepRecentMomentum = false)
        {
            if (sampleCount < 2)
                return Vector3.zero;

            int latest = (nextSample + positions.Length - 1) % positions.Length;
            Vector3 current = MotionAt(latest, 0, window);
            if (keepRecentMomentum && sampleCount > 3)
            {
                int earlier = (latest + positions.Length - 2) % positions.Length;
                if (times[latest] - times[earlier] < 0.065)
                {
                    Vector3 recent = MotionAt(earlier, 2, window) * 0.83f;
                    if (Vector3.Dot(current, recent) >= 0f && recent.sqrMagnitude > current.sqrMagnitude)
                        current = recent;
                }
            }

            return transform.parent != null ? transform.parent.TransformVector(current) : current;
        }

        private Vector3 MotionAt(int end, int skipped, float window)
        {
            int start = end;
            for (int index = 1; index < sampleCount - skipped; index++)
            {
                start = (end + positions.Length - index) % positions.Length;
                if (times[end] - times[start] >= window)
                    break;
            }

            double elapsed = times[end] - times[start];
            return elapsed > 0 ? (positions[end] - positions[start]) / (float)elapsed : Vector3.zero;
        }

        public void Pulse(float amplitude, float duration) => haptics.SendHapticImpulse(amplitude, duration);

        public void Draw(bool visible, Vector3 end, Color color, bool target = false)
        {
            if (trackedVisual != null && trackedVisual.activeSelf != visible)
                trackedVisual.SetActive(visible);
            line.enabled = visible;
            if (reticle != null)
            {
                reticle.enabled = visible && target;
                if (reticle.enabled)
                {
                    reticle.transform.position = end;
                    reticleColor.SetColor("_BaseColor", color);
                    reticle.SetPropertyBlock(reticleColor);
                }
            }
            if (!visible)
                return;
            line.startColor = color;
            line.endColor = color;
            line.SetPosition(0, transform.position);
            line.SetPosition(1, end);
        }
    }
}
