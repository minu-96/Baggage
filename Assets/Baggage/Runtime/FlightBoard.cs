using TMPro;
using UnityEngine;

namespace Baggage
{
    public sealed class FlightBoard : MonoBehaviour
    {
        [SerializeField] private TMP_Text departures;
        [SerializeField] private TMP_Text results;
        [SerializeField] private TMP_Text tutorial;
        [SerializeField] private TMP_Text alarm;
        [SerializeField] private Transform shutter;
        [SerializeField] private Transform belt;
        [SerializeField] private Transform aircraft;
        [SerializeField] private Light workLight;
        [SerializeField] private GameObject chuteGate;
        [SerializeField] private GameObject[] tutorialArrows;
        [SerializeField] private bool terminalDisplay;
        [SerializeField] private AudioSource dockingSpeaker;
        private Vector3 shutterClosed;
        private Quaternion beltWorking;
        private Vector3 aircraftAtGate;
        private Color workColor;
        private float normalIntensity;
        private bool aircraftRequested;
        private bool workRequested;
        private bool shown;
        private const float DepartureOffset = 5.3f;
        private AudioClip arrival;
        private AudioClip departure;
        private ShiftPhase? lastTerminalPhase;

        public void Configure(TMP_Text display, TMP_Text report, TMP_Text hints, TMP_Text alarmDisplay,
            Transform door, Transform conveyor, Transform plane, Light light, GameObject gate, GameObject[] arrows)
        {
            departures = display;
            results = report;
            tutorial = hints;
            alarm = alarmDisplay;
            shutter = door;
            belt = conveyor;
            aircraft = plane;
            workLight = light;
            chuteGate = gate;
            tutorialArrows = arrows;
        }

        public void UseTerminalDisplay(AudioSource aircraftAudio)
        {
            terminalDisplay = true;
            dockingSpeaker = aircraftAudio;
        }

        private void Awake()
        {
            shutterClosed = shutter.localPosition;
            beltWorking = belt.localRotation;
            aircraftAtGate = aircraft.localPosition;
            workColor = workLight.color;
            normalIntensity = workLight.intensity;
            if (dockingSpeaker != null)
            {
                arrival = ShiftAudio.Engine("Aircraft arrival", 2.4f, 63, 45);
                departure = ShiftAudio.Engine("Aircraft departure", 2.6f, 46, 68);
            }
        }

        private void Update()
        {
            if (!terminalDisplay || !shown)
                return;
            float step = Time.unscaledDeltaTime;
            Vector3 destination = aircraftAtGate + (aircraftRequested ? Vector3.zero : Vector3.right * DepartureOffset);
            aircraft.localPosition = Vector3.MoveTowards(aircraft.localPosition, destination, 2.3f * step);
            bool opening = workRequested && (aircraft.localPosition - aircraftAtGate).sqrMagnitude < 0.01f;
            Quaternion beltTarget = opening ? beltWorking : beltWorking * Quaternion.Euler(-32, 0, 0);
            belt.localRotation = Quaternion.RotateTowards(belt.localRotation, beltTarget, 110f * step);
            shutter.localPosition = Vector3.MoveTowards(shutter.localPosition, shutterClosed + (opening ? Vector3.up * 1.60f : Vector3.zero),
                (opening ? 2.4f : 3.7f) * step);
        }

