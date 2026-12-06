using System;
using NUnit.Framework;
using Unity.Profiling;

namespace CycloneGames.GameplayTags.Tests.Performance
{
    internal static class TagsAllocationProbe
    {
        private static readonly Lazy<bool> Measurable = new(Probe);
        private static readonly Lazy<long> MeasurementOverhead = new(ProbeOverhead);

        internal static void AssertNoAllocations(Action operation, string message)
        {
            if (!TryMeasure(operation, out long allocationCount))
            {
                Assert.Ignore("ProfilerRecorder GC.Alloc is unavailable on this host; allocation behavior was not measured.");
            }

            Assert.That(allocationCount, Is.Zero, message);
        }

        private static bool TryMeasure(Action operation, out long allocationCount)
        {
            if (!Measurable.Value)
            {
                operation();
                allocationCount = 0;
                return false;
            }

            operation();
            long minimum = long.MaxValue;
            for (int sample = 0; sample < 3; sample++)
            {
                using ProfilerRecorder recorder = CreateRecorder();
                recorder.Start();
                operation();
                recorder.Stop();
                long measured = Math.Max(0, SumSamples(recorder) - MeasurementOverhead.Value);
                minimum = Math.Min(minimum, measured);
            }

            allocationCount = minimum;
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
            return SumSamples(recorder) > 0;
        }

        private static long ProbeOverhead()
        {
            long minimum = long.MaxValue;
            for (int sample = 0; sample < 3; sample++)
            {
                using ProfilerRecorder recorder = CreateRecorder();
                recorder.Start();
                recorder.Stop();
                long count = SumSamples(recorder);
                minimum = Math.Min(minimum, count);
            }

            return minimum;
        }

        private static ProfilerRecorder CreateRecorder()
        {
            return new ProfilerRecorder(
                ProfilerCategory.Memory,
                "GC.Alloc",
                1024,
                ProfilerRecorderOptions.WrapAroundWhenCapacityReached |
                ProfilerRecorderOptions.SumAllSamplesInFrame |
                ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
        }

        private static long SumSamples(ProfilerRecorder recorder)
        {
            long total = 0;
            for (int i = 0; i < recorder.Count; i++)
            {
                total += recorder.GetSample(i).Count;
            }

            return total;
        }
    }
}
