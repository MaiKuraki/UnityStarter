using System;

namespace CycloneGames.UIFramework.Presentation
{
    public readonly struct UIPresentationResult : IEquatable<UIPresentationResult>
    {
        private readonly UIPresentationFailure failure;

        private UIPresentationResult(UIPresentationFailure failure)
        {
            this.failure = failure;
        }

        public static UIPresentationResult Success =>
            new UIPresentationResult(UIPresentationFailure.None);

        public static UIPresentationResult Fail(UIPresentationFailure failure)
        {
            if (!failure.IsFailure)
            {
                throw new ArgumentException(
                    "Failure result requires a non-None failure.",
                    nameof(failure));
            }

            return new UIPresentationResult(failure);
        }

        public static UIPresentationResult Fail(
            UIPresentationKey errorKey,
            string detail)
        {
            return new UIPresentationResult(
                new UIPresentationFailure(errorKey, detail));
        }

        public bool Succeeded => !failure.IsFailure;

        public UIPresentationFailure Failure => failure;

        public bool Equals(UIPresentationResult other)
        {
            return failure.Equals(other.failure);
        }

        public override bool Equals(object obj)
        {
            return obj is UIPresentationResult other && Equals(other);
        }

        public override int GetHashCode()
        {
            return failure.GetHashCode();
        }
    }
}
