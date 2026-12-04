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
        [SerializeField] private LineRenderer outline;
        private AudioClip placement;
        private AudioClip impact;
        private AudioClip blocked;
        private double clearMessageAt;
        private int previous = -1;

        public void Configure(BeltLoader belt, TMP_Text state, TMP_Text detail, AudioSource audio, LineRenderer intakeOutline)
        {
            loader = belt;
            status = state;
            message = detail;
            speaker = audio;
            outline = intakeOutline;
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
            bool open = loader.Open(now);
            bool ready = loader.Ready(now);
            bool heldInMouth = false;
            bool settled = false;
            if (ready)
                heldInMouth = loader.HasHeldBagInIntake(out settled);

            int state = loader.Stopped(now) ? 3 : !open ? 0 : !ready ? 1 :
                !heldInMouth ? 2 : !settled ? 4 : 5;
            if (state != previous)
            {
                previous = state;
                (string text, Color color) = state switch
                {
                    5 => ("지금 놓으면 적재", new Color(0.51f, 1f, 0.70f)),
                    4 => ("짐이 멈추면 놓기", new Color(1f, 0.76f, 0.37f)),
                    3 => ("라이터 감지 · 일시 정지", new Color(1f, 0.47f, 0.38f)),
                    2 => ("적재 가능 · 상자 안에 놓기", new Color(0.54f, 0.93f, 1f)),
                    1 => ("대기 · 벨트 작동 중", new Color(1f, 0.76f, 0.37f)),
                    _ => ("벨트 닫힘", new Color(0.78f, 0.84f, 0.91f))
                };
                status.text = text;
                status.color = color;
                outline.enabled = open;
                color.a = state == 5 ? 0.95f : 0.48f;
                outline.startColor = outline.endColor = color;
            }
            if ((now >= clearMessageAt || !open) && message.text.Length != 0)
                message.text = "";
        }

        private void Hazard()
        {
            message.text = "돌아온 짐을 라이터 격리함에 놓으세요.";
            clearMessageAt = Time.unscaledTimeAsDouble + 4.5;
        }

        private void Report(LoaderSignal signal)
        {
            if (loader.Stopped(Time.unscaledTimeAsDouble))
                return;
            (string text, AudioClip clip, float volume) = signal switch
            {
                LoaderSignal.Placed => ("벨트 진입", placement, 0.48f),
                LoaderSignal.Thrown => ("투척 성공", impact, 0.86f),
                LoaderSignal.Unsettled => ("짐을 멈춘 뒤 두 트리거를 함께 놓으세요.", blocked, 0.46f),
                LoaderSignal.Missed => ("투입 범위를 벗어났습니다.", null, 0f),
                _ => ("적재 가능 표시를 기다리세요.", blocked, 0.46f)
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
