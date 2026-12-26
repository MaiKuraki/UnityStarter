using System;

namespace CycloneGames.UIFramework.Presentation
{
    public readonly struct UIPresentationKeySet
        : IEquatable<UIPresentationKeySet>
    {
        private readonly UIPresentationKey[] keys;

        private UIPresentationKeySet(UIPresentationKey[] sortedKeys)
        {
            keys = sortedKeys;
        }

        public static UIPresentationKeySet Empty => default;

        public int Count => keys == null ? 0 : keys.Length;

        public bool IsEmpty => keys == null || keys.Length == 0;

        public UIPresentationKey this[int index]
        {
            get
            {
                if (keys == null || index < 0 || index >= keys.Length)
                {
                    throw new ArgumentOutOfRangeException(nameof(index));
                }

                return keys[index];
            }
        }

        public bool Contains(UIPresentationKey key)
        {
            if (keys == null || !key.IsValid)
            {
                return false;
            }

            int low = 0;
            int high = keys.Length - 1;
            while (low <= high)
            {
                int middle = low + ((high - low) >> 1);
                int comparison = keys[middle].CompareTo(key);
                if (comparison == 0)
                {
                    return true;
                }

                if (comparison < 0)
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle - 1;
                }
            }

            return false;
        }

        public bool ContainsAll(UIPresentationKeySet required)
        {
            if (required.IsEmpty)
            {
                return true;
            }

            if (IsEmpty)
            {
                return false;
            }

            for (int index = 0; index < required.keys.Length; index++)
            {
                if (!Contains(required.keys[index]))
                {
                    return false;
                }
            }

            return true;
        }

        public UIPresentationKeySet Union(UIPresentationKeySet other)
        {
            if (other.IsEmpty)
            {
                return this;
            }

            if (IsEmpty)
            {
                return other;
            }

            var combined = new UIPresentationKey[keys.Length + other.keys.Length];
            int left = 0;
            int right = 0;
            int write = 0;
            while (left < keys.Length && right < other.keys.Length)
            {
                int comparison = keys[left].CompareTo(other.keys[right]);
                if (comparison < 0)
                {
                    combined[write++] = keys[left++];
                }
                else if (comparison > 0)
                {
                    combined[write++] = other.keys[right++];
                }
                else
                {
                    combined[write++] = keys[left++];
                    right++;
                }
            }

            while (left < keys.Length)
            {
                combined[write++] = keys[left++];
            }

            while (right < other.keys.Length)
            {
                combined[write++] = other.keys[right++];
            }

            if (write == combined.Length)
            {
                return new UIPresentationKeySet(combined);
            }

            var trimmed = new UIPresentationKey[write];
            Array.Copy(combined, trimmed, write);
            return new UIPresentationKeySet(trimmed);
        }

        public UIPresentationKeySet MissingFrom(UIPresentationKeySet available)
        {
            if (IsEmpty)
            {
                return Empty;
            }

            if (available.IsEmpty)
            {
                return this;
            }

            if (available.ContainsAll(this))
            {
                return Empty;
            }

            int write = 0;
            var missing = new UIPresentationKey[keys.Length];
            for (int index = 0; index < keys.Length; index++)
            {
                if (!available.Contains(keys[index]))
                {
                    missing[write++] = keys[index];
                }
            }

            if (write == 0)
            {
                return Empty;
            }

            if (write != keys.Length)
            {
                Array.Resize(ref missing, write);
            }

            return new UIPresentationKeySet(missing);
        }

        public static UIPresentationKeySet Create(
            params UIPresentationKey[] values)
        {
            if (values == null || values.Length == 0)
            {
                return Empty;
            }

            var copy = new UIPresentationKey[values.Length];
            for (int index = 0; index < values.Length; index++)
            {
                if (!values[index].IsValid)
                {
                    throw new ArgumentException(
                        "Key set cannot contain an invalid key.",
                        nameof(values));
                }

                copy[index] = values[index];
            }

            Array.Sort(copy);
            return new UIPresentationKeySet(copy);
        }

        public static bool TryParse(
            string[] canonicalKeys,
            out UIPresentationKeySet set,
            out UIPresentationFailure failure)
        {
            set = Empty;
            if (canonicalKeys == null || canonicalKeys.Length == 0)
            {
                failure = UIPresentationFailure.None;
                return true;
            }

            var parsed = new UIPresentationKey[canonicalKeys.Length];
            for (int index = 0; index < canonicalKeys.Length; index++)
            {
                if (!UIPresentationKey.TryCreate(
                        canonicalKeys[index],
                        out parsed[index]))
                {
                    failure = new UIPresentationFailure(
                        UIPresentationErrorKeys.InvalidKey,
                        "Presentation key set entry is not a canonical key.");
                    return false;
                }
            }

            Array.Sort(parsed);
            for (int index = 1; index < parsed.Length; index++)
            {
                if (parsed[index - 1] == parsed[index])
                {
                    failure = new UIPresentationFailure(
                        UIPresentationErrorKeys.InvalidConfiguration,
                        "Presentation key set contains a duplicate key.");
                    return false;
                }
            }

            set = new UIPresentationKeySet(parsed);
            failure = UIPresentationFailure.None;
            return true;
        }

        public UIPresentationKey[] ToArray()
        {
            if (keys == null)
            {
                return Array.Empty<UIPresentationKey>();
            }

            var copy = new UIPresentationKey[keys.Length];
            Array.Copy(keys, copy, keys.Length);
            return copy;
        }

        public bool Equals(UIPresentationKeySet other)
        {
            if (ReferenceEquals(keys, other.keys))
            {
                return true;
            }

            int count = Count;
            if (count != other.Count)
            {
                return false;
            }

            for (int index = 0; index < count; index++)
            {
                if (keys[index] != other.keys[index])
                {
                    return false;
                }
            }

            return true;
        }

        public override bool Equals(object obj)
        {
            return obj is UIPresentationKeySet other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = 17;
                if (keys != null)
                {
                    for (int index = 0; index < keys.Length; index++)
                    {
                        hash = (hash * 31) ^ keys[index].GetHashCode();
                    }
                }

                return hash;
            }
        }

        public static bool operator ==(
            UIPresentationKeySet left,
            UIPresentationKeySet right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(
            UIPresentationKeySet left,
            UIPresentationKeySet right)
        {
            return !left.Equals(right);
        }

        public override string ToString()
        {
            if (IsEmpty)
            {
                return "[]";
            }

            var builder = new System.Text.StringBuilder();
            builder.Append('[');
            for (int index = 0; index < keys.Length; index++)
            {
                if (index > 0)
                {
                    builder.Append(", ");
                }

                builder.Append(keys[index].Value);
            }

            builder.Append(']');
            return builder.ToString();
        }
    }
}
