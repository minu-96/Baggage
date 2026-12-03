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

        public Vector3 Velocity(float window)
        {
            if (sampleCount < 2)
                return Vector3.zero;

            int latest = (nextSample + positions.Length - 1) % positions.Length;
            int oldest = latest;
            for (int offset = 1; offset < sampleCount; offset++)
            {
                oldest = (latest + positions.Length - offset) % positions.Length;
                if (times[latest] - times[oldest] >= window)
                    break;
            }

            double elapsed = times[latest] - times[oldest];
            if (elapsed <= 0)
                return Vector3.zero;
            Vector3 localVelocity = (positions[latest] - positions[oldest]) / (float)elapsed;
            return transform.parent != null ? transform.parent.TransformVector(localVelocity) : localVelocity;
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
