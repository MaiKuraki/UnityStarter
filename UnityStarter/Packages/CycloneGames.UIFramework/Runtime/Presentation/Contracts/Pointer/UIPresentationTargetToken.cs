using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    public readonly struct UIPresentationTargetToken
        : IEquatable<UIPresentationTargetToken>
    {
        private readonly ulong value;

        public UIPresentationTargetToken(ulong value)
        {
            this.value = value;
        }

        public static UIPresentationTargetToken None => default;

        public ulong Value => value;

        public bool IsValid => value != 0UL;

        public bool Equals(UIPresentationTargetToken other)
        {
            return value == other.value;
        }

        public override bool Equals(object obj)
        {
            return obj is UIPresentationTargetToken other && Equals(other);
        }

        public override int GetHashCode()
        {
            return value.GetHashCode();
        }

        public static bool operator ==(
            UIPresentationTargetToken left,
            UIPresentationTargetToken right)
        {
            return left.value == right.value;
        }

        public static bool operator !=(
            UIPresentationTargetToken left,
            UIPresentationTargetToken right)
        {
            return left.value != right.value;
        }

        public override string ToString()
        {
            return IsValid ? "0x" + value.ToString("X16") : "None";
        }
    }
}
