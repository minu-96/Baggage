using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Baggage
{
    internal sealed class PerformanceEntry : MonoBehaviour
    {
        private readonly InputAction left = new("Performance Left Stick", InputActionType.Button,
            "<XRController>{LeftHand}/thumbstickClicked");
        private readonly InputAction right = new("Performance Right Stick", InputActionType.Button,
            "<XRController>{RightHand}/thumbstickClicked");
        private ShiftSession session;
        private float held;

        private void Awake() => session = GetComponent<ShiftSession>();

        private void OnEnable()
        {
            left.Enable();
            right.Enable();
        }

        private void OnDisable()
        {
            left.Disable();
            right.Disable();
        }

        private void Update()
        {
            if (session.Phase != ShiftPhase.Calibration ||
                !left.IsPressed() || !right.IsPressed())
            {
                held = 0f;
                return;
            }

            held += Time.unscaledDeltaTime;
            if (held >= 1.5f)
            {
                enabled = false;
                bool terminal = gameObject.scene.name == "Terminal";
                SceneManager.LoadScene(terminal ? "TerminalPerformance" : "Performance");
            }
        }

        private void OnDestroy()
        {
            left.Dispose();
            right.Dispose();
        }
    }
}
