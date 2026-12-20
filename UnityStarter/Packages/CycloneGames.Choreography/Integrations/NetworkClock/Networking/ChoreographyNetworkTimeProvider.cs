using System;
using CycloneGames.Networking;

namespace CycloneGames.Choreography.NetworkClock.Networking
{
    /// <summary>
    /// Adapts an <see cref="INetworkTimeSource"/> whose local seconds already track the authority
    /// timeline. Clock estimation, RTT compensation, and smoothing belong to the provider; this
    /// adapter only carries the sample and its tick domain across the assembly boundary.
    /// </summary>
    public sealed class ChoreographyNetworkTimeProvider : IChoreographyNetworkTimeProvider
    {
        private readonly INetworkTimeSource _source;

        public ChoreographyNetworkTimeProvider(INetworkTimeSource source)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
        }

        public bool TryGetTime(out ChoreographyNetworkTime time)
        {
            double seconds = _source.LocalTimeSeconds;
            if (double.IsNaN(seconds) || double.IsInfinity(seconds))
            {
                time = default;
                return false;
            }

            NetworkTickId tick = _source.LocalTick;
            NetworkTickRate rate = _source.TickRate;
            time = new ChoreographyNetworkTime(
                seconds,
                tick.IsValid ? tick.Value : -1L,
                rate.TicksPerSecond);
            return true;
        }
    }
}
