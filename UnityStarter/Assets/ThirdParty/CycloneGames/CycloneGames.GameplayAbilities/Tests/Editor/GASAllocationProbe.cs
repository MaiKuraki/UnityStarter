using System;
using NUnit.Framework;
using Unity.Profiling;

namespace CycloneGames.GameplayAbilities.Tests.Editor
{
    /// <summary>
    /// Measures managed allocations with Unity's current-thread GC.Alloc marker. The probe skips only
    /// when that marker cannot observe a known allocation on the current host.
    /// </summary>
    internal static class GASAllocationProbe
    {
        private const int ProbeSizeBytes = 64 * 1024;
        private static readonly Lazy<bool> Measurable = new Lazy<bool>(Probe);
        private static readonly Lazy<long> MeasurementOverhead = new Lazy<long>(ProbeOverhead);

        internal static void AssertNoAllocation(Action body, string message)
        {
            if (!TryMeasure(body, out long allocationCount))
            {
                Assert.Ignore(
                    "Unity's GC.Alloc profiler marker does not observe allocations in this host; " +
                    "the zero-allocation claim is unverified here.");
            }

            Assert.That(allocationCount, Is.Zero, message);
        }

        internal static long MeasureAllocationCount(Action body)
        {
            if (!TryMeasure(body, out long allocationCount))
            {
                Assert.Ignore("Unity's GC.Alloc profiler marker is unavailable on this host.");
            }

            return allocationCount;
        }

        private static bool TryMeasure(Action body, out long allocationCount)
        {
            if (!Measurable.Value)
            {
                if (body != null)
                {
                    body();
                }

                allocationCount = 0;
                return false;
            }

            using ProfilerRecorder recorder = CreateRecorder();
            recorder.Start();
            body?.Invoke();
            recorder.Stop();
            long rawCount = recorder.Count > 0 ? recorder.GetSample(0).Count : 0;
            allocationCount = Math.Max(0, rawCount - MeasurementOverhead.Value);
            return true;
        }

        private static bool Probe()
        {
            using ProfilerRecorder recorder = CreateRecorder();
            if (!recorder.Valid)
            {
                return false;
            }

            recorder.Start();
            var payload = new byte[ProbeSizeBytes];
            payload[0] = 1;
            GC.KeepAlive(payload);
            recorder.Stop();
            return recorder.Count > 0 && recorder.GetSample(0).Count > 0;
        }

        private static long ProbeOverhead()
        {
            long minimum = long.MaxValue;
            for (int sample = 0; sample < 3; sample++)
            {
                using ProfilerRecorder recorder = CreateRecorder();
                recorder.Start();
                recorder.Stop();
                long count = recorder.Count > 0 ? recorder.GetSample(0).Count : 0;
                minimum = Math.Min(minimum, count);
            }

            return minimum;
        }

        private static ProfilerRecorder CreateRecorder()
        {
            return new ProfilerRecorder(
                ProfilerCategory.Memory,
                "GC.Alloc",
                1,
                ProfilerRecorderOptions.WrapAroundWhenCapacityReached |
                ProfilerRecorderOptions.SumAllSamplesInFrame |
                ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
        }
    }
}
