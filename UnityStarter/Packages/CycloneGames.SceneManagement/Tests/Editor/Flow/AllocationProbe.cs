using System;
using NUnit.Framework;
using Unity.Profiling;

namespace CycloneGames.SceneManagement.Tests.Editor
{
    /// <summary>
    /// Measures managed allocations of a synchronous body. This Editor runtime reports no increment through
    /// GC.GetAllocatedBytesForCurrentThread, so the GC.Alloc profiler counter is the only reliable source.
    /// The first measured window is discarded: starting a recorder and JIT compiling the measured path add a
    /// fixed number of samples that belong to the measurement, not to the code under test.
    /// </summary>
    internal static class AllocationProbe
    {
        internal static long Measure(Action body)
        {
            MeasureOnce(body);
            return MeasureOnce(body);
        }

        private static long MeasureOnce(Action body)
        {
            using ProfilerRecorder recorder = new ProfilerRecorder(
                ProfilerCategory.Memory,
                "GC.Alloc",
                1,
                ProfilerRecorderOptions.WrapAroundWhenCapacityReached
                    | ProfilerRecorderOptions.SumAllSamplesInFrame);

            Assert.That(recorder.Valid, Is.True, "GC.Alloc ProfilerRecorder is unavailable in this Editor.");

            recorder.Start();
            body();
            recorder.Stop();

            return recorder.Count > 0 ? recorder.GetSample(0).Count : 0;
        }
    }
}
