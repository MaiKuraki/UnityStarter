using System;
using Unity.Profiling;

namespace CycloneGames.DeterministicMath.Tests.Performance
{
    internal static class AllocationCounterProbe
    {
        private static readonly Lazy<bool> Measurable = new Lazy<bool>(Probe);
        private static readonly Lazy<long> MeasurementOverhead = new Lazy<long>(ProbeOverhead);

        internal static bool TryMeasure(Action body, out long allocationCount)
        {
            if (!Measurable.Value)
            {
                body();
                allocationCount = 0;
                return false;
            }

            body();
            using ProfilerRecorder recorder = CreateRecorder();
            recorder.Start();
            body();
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
            byte[] payload = new byte[64 * 1024];
            payload[0] = 1;
            GC.KeepAlive(payload);
            recorder.Stop();
            return recorder.Count > 0 && recorder.GetSample(0).Count > 0;
        }

        private static long ProbeOverhead()
        {
            long best = long.MaxValue;
            for (int sample = 0; sample < 3; sample++)
            {
                using ProfilerRecorder recorder = CreateRecorder();
                recorder.Start();
                recorder.Stop();
                long count = recorder.Count > 0 ? recorder.GetSample(0).Count : 0;
                best = Math.Min(best, count);
            }

            return best;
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
