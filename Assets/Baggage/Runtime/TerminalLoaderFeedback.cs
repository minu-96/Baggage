using TMPro;
using UnityEngine;

namespace Baggage
{
    public sealed class TerminalLoaderFeedback : MonoBehaviour
    {
        [SerializeField] private BeltLoader loader;
        [SerializeField] private TMP_Text status;
        [SerializeField] private TMP_Text message;
        [SerializeField] private AudioSource speaker;
        private AudioClip placement;
        private AudioClip impact;
        private AudioClip blocked;
        private double clearMessageAt;
        private int previous = -1;

        public void Configure(BeltLoader belt, TMP_Text state, TMP_Text detail, AudioSource audio)
        {
            loader = belt;
            status = state;
            message = detail;
            speaker = audio;
        }

        private void Awake()
        {
            placement = ShiftAudio.Tone("Belt placement", 0.15f, 270, 410);
            impact = ShiftAudio.Tone("Belt impact", 0.21f, 172, 56);
            blocked = ShiftAudio.Tone("Belt refusal", 0.22f, 380, 205);
        }

        private void OnEnable()
        {
            loader.Feedback += Report;
            loader.DetectedHazard += Hazard;
        }

        private void OnDisable()
        {
            loader.Feedback -= Report;
            loader.DetectedHazard -= Hazard;
        }

        private void Update()
        {
            double now = Time.unscaledTimeAsDouble;
            int state = loader.Stopped(now) ? 3 : !loader.Open(now) ? 0 : loader.Ready(now) ? 2 : 1;
            if (state != previous)
            {
                previous = state;
                (string text, Color color) = state switch
                {
                    3 => ("STOPPED  /  LIGHTER", new Color(1f, 0.47f, 0.38f)),
                    2 => ("READY  /  LOAD HERE", new Color(0.53f, 1f, 0.72f)),
                    1 => ("WAIT  /  BELT BUSY", new Color(1f, 0.76f, 0.37f)),
                    _ => ("CLOSED", new Color(0.78f, 0.84f, 0.91f))
                };
                status.text = text;
                status.color = color;
            }
            if ((now >= clearMessageAt || state == 0) && message.text.Length != 0)
                message.text = "";
        }

        private void Hazard()
        {
            message.text = "Returned bag goes to the isolation bin.";
            clearMessageAt = Time.unscaledTimeAsDouble + 4.5;
        }

        private void Report(LoaderSignal signal)
        {
            if (loader.Stopped(Time.unscaledTimeAsDouble))
                return;
            (string text, AudioClip clip, float volume) = signal switch
            {
                LoaderSignal.Placed => ("On belt", placement, 0.48f),
                LoaderSignal.Thrown => ("Throw on target", impact, 0.86f),
                LoaderSignal.Unsettled => ("Let the bag settle, then release both.", blocked, 0.46f),
                LoaderSignal.Missed => ("Throw missed the intake.", null, 0f),
                _ => ("Wait for READY before releasing.", blocked, 0.46f)
            };
            message.text = text;
            clearMessageAt = Time.unscaledTimeAsDouble + 1.9;
            if (clip != null)
                speaker.PlayOneShot(clip, volume);
        }

        private void OnDestroy()
        {
            Destroy(placement);
            Destroy(impact);
            Destroy(blocked);
        }
    }
}
