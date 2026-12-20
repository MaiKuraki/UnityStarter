using System;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Profiling;

namespace CycloneGames.EventBus.Tests
{
    internal static class AllocProbe
    {
        private const string HostUnusable =
            "The Unity GC.Alloc profiler counter did not observe a known allocation. "
            + "Skipping the zero-allocation assertion for ";

        private static readonly Lazy<bool> Measurable = new Lazy<bool>(Probe);
        private static readonly Lazy<long> MeasurementOverhead = new Lazy<long>(ProbeOverhead);

        internal static bool TryMeasure(Action body, out long allocationCount)
        {
            allocationCount = 0;
            if (!Measurable.Value)
            {
                body();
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

        internal static void SkipUnmeasurable(string path)
        {
            Assert.Ignore(HostUnusable + path + ".");
        }

        internal static void NoteUnmeasurable(string path)
        {
            TestContext.WriteLine(
                "[EventBus Alloc] " + path + ": profiler allocation counter unavailable; "
                + "the handle-recycling count below is the GC-independent judgement.");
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

        internal sealed class ReferenceComparer : IEqualityComparer<object>
        {
            internal static readonly ReferenceComparer Instance = new ReferenceComparer();

            public new bool Equals(object x, object y)
            {
                return ReferenceEquals(x, y);
            }

            public int GetHashCode(object obj)
            {
                return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
            }
        }
    }
}
