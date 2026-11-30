using System;
using CycloneGames.Choreography.Core;

namespace CycloneGames.Choreography.NetworkClock
{
    /// <summary>
    /// Maps an authority-aligned clock onto section-local choreography time. The current playhead is
    /// read from <c>ChoreographyClockState</c>; the source stores only its anchor and options.
    /// </summary>
    public sealed class ChoreographyNetworkClockSource : IChoreographyExternalClockSource
    {
        private readonly IChoreographyNetworkTimeProvider _provider;
        private readonly ChoreographyNetworkClockOptions _options;
        private double _startServerSeconds;

        public ChoreographyNetworkClockSource(
            IChoreographyNetworkTimeProvider provider,
            double startServerSeconds,
            ChoreographyNetworkClockOptions options = default)
        {
            _provider = provider ?? throw new ArgumentNullException(nameof(provider));
            _startServerSeconds = Sanitize(startServerSeconds);
            _options = options;
        }

        /// <summary>Authority clock value at which this playback starts.</summary>
        public double StartServerSeconds => _startServerSeconds;

        /// <summary>
        /// Re-anchors playback after clock resynchronization or authority migration. Owner-thread only;
        /// the rewind policy decides whether the playhead waits for the new anchor to catch up.
        /// </summary>
        public void Rebase(double startServerSeconds)
        {
            _startServerSeconds = Sanitize(startServerSeconds);
        }

        public bool TryGetSample(in ChoreographyClockState state, out ChoreographyExternalClockSample sample)
        {
            if (!_provider.TryGetTime(out ChoreographyNetworkTime time))
            {
                sample = ChoreographyExternalClockSample.Unavailable;
                return false;
            }

            double elapsed = time.ServerSeconds - _startServerSeconds;
            if (elapsed < 0d)
            {
                elapsed = 0d;
            }

            double localTime = elapsed * state.Speed - state.SectionStart;
            if (localTime < 0d)
            {
                localTime = 0d;
            }

            if (localTime > state.SectionDuration)
            {
                localTime = state.SectionDuration;
            }

            // A backwards absolute step makes ChoreographyPlayer reset its cursors, stop active clips,
            // and re-dispatch every timeline event. Hold the playhead at SectionLocalTime for clock
            // jitter and for Clamp; a larger rewind passes through only when the host selected Rewind
            // and stays confined to the active section.
            double rewind = state.SectionLocalTime - localTime;
            bool hold = rewind > 0d
                && (_options.RewindPolicy == ChoreographyNetworkClockRewindPolicy.Clamp
                    || (_options.RewindToleranceSeconds > 0d
                        && rewind <= _options.RewindToleranceSeconds));
            if (hold)
            {
                localTime = state.SectionLocalTime;
            }

            double maximumAdvance = _options.MaximumAdvanceSecondsPerSample;
            if (maximumAdvance > 0d && localTime - state.SectionLocalTime > maximumAdvance)
            {
                localTime = state.SectionLocalTime + maximumAdvance;
            }

            sample = ChoreographyExternalClockSample.FromLocalTime(
                localTime,
                completed: false,
                sourceTime: time.ServerSeconds,
                tickIndex: time.TickIndex,
                tickRate: time.TickRate);
            return true;
        }

        private static double Sanitize(double value)
        {
            return double.IsNaN(value) || double.IsInfinity(value) ? 0d : value;
        }
    }
}