        public void Show(ShiftSchedule flight, ShiftPhase phase, ShiftLedger ledger, double elapsed, double now,
            float rate, float highlightUntil, bool stopped, int throwHits = 0, int throwAttempts = 0)
        {
            bool work = phase == ShiftPhase.Boarding || phase == ShiftPhase.FinalCall || phase == ShiftPhase.DoorClose;
            bool settling = phase == ShiftPhase.Settlement || phase == ShiftPhase.Waiting || phase == ShiftPhase.Finished;
            chuteGate.SetActive(phase != ShiftPhase.Boarding && phase != ShiftPhase.FinalCall);

            if (terminalDisplay)
            {
                workRequested = work;
                if (phase != lastTerminalPhase)
                {
                    lastTerminalPhase = phase;
                    if (dockingSpeaker != null && (phase == ShiftPhase.Assignment || phase == ShiftPhase.Settlement))
                        dockingSpeaker.PlayOneShot(phase == ShiftPhase.Assignment ? arrival : departure, 0.75f);
                }
                aircraftRequested = phase == ShiftPhase.Assignment || work;
                if (!shown || phase == ShiftPhase.Calibration)
                {
                    shown = true;
                    aircraft.localPosition = aircraftAtGate + Vector3.right * DepartureOffset;
                }
            }
            else
            {
                var closedBelt = beltWorking * Quaternion.Euler(-32, 0, 0);
                belt.localRotation = Quaternion.RotateTowards(belt.localRotation, work ? beltWorking : closedBelt, 16f);
                shutter.localPosition = Vector3.MoveTowards(shutter.localPosition,
                    shutterClosed + (work ? Vector3.up * 1.8f : Vector3.zero), 0.27f);
                aircraft.localPosition = Vector3.MoveTowards(aircraft.localPosition,
                    aircraftAtGate + (settling ? Vector3.right * 4f : Vector3.zero), 0.28f);
            }
            alarm.gameObject.SetActive(stopped && !terminalDisplay);
            workLight.color = stopped ? new Color(1f, 0.15f, 0.10f) : workColor;
            workLight.intensity = settling ? normalIntensity * 1.3f : normalIntensity;
            departures.color = (phase == ShiftPhase.FinalCall || now < highlightUntil) &&
                (terminalDisplay || (int)(now * 3) % 2 == 0)
                ? new Color(1f, 0.72f, 0.22f) : Color.white;
            departures.text = $"{flight.DisplayTime(elapsed)}    {flight.Flight}  {flight.DepartureMinute / 60:00}:{flight.DepartureMinute % 60:00}\n" +
                $"{Status(phase)}    {ledger.Processed} / {ledger.Dropped}";

            if (terminalDisplay)
            {
                int remaining = Mathf.CeilToInt(Mathf.Max(0f, flight.WorkSeconds - (float)elapsed));
                string route = $"<size=78%>{flight.DisplayTime(elapsed)}  /  {flight.Flight}  /  출발 {flight.DepartureMinute / 60:00}:{flight.DepartureMinute % 60:00}</size>";
                departures.text = work
                    ? $"{route}\n<b>{remaining / 60:00}:{remaining % 60:00}</b>   {KoreanStatus(phase)}   {ledger.Processed}/{ledger.Dropped}"
                    : $"{route}\n{KoreanStatus(phase)}";
            }

            results.gameObject.SetActive(settling || terminalDisplay);
            if (terminalDisplay && !settling)
                results.text = "<b>이번 근무</b>\n누적 급여 " + (ledger.TotalMass * rate).ToString("0");
            if (settling)
            {
                string footer = phase == ShiftPhase.Waiting ? "Move loose bags to storage." :
                    phase == ShiftPhase.Finished ? EndSummary(ledger, rate) : "";
                if (terminalDisplay)
                    footer = phase == ShiftPhase.Waiting ? "남은 짐을 보관 구역으로 옮기세요." :
                        phase == ShiftPhase.Finished ? KoreanEndSummary(ledger, rate) : "";
                results.text = terminalDisplay
                    ? $"<b>{ledger.Round}편 정산</b>   {ledger.Processed}/{ledger.Dropped} ({ledger.Rate:P0})\n" +
                      $"급여 {ledger.RoundMass * rate:0}   투척 {throwHits}/{throwAttempts}\n{footer}"
                    : $"FLIGHT {ledger.Round}\nPROCESSING  {ledger.Rate:P0}   PAY  {ledger.RoundMass * rate:0}\n{footer}";
            }

            string hint = phase == ShiftPhase.Calibration ? "Extend both arms and press both grips." :
                ledger.Round == 1 && work ? TutorialHint(elapsed) : "";
            if (terminalDisplay)
            {
                hint = phase switch
                {
                    ShiftPhase.Calibration => "<b>근무 준비</b>\n양팔을 벌려 양쪽 그립을 누르면 사거리를 보정합니다.\n오른쪽 A를 누르면 기본 사거리로 시작합니다.",
                    ShiftPhase.Assignment => "<b>항공기가 도착합니다</b>\n화물문이 열리면 금색 표시가 있는 벨트에 짐을 실으세요.",
                    _ => work ? KoreanTutorial(ledger.Round, elapsed) : ""
                };
            }
            tutorial.gameObject.SetActive(hint.Length != 0);
            if (hint.Length != 0)
                tutorial.text = hint;
            tutorialArrows[0].SetActive(ledger.Round == 1 && work && elapsed < 10);
            tutorialArrows[1].SetActive(ledger.Round == 1 && work && elapsed >= 10 && elapsed < 20);
            tutorialArrows[2].SetActive(ledger.Round == 1 && work && elapsed >= 40 && elapsed < 45);
        }

