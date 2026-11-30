namespace CycloneGames.Choreography.NetworkClock
{
    /// <summary>
    /// One sample of an authority-aligned clock expressed in seconds. All values are sanitized at
    /// construction so consumers never have to guard against non-finite arithmetic.
    /// </summary>
    public readonly struct ChoreographyNetworkTime
    {
        /// <summary>Estimated authoritative time on the timeline shared by all peers, in seconds.</summary>
        public readonly double ServerSeconds;

        /// <summary>Authority tick carried through to samples, or -1 when the provider has no tick domain.</summary>
        public readonly long TickIndex;

        /// <summary>Ticks per second, or 0 when the provider has no tick domain.</summary>
        public readonly double TickRate;

        public ChoreographyNetworkTime(double serverSeconds, long tickIndex = -1L, double tickRate = 0d)
        {
            ServerSeconds = double.IsNaN(serverSeconds) || double.IsInfinity(serverSeconds) ? 0d : serverSeconds;
            TickIndex = tickIndex;
            TickRate = tickRate > 0d && !double.IsNaN(tickRate) && !double.IsInfinity(tickRate) ? tickRate : 0d;
        }
    }
}
