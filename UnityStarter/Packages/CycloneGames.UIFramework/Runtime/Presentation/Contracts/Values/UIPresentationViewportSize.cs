using System;

namespace CycloneGames.UIFramework.Presentation
{
    public readonly struct UIPresentationViewportSize
        : IEquatable<UIPresentationViewportSize>
    {
        private const int MinimumDimension = 16;
        private const int MaximumDimension = 4096;

        private readonly int width;
        private readonly int height;
        private readonly int depth;

        public UIPresentationViewportSize(int width, int height, int depth)
        {
            this.width = width;
            this.height = height;
            this.depth = depth;
        }

        public int Width => width;

        public int Height => height;

        public int Depth => depth;

        public bool IsValid =>
            width >= MinimumDimension
            && width <= MaximumDimension
            && height >= MinimumDimension
            && height <= MaximumDimension
            && (depth == 0 || depth == 16 || depth == 24);

        public UIPresentationResult Validate()
        {
            if (width < MinimumDimension
                || width > MaximumDimension
                || height < MinimumDimension
                || height > MaximumDimension)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.InvalidRequest,
                    "Presentation viewport dimensions must be within 16..4096.");
            }

            if (depth != 0 && depth != 16 && depth != 24)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.InvalidRequest,
                    "Presentation viewport depth must be 0, 16 or 24.");
            }

            return UIPresentationResult.Success;
        }

        public bool Equals(UIPresentationViewportSize other)
        {
            return width == other.width
                && height == other.height
                && depth == other.depth;
        }

        public override bool Equals(object obj)
        {
            return obj is UIPresentationViewportSize other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = width;
                hash = (hash * 397) ^ height;
                hash = (hash * 397) ^ depth;
                return hash;
            }
        }

        public static bool operator ==(
            UIPresentationViewportSize left,
            UIPresentationViewportSize right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(
            UIPresentationViewportSize left,
            UIPresentationViewportSize right)
        {
            return !left.Equals(right);
        }

        public override string ToString()
        {
            return width + "x" + height + "x" + depth;
        }
    }
}
