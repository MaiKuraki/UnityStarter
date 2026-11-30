namespace CycloneGames.Networking
{
    /// <summary>
    /// Round-trip time jitter estimate. Each sample moves the average by a fixed fraction rather
    /// than replacing it, so one spike perturbs the result instead of defining it.
    /// </summary>
    /// <remarks>
    /// A value type so an adapter can embed it without allocating. Call <see cref="Sample"/>
    /// directly on the field that owns the instance; copying the struct first updates the copy.
    /// </remarks>
    public struct RttStatistics
    {
        private const double SampleWeight = 0.2d;
        private const double HistoryWeight = 0.8d;

        private int _previousSample;
        private int _sampleCount;

        /// <summary>
        /// Exponentially weighted mean of the absolute difference between consecutive samples.
        /// Zero until the second sample arrives.
        /// </summary>
        public double Jitter { get; private set; }

        /// <summary>
        /// Feeds one round-trip measurement in milliseconds. The first call only establishes a
        /// baseline and leaves <see cref="Jitter"/> at zero.
        /// </summary>
        public void Sample(int roundTripMs)
        {
            if (_sampleCount == 0)
            {
                _previousSample = roundTripMs;
                _sampleCount = 1;
                return;
            }

            int delta = roundTripMs - _previousSample;
            if (delta < 0)
            {
                delta = -delta;
            }

            _previousSample = roundTripMs;
            Jitter = Jitter * HistoryWeight + delta * SampleWeight;

            if (_sampleCount < int.MaxValue)
            {
                _sampleCount++;
            }
        }

        /// <summary>
        /// Discards the history. The next sample is treated as a new baseline.
        /// </summary>
        public void Reset()
        {
            _previousSample = 0;
            _sampleCount = 0;
            Jitter = 0d;
        }
    }
}
