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
        private Vector3 shutterClosed;
        private Quaternion beltWorking;
        private Vector3 aircraftAtGate;
        private Color workColor;
        private float normalIntensity;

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

        public void UseTerminalDisplay() => terminalDisplay = true;

        private void Awake()
        {
            shutterClosed = shutter.localPosition;
            beltWorking = belt.localRotation;
            aircraftAtGate = aircraft.localPosition;
            workColor = workLight.color;
            normalIntensity = workLight.intensity;
        }

        public void Show(ShiftSchedule flight, ShiftPhase phase, ShiftLedger ledger, double elapsed, double now,
            float rate, float highlightUntil, bool stopped, int throwHits = 0, int throwAttempts = 0)
        {
            bool work = phase == ShiftPhase.Boarding || phase == ShiftPhase.FinalCall || phase == ShiftPhase.DoorClose;
            bool settling = phase == ShiftPhase.Settlement || phase == ShiftPhase.Waiting || phase == ShiftPhase.Finished;
            chuteGate.SetActive(phase != ShiftPhase.Boarding && phase != ShiftPhase.FinalCall);

            var closedBelt = beltWorking * Quaternion.Euler(-32, 0, 0);
            belt.localRotation = Quaternion.RotateTowards(belt.localRotation, work ? beltWorking : closedBelt, 16f);
            shutter.localPosition = Vector3.MoveTowards(shutter.localPosition, shutterClosed + (work ? Vector3.up * 1.8f : Vector3.zero), 0.27f);
            aircraft.localPosition = Vector3.MoveTowards(aircraft.localPosition,
                aircraftAtGate + (settling ? Vector3.right * 4f : Vector3.zero), 0.28f);
            alarm.gameObject.SetActive(stopped && !terminalDisplay);
            workLight.color = stopped ? new Color(1f, 0.15f, 0.10f) : workColor;
            workLight.intensity = settling ? normalIntensity * 1.3f : normalIntensity;
            departures.color = (phase == ShiftPhase.FinalCall || now < highlightUntil) &&
                (terminalDisplay || (int)(now * 3) % 2 == 0)
                ? new Color(1f, 0.72f, 0.22f) : Color.white;
            departures.text = $"{flight.DisplayTime(elapsed)}    {flight.Flight}  {flight.DepartureMinute / 60:00}:{flight.DepartureMinute % 60:00}\n" +
                $"{Status(phase)}    {ledger.Processed} / {ledger.Dropped}";

            if (terminalDisplay && work)
            {
                int remaining = Mathf.CeilToInt(Mathf.Max(0f, flight.WorkSeconds - (float)elapsed));
                departures.text = $"<size=78%>{flight.DisplayTime(elapsed)}  /  {flight.Flight}  /  DEP {flight.DepartureMinute / 60:00}:{flight.DepartureMinute % 60:00}</size>\n" +
                    $"<b>{remaining / 60:00}:{remaining % 60:00}</b>   " +
                    $"{Status(phase)}    {ledger.Processed} / {ledger.Dropped}";
            }

            results.gameObject.SetActive(settling || terminalDisplay);
            if (terminalDisplay && !settling)
                results.text = "<b>SHIFT PAY</b>\nTOTAL " + (ledger.TotalMass * rate).ToString("0");
            if (settling)
            {
                string footer = phase == ShiftPhase.Waiting ? "Move loose bags to storage." :
                    phase == ShiftPhase.Finished ? EndSummary(ledger, rate) : "";
                results.text = terminalDisplay
                    ? $"<b>FLIGHT {ledger.Round}</b>   {ledger.Processed}/{ledger.Dropped} ({ledger.Rate:P0})\n" +
                      $"PAY {ledger.RoundMass * rate:0}   THROWS {throwHits}/{throwAttempts}\n{footer}"
                    : $"FLIGHT {ledger.Round}\nPROCESSING  {ledger.Rate:P0}   PAY  {ledger.RoundMass * rate:0}\n{footer}";
            }

            string hint = phase == ShiftPhase.Calibration ? "Extend both arms and press both grips." :
                ledger.Round == 1 && work ? TutorialHint(elapsed) : "";
            if (terminalDisplay)
            {
                hint = phase switch
                {
                    ShiftPhase.Calibration => "<b>READY FOR YOUR SHIFT?</b>\nExtend arms and squeeze both grips to calibrate.\nOr press right A to start at the default reach.",
                    ShiftPhase.Assignment => "<b>STAND BY</b>\nWatch the floor under the chute for the next bag.",
                    _ => hint
                };
                if (ledger.Round == 1 && work && elapsed >= 30 && elapsed < 40)
                    hint = "Heavy luggage needs both triggers. Let it settle, then release together.";
                if (ledger.Round == 2 && work && elapsed < 20)
                    hint = "Turn bags to look for a lighter tag. Use the yellow isolation bin.";
            }
            tutorial.gameObject.SetActive(hint.Length != 0);
            if (hint.Length != 0)
                tutorial.text = hint;
            tutorialArrows[0].SetActive(ledger.Round == 1 && work && elapsed < 10);
            tutorialArrows[1].SetActive(ledger.Round == 1 && work && elapsed >= 10 && elapsed < 20);
            tutorialArrows[2].SetActive(ledger.Round == 1 && work && elapsed >= 40 && elapsed < 45);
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
