using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;

namespace Baggage
{
    internal sealed class PerformanceMetrics : IDisposable
    {
        private static readonly bool HasGraphics = SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
        private readonly List<XRDisplaySubsystem> displays = new();
        private readonly FrameTiming[] frameTiming = new FrameTiming[1];
        private readonly ProfilerRecorder main = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread");
        private readonly ProfilerRecorder physics = ProfilerRecorder.StartNew(ProfilerCategory.Physics, "Physics.Simulate");
        private readonly ProfilerRecorder draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
        private readonly ProfilerRecorder triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
        private readonly ProfilerRecorder allocation = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
        private readonly List<double> frames = new(2048);
        private readonly List<double> cpu = new(2048);
        private readonly List<double> gpu = new(2048);
        private readonly List<double> solver = new(2048);
        private readonly List<double> drawCalls = new(2048);
        private readonly List<double> triangleCounts = new(2048);
        private readonly List<double> allocations = new(2048);
        private XRDisplaySubsystem display;

        public float DisplayHz
        {
            get
            {
                SubsystemManager.GetSubsystems(displays);
                display = displays.Find(candidate => candidate.running);
                return display != null && display.TryGetDisplayRefreshRate(out float rate) ? rate : 0;
            }
        }

        public void Reset()
        {
            frames.Clear();
            cpu.Clear();
            gpu.Clear();
            solver.Clear();
            drawCalls.Clear();
            triangleCounts.Clear();
            allocations.Clear();
        }

        public void Sample(double interval)
        {
            frames.Add(interval * 1000);
            if (HasGraphics)
                FrameTimingManager.CaptureFrameTimings();
            bool timingAvailable = HasGraphics && FrameTimingManager.GetLatestTimings(1, frameTiming) != 0;
            if (timingAvailable && frameTiming[0].cpuMainThreadFrameTime > 0)
                cpu.Add(frameTiming[0].cpuMainThreadFrameTime);
            else
                Read(main, cpu, 1e-6);

            if (HasGraphics)
            {
                if (display != null && display.TryGetAppGPUTimeLastFrame(out float seconds) && seconds > 0)
                    gpu.Add(seconds * 1000);
                else if (timingAvailable && frameTiming[0].gpuFrameTime > 0)
                    gpu.Add(frameTiming[0].gpuFrameTime);
                Read(draws, drawCalls);
                Read(triangles, triangleCounts);
            }

            Read(physics, solver, 1e-6);
            Read(allocation, allocations);
        }

        private static void Read(ProfilerRecorder record, List<double> destination, double scale = 1)
        {
            if (record.Valid && record.Count > 0)
                destination.Add(record.LastValue * scale);
        }

        public string Summarize() => string.Join(",", frames.Count, Number(Percentile(frames, 0.50)),
            Number(Percentile(frames, 0.95)), Number(Percentile(cpu, 0.95)), Number(Percentile(gpu, 0.95)),
            Number(Percentile(solver, 0.95)), Number(Percentile(drawCalls, 1)), Number(Percentile(triangleCounts, 1)),
            Number(Percentile(allocations, 0.95)));

        internal static double Percentile(List<double> values, double proportion)
        {
            if (values.Count == 0)
                return double.NaN;
            values.Sort();
            int index = Mathf.Clamp((int)Math.Ceiling(proportion * values.Count) - 1, 0, values.Count - 1);
            return values[index];
        }

        internal static string Number(double value) => double.IsNaN(value)
            ? "NA"
            : value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

        public void Dispose()
        {
            main.Dispose();
            physics.Dispose();
            draws.Dispose();
            triangles.Dispose();
            allocation.Dispose();
        }
    }
}
