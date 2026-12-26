using System;

namespace CycloneGames.UIFramework.Presentation
{
    public readonly struct UIPresentationFailure
        : IEquatable<UIPresentationFailure>
    {
        private readonly UIPresentationKey errorKey;
        private readonly string detail;
        private readonly UIPresentationParameterSet context;

        public UIPresentationFailure(
            UIPresentationKey errorKey,
            string detail)
            : this(errorKey, detail, UIPresentationParameterSet.Empty)
        {
        }

        public UIPresentationFailure(
            UIPresentationKey errorKey,
            string detail,
            UIPresentationParameterSet context)
        {
            if (!errorKey.IsValid)
            {
                throw new ArgumentException(
                    "Failure requires a valid error key.",
                    nameof(errorKey));
            }

            this.errorKey = errorKey;
            this.detail = detail ?? string.Empty;
            this.context = context;
        }

        public static UIPresentationFailure None => default;

        public UIPresentationKey ErrorKey => errorKey;

        public string Detail => detail ?? string.Empty;

        public UIPresentationParameterSet Context => context;

        public bool IsFailure => errorKey.IsValid;

        public UIPresentationFailure WithContext(
            UIPresentationParameterSet value)
        {
            if (!IsFailure)
            {
                return this;
            }

            return new UIPresentationFailure(errorKey, detail, value);
        }

        public bool Equals(UIPresentationFailure other)
        {
            return errorKey == other.errorKey
                && string.Equals(Detail, other.Detail, StringComparison.Ordinal)
                && context.Equals(other.context);
        }

        public override bool Equals(object obj)
        {
            return obj is UIPresentationFailure other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = errorKey.GetHashCode();
                hash = (hash * 397) ^ Detail.GetHashCode();
                hash = (hash * 397) ^ context.GetHashCode();
                return hash;
            }
        }

        public override string ToString()
        {
            return IsFailure ? errorKey.Value + ": " + Detail : "None";
        }
    }
}
