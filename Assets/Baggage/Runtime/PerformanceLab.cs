using System;
using System.Collections;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Baggage
{
    public enum PerformanceCondition { Awake, Sleeping, Impact }

    public sealed class PerformanceLab : MonoBehaviour
    {
        public static readonly int[] Counts = { 100, 200, 300, 400 };
        public const string CsvHeader = "platform,graphics,bags,condition,initial_awake,peak_awake,display_hz,frames," +
            "frame_p50_ms,frame_p95_ms,cpu_main_p95_ms,app_gpu_p95_ms,physics_p95_ms,draw_calls_peak,triangles_peak,gc_p95_bytes";
        private const int Columns = 10;
        private const int Rows = 8;

        [SerializeField] private BaggageItem[] variants;
        [SerializeField] private PileField pile;
        [SerializeField] private BeamHandInput right;
        [SerializeField] private TMP_Text board;
        [SerializeField, Min(0f)] private float warmupSeconds = 2.5f;
        [SerializeField, Min(0.1f)] private float captureSeconds = 5f;
        [SerializeField, Min(1f)] private float displayHz = 72f;
        [SerializeField] private bool terminalLayout;
        private BaggageItem[] bags;
        private BaggageItem probe;
        private int activeCount;
        private PerformanceMetrics metrics;

        public int ActiveCount => activeCount;

        public void Configure(BaggageItem[] bagVariants, PileField field, BeamHandInput rightHand, TMP_Text status)
        {
            variants = bagVariants;
            pile = field;
            right = rightHand;
            board = status;
        }

        public void UseTerminalLayout() => terminalLayout = true;

        private void Start()
        {
            Application.targetFrameRate = Mathf.RoundToInt(displayHz);
            StartCoroutine(QuestTiming.Request(displayHz));
            if (!Application.isBatchMode)
                StartCoroutine(Run(warmupSeconds, captureSeconds));
        }

        private void Update()
        {
            if (right.RestartPressed)
            {
                if (gameObject.scene.name == "TerminalPerformance" && Application.CanStreamedLevelBeLoaded("Terminal"))
                    SceneManager.LoadScene("Terminal");
                else if (Application.CanStreamedLevelBeLoaded("Core"))
                    SceneManager.LoadScene("Core");
            }
        }

        public void Prepare(int count)
        {
            EnsurePool();
            count = Mathf.Clamp(count, 0, bags.Length);
            activeCount = count;
            int cells = Columns * Rows;
            var heights = new float[cells];
            Vector2 spacing = terminalLayout ? new Vector2(0.59f, 0.55f) : new Vector2(0.42f, 0.36f);
            for (int index = 0; index < bags.Length; index++)
            {
                var item = bags[index];
                if (item.gameObject.activeSelf)
                    item.gameObject.SetActive(false);
                if (index >= count)
                    continue;

                int cell = index % cells;
                var size = item.GetComponent<BoxCollider>().size;
                var spot = new Vector3((cell % Columns - (Columns - 1) * 0.5f) * spacing.x + 0.40f,
                    heights[cell] + size.y * 0.5f, 0.46f + cell / Columns * spacing.y);
                heights[cell] += size.y;
                item.Park(index + 1, 0, new Pose(spot, Quaternion.identity));
                item.gameObject.SetActive(true);
                item.Drop(Vector3.zero);
            }
            probe.gameObject.SetActive(false);
        }

        public void ApplyCondition(PerformanceCondition condition)
        {
            for (int index = 0; index < activeCount; index++)
            {
                if (condition == PerformanceCondition.Awake)
                    bags[index].Body.WakeUp();
                else
                    bags[index].MarkSleeping();
            }
        }

        public int CountAwake()
        {
            int count = 0;
            for (int index = 0; index < activeCount; index++)
                if (!bags[index].Body.IsSleeping())
                    count++;
            return count;
        }

        public void LaunchImpact()
        {
            probe.Park(401, 0, new Pose(new Vector3(0.61f, 0.12f, 0.06f), Quaternion.identity));
            probe.gameObject.SetActive(true);
            probe.ReturnFromLoader(Vector3.forward * 4.5f);
        }

        private void EnsurePool()
        {
            if (bags != null)
                return;
            pile.AutomaticSleep = false;
            bags = new BaggageItem[Counts[Counts.Length - 1]];
            for (int index = 0; index < bags.Length; index++)
            {
                bags[index] = Instantiate(variants[index % variants.Length], transform);
                bags[index].gameObject.SetActive(false);
                pile.Track(bags[index]);
            }
            probe = Instantiate(Array.Find(variants, item => item.Weight == BaggageWeight.Light), transform);
            probe.gameObject.SetActive(false);
        }

        public IEnumerator Run(float warmup, float capture, string csvPath = null)
        {
            csvPath ??= Path.Combine(Application.persistentDataPath, "baggage-benchmark.csv");
            bool saved = Write(csvPath, CsvHeader, append: false);
            metrics = new PerformanceMetrics();
            foreach (int count in Counts)
            {
                Prepare(count);
                foreach (PerformanceCondition condition in Enum.GetValues(typeof(PerformanceCondition)))
                {
                    if (condition != PerformanceCondition.Awake)
                        Prepare(count);
                    board.text = $"PERFORMANCE TEST  {count}\n{condition.ToString().ToUpperInvariant()}  /  Look toward the pile";
                    yield return new WaitForSecondsRealtime(warmup);
                    ApplyCondition(condition);
                    int initialAwake = CountAwake();
                    int peakAwake = initialAwake;
                    if (condition == PerformanceCondition.Impact)
                        LaunchImpact();

                    float refreshRate = metrics.DisplayHz;
                    metrics.Reset();
                    double finish = Time.realtimeSinceStartupAsDouble + capture;
                    double previous = Time.realtimeSinceStartupAsDouble;
                    do
                    {
                        yield return null;
                        double now = Time.realtimeSinceStartupAsDouble;
                        metrics.Sample(now - previous);
                        previous = now;
                        if (condition == PerformanceCondition.Impact)
                            peakAwake = Mathf.Max(peakAwake, CountAwake());
                    } while (Time.realtimeSinceStartupAsDouble < finish);

                    peakAwake = Mathf.Max(peakAwake, CountAwake());
                    string hz = refreshRate > 0 ? PerformanceMetrics.Number(refreshRate) : "NA";
                    string row = $"{Application.platform},{SystemInfo.graphicsDeviceType},{count},{condition}," +
                        $"{initialAwake},{peakAwake},{hz},{metrics.Summarize()}";
                    saved = Write(csvPath, row, append: true) && saved;
                    Debug.Log("[BAGGAGE PERF] " + row);
                }
            }

            Prepare(0);
            string message = saved ? "CSV written to baggage-benchmark.csv." : "CSV unavailable. Results are in the Unity log.";
            board.text = $"PERFORMANCE TEST COMPLETE\n{message}\nPress B to return to R1.";
            metrics.Dispose();
            metrics = null;
        }

        private static bool Write(string path, string line, bool append)
        {
            try
            {
                if (append)
                    File.AppendAllText(path, line + Environment.NewLine);
                else
                    File.WriteAllText(path, line + Environment.NewLine);
                return true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"[BAGGAGE PERF] CSV write failed: {error.Message}");
                return false;
            }
        }

        private void OnDestroy() => metrics?.Dispose();
    }
}
