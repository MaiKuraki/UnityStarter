using System;

namespace CycloneGames.UIFramework.Presentation
{
    public readonly struct UIPresentationRefreshPolicy
        : IEquatable<UIPresentationRefreshPolicy>
    {
        private const int MinimumIntervalFrames = 1;
        private const int MaximumIntervalFrames = 120;

        private readonly UIPresentationKey mode;
        private readonly int intervalFrames;

        public UIPresentationRefreshPolicy(
            UIPresentationKey mode,
            int intervalFrames)
        {
            this.mode = mode;
            this.intervalFrames = intervalFrames;
        }

        public UIPresentationKey Mode => mode;

        public int IntervalFrames => intervalFrames;

        public bool IsValid =>
            mode.IsValid
            && intervalFrames >= MinimumIntervalFrames
            && intervalFrames <= MaximumIntervalFrames;

        public UIPresentationResult Validate()
        {
            if (!mode.IsValid)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.InvalidKey,
                    "Presentation refresh mode key is required.");
            }

            if (intervalFrames < MinimumIntervalFrames
                || intervalFrames > MaximumIntervalFrames)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.InvalidRequest,
                    "Presentation refresh interval must be within 1..120 frames.");
            }

            return UIPresentationResult.Success;
        }

        public bool Equals(UIPresentationRefreshPolicy other)
        {
            return mode == other.mode
                && intervalFrames == other.intervalFrames;
        }

        public override bool Equals(object obj)
        {
            return obj is UIPresentationRefreshPolicy other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (mode.GetHashCode() * 397) ^ intervalFrames;
            }
        }

        public static bool operator ==(
            UIPresentationRefreshPolicy left,
            UIPresentationRefreshPolicy right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(
            UIPresentationRefreshPolicy left,
            UIPresentationRefreshPolicy right)
        {
            return !left.Equals(right);
        }

        public override string ToString()
        {
            return mode.Value + ":" + intervalFrames;
        }
    }
}
