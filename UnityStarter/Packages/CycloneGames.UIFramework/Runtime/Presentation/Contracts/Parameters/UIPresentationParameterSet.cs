using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    public readonly struct UIPresentationParameterSet
        : IEquatable<UIPresentationParameterSet>
    {
        private readonly UIPresentationParameterEntry[] entries;

        private UIPresentationParameterSet(
            UIPresentationParameterEntry[] sortedEntries)
        {
            entries = sortedEntries;
        }

        public static UIPresentationParameterSet Empty => default;

        public int Count => entries == null ? 0 : entries.Length;

        public bool IsEmpty => entries == null || entries.Length == 0;

        public static UIPresentationParameterSet Create(
            params UIPresentationParameterEntry[] values)
        {
            if (values == null || values.Length == 0)
            {
                return Empty;
            }

            var copy = new UIPresentationParameterEntry[values.Length];
            Array.Copy(values, copy, values.Length);
            Array.Sort(copy, CompareEntries);
            for (int index = 1; index < copy.Length; index++)
            {
                if (copy[index - 1].Key == copy[index].Key)
                {
                    throw new ArgumentException(
                        "Parameter set contains a duplicate key.",
                        nameof(values));
                }
            }

            return new UIPresentationParameterSet(copy);
        }

        public bool ContainsKey(UIPresentationKey key)
        {
            int index = FindIndex(key);
            return index >= 0;
        }

        public bool TryGetValue(
            UIPresentationKey key,
            out UIPresentationParameterValue value)
        {
            int index = FindIndex(key);
            if (index >= 0)
            {
                value = entries[index].Value;
                return true;
            }

            value = default;
            return false;
        }

        public bool TryGetEntry(
            int index,
            out UIPresentationParameterEntry entry)
        {
            if (entries == null || index < 0 || index >= entries.Length)
            {
                entry = default;
                return false;
            }

            entry = entries[index];
            return true;
        }

        public bool TryGetBoolean(UIPresentationKey key, out bool value)
        {
            if (TryGetValue(key, out UIPresentationParameterValue parameter))
            {
                return parameter.TryGetBoolean(out value);
            }

            value = false;
            return false;
        }

        public bool TryGetInt64(UIPresentationKey key, out long value)
        {
            if (TryGetValue(key, out UIPresentationParameterValue parameter))
            {
                return parameter.TryGetInt64(out value);
            }

            value = 0L;
            return false;
        }

        public bool TryGetFloat(UIPresentationKey key, out float value)
        {
            if (TryGetValue(key, out UIPresentationParameterValue parameter))
            {
                return parameter.TryGetFloat(out value);
            }

            value = 0f;
            return false;
        }

        public bool TryGetString(UIPresentationKey key, out string value)
        {
            if (TryGetValue(key, out UIPresentationParameterValue parameter))
            {
                return parameter.TryGetString(out value);
            }

            value = string.Empty;
            return false;
        }

        public bool TryGetObject(
            UIPresentationKey key,
            out UnityEngine.Object value)
        {
            if (TryGetValue(key, out UIPresentationParameterValue parameter))
            {
                return parameter.TryGetObject(out value);
            }

            value = null;
            return false;
        }

        public bool Equals(UIPresentationParameterSet other)
        {
            if (ReferenceEquals(entries, other.entries))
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
                if (!entries[index].Equals(other.entries[index]))
                {
                    return false;
                }
            }

            return true;
        }

        public override bool Equals(object obj)
        {
            return obj is UIPresentationParameterSet other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = 19;
                if (entries != null)
                {
                    for (int index = 0; index < entries.Length; index++)
                    {
                        hash = (hash * 31) ^ entries[index].GetHashCode();
                    }
                }

                return hash;
            }
        }

        public static bool operator ==(
            UIPresentationParameterSet left,
            UIPresentationParameterSet right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(
            UIPresentationParameterSet left,
            UIPresentationParameterSet right)
        {
            return !left.Equals(right);
        }

        private int FindIndex(UIPresentationKey key)
        {
            if (entries == null || !key.IsValid)
            {
                return -1;
            }

            int low = 0;
            int high = entries.Length - 1;
            while (low <= high)
            {
                int middle = low + ((high - low) >> 1);
                int comparison = entries[middle].Key.CompareTo(key);
                if (comparison == 0)
                {
                    return middle;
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

            return -1;
        }

        private static int CompareEntries(
            UIPresentationParameterEntry left,
            UIPresentationParameterEntry right)
        {
            return left.Key.CompareTo(right.Key);
        }
    }
}
