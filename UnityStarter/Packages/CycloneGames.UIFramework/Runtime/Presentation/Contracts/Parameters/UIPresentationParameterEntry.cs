using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    public readonly struct UIPresentationParameterEntry
        : IEquatable<UIPresentationParameterEntry>
    {
        public UIPresentationParameterEntry(
            UIPresentationKey key,
            UIPresentationParameterValue value)
        {
            if (!key.IsValid)
            {
                throw new ArgumentException(
                    "Parameter key is required.",
                    nameof(key));
            }

            if (!value.IsValid)
            {
                throw new ArgumentException(
                    "Parameter value is required.",
                    nameof(value));
            }

            Key = key;
            Value = value;
        }

        public UIPresentationKey Key { get; }

        public UIPresentationParameterValue Value { get; }

        public bool Equals(UIPresentationParameterEntry other)
        {
            return Key == other.Key && Value.Equals(other.Value);
        }

        public override bool Equals(object obj)
        {
            return obj is UIPresentationParameterEntry other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (Key.GetHashCode() * 397) ^ Value.GetHashCode();
            }
        }
    }
}