        private void OnDestroy()
        {
            if (arrival != null)
                Destroy(arrival);
            if (departure != null)
                Destroy(departure);
        }

        private static string KoreanStatus(ShiftPhase phase) => phase switch
        {
            ShiftPhase.Calibration => "근무 준비",
            ShiftPhase.Assignment => "항공기 도착 중",
            ShiftPhase.Boarding => "화물 적재",
            ShiftPhase.FinalCall => "최종 호출",
            ShiftPhase.DoorClose => "새 짐 도착 종료",
            ShiftPhase.Waiting => "다음 항공편 대기",
            ShiftPhase.Finished => "근무 종료",
            _ => "항공기 출발"
        };

        private static string KoreanEndSummary(ShiftLedger ledger, float rate)
        {
            string result = ledger.EndReason == ShiftEndReason.ConsecutiveShortfall ? "처리율 연속 미달" : "근무 완료";
            return $"{result}  /  누적 급여 {ledger.TotalMass * rate:0}\n오른쪽 B로 다시 시작";
        }

        private static string KoreanTutorial(int round, double elapsed)
        {
            if (round == 2 && elapsed < 20)
                return "짐을 돌려 라이터 표시를 확인하고 격리함에 놓으세요.";
            if (round != 1)
                return "";
            if (elapsed < 10)
                return "짐에 빔을 조준하고 트리거를 눌러 잡으세요.";
            if (elapsed < 20)
                return "왼쪽 스틱으로 벨트까지 이동하세요.";
            if (elapsed < 30)
                return "표시 범위 안에 짐을 놓으세요. 초록색이면 적재됩니다.";
            if (elapsed < 40)
                return "무거운 짐은 두 트리거로 잡으세요. 멈추면 함께 놓으세요.";
            return elapsed < 52 ? "가벼운 짐은 벨트 쪽으로 팔을 휘두르며 놓아 던질 수 있습니다." : "";
        }

        private static string EndSummary(ShiftLedger ledger, float rate)
        {
            string reason = ledger.EndReason == ShiftEndReason.ConsecutiveShortfall ? "BELOW TARGET TWICE" : "COMPLETED";
            return $"REACHED R{ledger.Round}  {reason}\nTOTAL PAY  {ledger.TotalMass * rate:0}  /  B TO RESTART";
        }

        private static string TutorialHint(double elapsed)
        {
            if (elapsed < 10)
                return "Aim at a bag and squeeze the trigger.";
            if (elapsed < 20)
                return "Follow the floor markings with the left stick.";
            if (elapsed < 30)
                return "Set the bag on the green-lit belt.";
            if (elapsed >= 40 && elapsed < 45)
                return "Look up at the departures board.";
            return "";
        }

        private static string Status(ShiftPhase phase) => phase switch
        {
            ShiftPhase.Calibration => "CALIBRATION",
            ShiftPhase.Assignment => "ASSIGNED",
            ShiftPhase.Boarding => "BOARDING",
            ShiftPhase.FinalCall => "FINAL CALL",
            ShiftPhase.DoorClose => "DOOR CLOSE",
            ShiftPhase.Waiting => "NEXT FLIGHT",
            _ => "DEPARTED"
        };
    }
}
