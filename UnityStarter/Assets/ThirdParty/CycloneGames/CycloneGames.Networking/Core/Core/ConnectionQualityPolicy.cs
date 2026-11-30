namespace CycloneGames.Networking
{
    /// <summary>
    /// Maps latency and jitter onto <see cref="ConnectionQuality"/>. Ping sets the base band;
    /// jitter demotes it because an unstable link plays worse than a stable one with the same
    /// average latency.
    /// </summary>
    public static class ConnectionQualityPolicy
    {
        // Jitter thresholds in milliseconds. Noticeable blocks the Excellent band, Demoting costs
        // one band, Severe drops straight to Poor regardless of latency.
        private const double NoticeableJitterMs = 25d;
        private const double DemotingJitterMs = 50d;
        private const double SevereJitterMs = 100d;

        /// <summary>
        /// Classifies a link. Pass zero jitter when the transport does not measure it; the result
        /// then depends on latency alone.
        /// </summary>
        public static ConnectionQuality Classify(int roundTripMs, double jitterMs)
        {
            ConnectionQuality band;
            if (roundTripMs < 50)
            {
                band = ConnectionQuality.Excellent;
            }
            else if (roundTripMs < 100)
            {
                band = ConnectionQuality.Good;
            }
            else if (roundTripMs < 200)
            {
                band = ConnectionQuality.Fair;
            }
            else
            {
                return ConnectionQuality.Poor;
            }

            if (jitterMs >= SevereJitterMs)
            {
                return ConnectionQuality.Poor;
            }

            if (jitterMs >= DemotingJitterMs)
            {
                return Demote(band);
            }

            if (jitterMs >= NoticeableJitterMs && band == ConnectionQuality.Excellent)
            {
                return ConnectionQuality.Good;
            }

            return band;
        }

        private static ConnectionQuality Demote(ConnectionQuality quality)
        {
            switch (quality)
            {
                case ConnectionQuality.Excellent: return ConnectionQuality.Good;
                case ConnectionQuality.Good: return ConnectionQuality.Fair;
                case ConnectionQuality.Fair: return ConnectionQuality.Poor;
                default: return quality;
            }
        }
    }
}
