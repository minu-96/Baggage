using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Baggage
{
    [DefaultExecutionOrder(-80)]
    public sealed class ShiftSession : MonoBehaviour
    {
        [SerializeField] private ShiftSchedule[] schedules;
        [SerializeField] private BeamSystem beams;
        [SerializeField] private BeamHandInput restartHand;
        [SerializeField] private WorkshopPath path;
        [SerializeField] private BeltLoader loader;
        [SerializeField] private ShiftZones zones;
        [SerializeField] private PileField pile;
        [SerializeField] private FlightBoard board;
        [SerializeField] private BaggageItem lightBag;
        [SerializeField] private BaggageItem heavyBag;
        [SerializeField] private BaggageItem[] bagVariants;
        [SerializeField] private GameObject lighterMark;
        [SerializeField] private Transform[] outlets;
        [SerializeField] private GameObject[] warnings;
        [SerializeField] private AudioSource cueSource;
        [SerializeField] private AudioSource alarmSource;
        [SerializeField] private AudioClip calibrationVoice;
        [SerializeField, Min(0)] private float calibrationSeconds = 15f;
        [SerializeField, Min(0)] private float wagePerKg = 1f;
        [SerializeField, Min(1)] private float displayHz = 72f;
        [SerializeField, Range(0f, 1f)] private float minimumRoundRate = 0.5f;
        [SerializeField] private bool guidedStart;
        [SerializeField, Min(0.1f)] private float restartHoldSeconds = 0.75f;
        private double restartSince = double.PositiveInfinity;
        private int roundThrowAttempts;
        private int roundThrowHits;
        public const int MaxRounds = 3;
        private BaggageItem[][] pool;
        private AudioClip dropCue;
        private AudioClip siren;
        private AudioClip phaseCue;
        private int scheduleIndex;
        private int nextDrop;
        private int nextId;
        private int warnedIndex;
        private double phaseEnds;
        private double workStarts;
        private double refreshAt;
        private bool alarmOn;
        private bool highlighted;
        private float highlightUntil;

        public ShiftPhase Phase { get; private set; }
        public ShiftLedger Ledger { get; } = new();
        public ShiftSchedule Flight => schedules[scheduleIndex];
        private int RoundLimit => Mathf.Min(schedules.Length, MaxRounds);

        public void ConfigureStage(ShiftSchedule[] flightSchedules, BeamSystem system, BeamHandInput right,
            WorkshopPath route, BeltLoader belt, ShiftZones destinations, PileField field, FlightBoard view)
        {
            schedules = flightSchedules;
            beams = system;
            restartHand = right;
            path = route;
            loader = belt;
            zones = destinations;
            pile = field;
            board = view;
        }

        public void ConfigureDrops(BaggageItem lightPrefab, BaggageItem heavyPrefab, GameObject mark,
            Transform[] dropOutlets, GameObject[] cues, AudioSource sound, AudioSource hazard, AudioClip voice)
        {
            lightBag = lightPrefab;
            heavyBag = heavyPrefab;
            lighterMark = mark;
            outlets = dropOutlets;
            warnings = cues;
            cueSource = sound;
            alarmSource = hazard;
            calibrationVoice = voice;
        }

        public void EnableGuidedStart() => guidedStart = true;

        public void ConfigureVariants(BaggageItem[] variants) => bagVariants = variants;

        private void Start()
        {
            Application.targetFrameRate = Mathf.RoundToInt(displayHz);
            dropCue = ShiftAudio.Tone("Drop warning", 0.15f, 650, 480);
            siren = ShiftAudio.Tone("Loader alarm", 0.7f, 400, 820);
            phaseCue = ShiftAudio.Tone("Departure chime", 0.36f, 410, 680);
            var staging = new GameObject("Baggage pool");
            staging.transform.SetParent(transform, false);
            staging.SetActive(false);
            var lightVariants = VariantsFor(BaggageWeight.Light, lightBag);
            var heavyVariants = VariantsFor(BaggageWeight.Heavy, heavyBag);
            int lightIndex = 0;
            int heavyIndex = 0;
            pool = new BaggageItem[RoundLimit][];
            for (int round = 0; round < RoundLimit; round++)
            {
                pool[round] = new BaggageItem[schedules[round].Drops.Length];
                for (int i = 0; i < pool[round].Length; i++)
                {
                    var prefab = schedules[round].Drops[i].Weight == BaggageWeight.Heavy
                        ? heavyVariants[heavyIndex++ % heavyVariants.Count] : lightVariants[lightIndex++ % lightVariants.Count];
                    var item = Instantiate(prefab, staging.transform);
                    var mark = Instantiate(lighterMark, item.transform);
                    var collider = item.GetComponent<BoxCollider>();
                    mark.transform.localPosition = collider.center + Vector3.forward * (collider.size.z * 0.5f + 0.003f);
                    item.SetHazardMarker(mark);
                    item.gameObject.SetActive(false);
                    pool[round][i] = item;
                    pile.Track(item);
                }
            }
            staging.SetActive(true);

            loader.Entered += Admit;
            loader.Completed += Complete;
            loader.Cancelled += Rollback;
            loader.DetectedHazard += Alarm;
            zones.Isolated += Isolate;
            beams.Calibrated += EndCalibration;
            ResetSession(Time.unscaledTimeAsDouble);
            StartCoroutine(QuestTiming.Request(displayHz));
            string benchmark = gameObject.scene.name switch
            {
                "Core" => "Performance",
                "Terminal" => "TerminalPerformance",
                _ => null
            };
            if (Debug.isDebugBuild && benchmark != null && Application.CanStreamedLevelBeLoaded(benchmark))
                gameObject.AddComponent<PerformanceEntry>();
        }

        private List<BaggageItem> VariantsFor(BaggageWeight weight, BaggageItem fallback)
        {
            var variants = new List<BaggageItem>();
            if (bagVariants != null)
                foreach (var variant in bagVariants)
                    if (variant != null && variant.Weight == weight)
                        variants.Add(variant);
            if (variants.Count == 0)
                variants.Add(fallback);
            return variants;
        }

        private void Update()
        {
            double now = Time.unscaledTimeAsDouble;
            if (!guidedStart || Phase == ShiftPhase.Finished)
            {
                if (restartHand.RestartPressed)
                    ResetSession(now);
            }
            else if (Phase == ShiftPhase.Calibration)
            {
                if (restartHand.Tracked && restartHand.StartPressed)
                    BeginShift(now);
            }
            else if (!restartHand.Tracked || !restartHand.RestartHeld)
            {
                restartSince = double.PositiveInfinity;
            }
            else if (double.IsPositiveInfinity(restartSince))
            {
                restartSince = now;
            }
            else if (now - restartSince >= restartHoldSeconds)
            {
                ResetSession(now);
            }
            Advance(now);
        }

        public void ResetSession(double now)
        {
            beams.ResetGrips();
            path.SetLoadingDistance(schedules[0].WorkDistance, loader.transform);
            path.ResetPosition();
            zones.ClearStorage();
            zones.SetIsolationWindow(double.PositiveInfinity, double.PositiveInfinity);
            loader.ResetLoader();
            loader.SetWindow(double.PositiveInfinity, double.PositiveInfinity);
            foreach (var round in pool)
                foreach (var item in round)
                {
                    item.Park(0, 0, new Pose(Vector3.zero, Quaternion.identity));
                    item.gameObject.SetActive(false);
                }
            ClearWarnings();
            cueSource.Stop();
            alarmSource.Stop();
            alarmOn = false;
            Ledger.Reset();
            scheduleIndex = nextDrop = nextId = 0;
            warnedIndex = -1;
            highlighted = false;
            highlightUntil = 0;
            refreshAt = 0;
            workStarts = double.PositiveInfinity;
            restartSince = double.PositiveInfinity;
            phaseEnds = guidedStart ? double.PositiveInfinity : now + calibrationSeconds;
            Phase = ShiftPhase.Calibration;
            if (calibrationVoice != null)
                cueSource.PlayOneShot(calibrationVoice);
            UpdateView(now);
        }

        private void EndCalibration() => BeginShift(Time.unscaledTimeAsDouble);

        public void BeginShift(double now)
        {
            if (Phase == ShiftPhase.Calibration)
                phaseEnds = System.Math.Min(phaseEnds, now);
        }

        public void Advance(double now)
        {
            while (now >= phaseEnds)
            {
                double boundary = phaseEnds;
                switch (Phase)
                {
                    case ShiftPhase.Calibration:
                        Assign(boundary);
                        break;
                    case ShiftPhase.Assignment:
                        SetPhase(ShiftPhase.Boarding, workStarts + Flight.WorkSeconds);
                        break;
                    case ShiftPhase.Boarding:
                    case ShiftPhase.FinalCall:
                    case ShiftPhase.DoorClose:
                        SpawnDue(Flight.WorkSeconds);
                        loader.SettleDeparture();
                        Ledger.SettleRound(minimumRoundRate, RoundLimit);
                        if (guidedStart)
                            Debug.Log($"[BAGGAGE] R{Ledger.Round} {Flight.Flight}: processed={Ledger.Processed}/{Ledger.Dropped}, " +
                                $"throwHits={loader.ThrowHits - roundThrowHits}/{loader.ThrowAttempts - roundThrowAttempts}");
                        ClearWarnings();
                        SetPhase(ShiftPhase.Settlement, boundary + Flight.SettlementSeconds);
                        break;
                    case ShiftPhase.Settlement:
                        if (Ledger.EndReason == ShiftEndReason.InProgress)
                            SetPhase(ShiftPhase.Waiting, boundary + Flight.WaitingSeconds);
                        else
                            SetPhase(ShiftPhase.Finished, double.PositiveInfinity);
                        break;
                    case ShiftPhase.Waiting:
                        scheduleIndex++;
                        Assign(boundary);
                        break;
                    default:
                        return;
                }
            }

            if (Phase == ShiftPhase.Boarding || Phase == ShiftPhase.FinalCall || Phase == ShiftPhase.DoorClose)
            {
                double elapsed = now - workStarts;
                var stage = Flight.DuringWork(elapsed);
                if (stage != Phase)
                    SetPhase(stage, phaseEnds);
                SpawnDue(elapsed);
                AdvanceWarning(elapsed);
            }

            if (alarmOn && !loader.Stopped(now))
            {
                alarmSource.Stop();
                alarmOn = false;
            }

            if (now >= refreshAt)
                UpdateView(now);
        }

        private void Assign(double now)
        {
            Ledger.BeginRound(scheduleIndex + 1);
            roundThrowAttempts = loader.ThrowAttempts;
            roundThrowHits = loader.ThrowHits;
            path.SetLoadingDistance(Flight.WorkDistance, loader.transform);
            nextDrop = 0;
            warnedIndex = -1;
            workStarts = now + Flight.AssignmentSeconds;
            double departure = workStarts + Flight.WorkSeconds;
            loader.SetWindow(workStarts, departure);
            zones.SetIsolationWindow(workStarts, departure);
            SetPhase(ShiftPhase.Assignment, workStarts);
        }

        private void SetPhase(ShiftPhase next, double end)
        {
            Phase = next;
            phaseEnds = end;
            refreshAt = 0;
            if (next == ShiftPhase.Assignment || next == ShiftPhase.FinalCall || next == ShiftPhase.DoorClose ||
                next == ShiftPhase.Settlement)
                cueSource.PlayOneShot(phaseCue, 0.45f);
        }

        private void SpawnDue(double elapsed)
        {
            var drops = Flight.Drops;
            double close = Flight.WorkSeconds - Flight.DoorCloseLead;
            while (nextDrop < drops.Length && elapsed >= drops[nextDrop].Seconds && drops[nextDrop].Seconds < close)
            {
                var spec = drops[nextDrop];
                var outlet = outlets[spec.Outlet];
                var item = pool[scheduleIndex][nextDrop];
                item.Park(++nextId, Ledger.Round, new Pose(outlet.position, Quaternion.Euler(0f, spec.Yaw, 0f)));
                item.SetLighter(Ledger.Round > 1 && spec.HasLighter);
                item.gameObject.SetActive(true);
                item.Drop(Vector3.zero);
                Ledger.RegisterDrop();
                nextDrop++;
                ClearWarnings();
            }
        }

        private void AdvanceWarning(double elapsed)
        {
            if (nextDrop >= Flight.Drops.Length || warnedIndex == nextDrop || Phase == ShiftPhase.DoorClose)
                return;

            var spec = Flight.Drops[nextDrop];
            if (elapsed < spec.Seconds - Flight.WarningSeconds)
                return;
            warnedIndex = nextDrop;
            warnings[spec.Outlet].SetActive(true);
            cueSource.transform.position = outlets[spec.Outlet].position;
            cueSource.PlayOneShot(dropCue);
        }

        private void ClearWarnings()
        {
            foreach (var warning in warnings)
                warning.SetActive(false);
        }

        private void UpdateView(double now)
        {
            refreshAt = now + 0.1;
            double elapsed = now < workStarts ? 0 : now - workStarts;
            board.Show(Flight, Phase, Ledger, elapsed, now, wagePerKg, highlightUntil, loader.Stopped(now),
                loader.ThrowHits - roundThrowHits, loader.ThrowAttempts - roundThrowAttempts);
            bool guideBelt = Ledger.Round == 1 && Phase == ShiftPhase.Boarding && elapsed >= 20 && elapsed < 30;
            loader.GuideReady(!guidedStart && guideBelt && (int)(now * 4) % 2 == 0);
        }

        private void Admit(BaggageItem item) => Ledger.Admit(item.Id, item.DropRound, item.Body.mass);
        private void Rollback(BaggageItem item) => Ledger.Cancel(item.Id);

        private void Complete(BaggageItem item)
        {
            if (Ledger.Confirm(item.Id) && !highlighted)
            {
                highlighted = true;
                highlightUntil = Time.unscaledTime + 2.5f;
            }
        }

        private void Isolate(BaggageItem item)
        {
            Admit(item);
            Complete(item);
        }

        private void Alarm()
        {
            alarmOn = true;
            alarmSource.clip = siren;
            alarmSource.loop = true;
            alarmSource.Play();
            refreshAt = 0;
        }

        private void OnDestroy()
        {
            if (loader != null)
            {
                loader.Entered -= Admit;
                loader.Completed -= Complete;
                loader.Cancelled -= Rollback;
                loader.DetectedHazard -= Alarm;
            }
            if (zones != null)
                zones.Isolated -= Isolate;
            if (beams != null)
                beams.Calibrated -= EndCalibration;
            Destroy(dropCue);
            Destroy(siren);
            Destroy(phaseCue);
        }
    }
}
