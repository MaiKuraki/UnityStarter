using System;

namespace CycloneGames.Choreography.NetworkClock
{
    /// <summary>Immutable timing policy for one clock source.</summary>
    public readonly struct ChoreographyNetworkClockOptions
    {
        public readonly ChoreographyNetworkClockRewindPolicy RewindPolicy;

        /// <summary>
        /// Rewinds no larger than this value are treated as clock jitter and clamped regardless of
        /// <see cref="RewindPolicy"/>. Zero disables tolerance-based classification.
        /// </summary>
        public readonly double RewindToleranceSeconds;

        /// <summary>Caps a single forward jump in seconds. Zero disables the cap.</summary>
        public readonly double MaximumAdvanceSecondsPerSample;

        public static ChoreographyNetworkClockOptions Default => default;

        public ChoreographyNetworkClockOptions(
            ChoreographyNetworkClockRewindPolicy rewindPolicy = ChoreographyNetworkClockRewindPolicy.Clamp,
            double rewindToleranceSeconds = 0d,
            double maximumAdvanceSecondsPerSample = 0d)
        {
            if (rewindPolicy != ChoreographyNetworkClockRewindPolicy.Clamp
                && rewindPolicy != ChoreographyNetworkClockRewindPolicy.Rewind)
            {
                throw new ArgumentOutOfRangeException(nameof(rewindPolicy));
            }

            RewindPolicy = rewindPolicy;
            RewindToleranceSeconds = SanitizeNonNegative(rewindToleranceSeconds);
            MaximumAdvanceSecondsPerSample = SanitizeNonNegative(maximumAdvanceSecondsPerSample);
        }

        private static double SanitizeNonNegative(double value)
        {
            return value > 0d && !double.IsNaN(value) && !double.IsInfinity(value) ? value : 0d;
        }
    }
}
