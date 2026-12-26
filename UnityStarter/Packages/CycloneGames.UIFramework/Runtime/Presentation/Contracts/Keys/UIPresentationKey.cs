using System;

namespace CycloneGames.UIFramework.Presentation
{
    public readonly struct UIPresentationKey
        : IEquatable<UIPresentationKey>, IComparable<UIPresentationKey>
    {
        private const int MinimumLength = 4;
        private const int MaximumLength = 128;
        private const int MinimumSegments = 4;
        private const int FnvOffsetBasis = unchecked((int)2166136261);
        private const int FnvPrime = 16777619;

        private readonly string value;
        private readonly int hash;

        private UIPresentationKey(string canonicalValue)
        {
            value = canonicalValue;
            hash = ComputeHash(canonicalValue);
        }

        public static UIPresentationKey None => default;

        public bool IsValid => value != null;

        public string Value => value ?? string.Empty;

        public static bool TryCreate(
            string candidate,
            out UIPresentationKey key)
        {
            if (!IsCanonical(candidate))
            {
                key = default;
                return false;
            }

            key = new UIPresentationKey(candidate);
            return true;
        }

        public static UIPresentationKey Create(string canonicalKey)
        {
            if (!IsCanonical(canonicalKey))
            {
                throw new ArgumentException(
                    "Presentation key must follow the canonical lowercase dotted syntax.",
                    nameof(canonicalKey));
            }

            return new UIPresentationKey(canonicalKey);
        }

        public static bool IsCanonical(string candidate)
        {
            if (string.IsNullOrEmpty(candidate))
            {
                return false;
            }

            int length = candidate.Length;
            if (length < MinimumLength || length > MaximumLength)
            {
                return false;
            }

            int segments = 1;
            int index = 0;
            while (index < length)
            {
                char first = candidate[index];
                if (first < 'a' || first > 'z')
                {
                    return false;
                }

                index++;
                bool previousHyphen = false;
                while (index < length && candidate[index] != '.')
                {
                    char current = candidate[index];
                    if (current == '-')
                    {
                        if (previousHyphen)
                        {
                            return false;
                        }

                        previousHyphen = true;
                        index++;
                        continue;
                    }

                    if ((current >= 'a' && current <= 'z')
                        || (current >= '0' && current <= '9'))
                    {
                        previousHyphen = false;
                        index++;
                        continue;
                    }

                    return false;
                }

                if (previousHyphen)
                {
                    return false;
                }

                if (index == length)
                {
                    break;
                }

                index++;
                segments++;
                if (index == length)
                {
                    return false;
                }
            }

            return segments >= MinimumSegments;
        }

        public bool Equals(UIPresentationKey other)
        {
            return string.Equals(value, other.value, StringComparison.Ordinal);
        }

        public override bool Equals(object obj)
        {
            return obj is UIPresentationKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            return hash;
        }

        public int CompareTo(UIPresentationKey other)
        {
            return string.CompareOrdinal(Value, other.Value);
        }

        public static bool operator ==(
            UIPresentationKey left,
            UIPresentationKey right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(
            UIPresentationKey left,
            UIPresentationKey right)
        {
            return !left.Equals(right);
        }

        public override string ToString()
        {
            return Value;
        }

        private static int ComputeHash(string canonicalValue)
        {
            int hash = FnvOffsetBasis;
            for (int index = 0; index < canonicalValue.Length; index++)
            {
                hash = unchecked((hash ^ canonicalValue[index]) * FnvPrime);
            }

            return hash;
        }
    }
}
