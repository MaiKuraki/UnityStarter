using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    public readonly struct UIPresentationParameterValue
        : IEquatable<UIPresentationParameterValue>
    {
        private readonly UIPresentationParameterKind kind;
        private readonly long numericValue;
        private readonly string stringValue;
        private readonly Vector4 vectorValue;
        private readonly UnityEngine.Object objectValue;

        private UIPresentationParameterValue(
            UIPresentationParameterKind kind,
            long numericValue,
            string stringValue,
            Vector4 vectorValue,
            UnityEngine.Object objectValue)
        {
            this.kind = kind;
            this.numericValue = numericValue;
            this.stringValue = stringValue;
            this.vectorValue = vectorValue;
            this.objectValue = objectValue;
        }

        public UIPresentationParameterKind Kind => kind;

        public bool IsValid => kind != UIPresentationParameterKind.None;

        public static UIPresentationParameterValue FromBoolean(bool value)
        {
            return new UIPresentationParameterValue(
                UIPresentationParameterKind.Boolean,
                value ? 1L : 0L,
                null,
                default,
                null);
        }

        public static UIPresentationParameterValue FromInt64(long value)
        {
            return new UIPresentationParameterValue(
                UIPresentationParameterKind.Int64,
                value,
                null,
                default,
                null);
        }

        public static UIPresentationParameterValue FromFloat(float value)
        {
            return new UIPresentationParameterValue(
                UIPresentationParameterKind.Float,
                BitConverter.SingleToInt32Bits(value),
                null,
                default,
                null);
        }

        public static UIPresentationParameterValue FromString(string value)
        {
            return new UIPresentationParameterValue(
                UIPresentationParameterKind.String,
                0L,
                value ?? string.Empty,
                default,
                null);
        }

        public static UIPresentationParameterValue FromVector2(Vector2 value)
        {
            return new UIPresentationParameterValue(
                UIPresentationParameterKind.Vector2,
                0L,
                null,
                new Vector4(value.x, value.y, 0f, 0f),
                null);
        }

        public static UIPresentationParameterValue FromVector4(Vector4 value)
        {
            return new UIPresentationParameterValue(
                UIPresentationParameterKind.Vector4,
                0L,
                null,
                value,
                null);
        }

        public static UIPresentationParameterValue FromColor(Color value)
        {
            return new UIPresentationParameterValue(
                UIPresentationParameterKind.Color,
                0L,
                null,
                new Vector4(value.r, value.g, value.b, value.a),
                null);
        }

        public static UIPresentationParameterValue FromObject(
            UnityEngine.Object value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            return new UIPresentationParameterValue(
                UIPresentationParameterKind.Object,
                0L,
                null,
                default,
                value);
        }

        public bool TryGetBoolean(out bool value)
        {
            if (kind == UIPresentationParameterKind.Boolean)
            {
                value = numericValue != 0L;
                return true;
            }

            value = false;
            return false;
        }

        public bool TryGetInt64(out long value)
        {
            if (kind == UIPresentationParameterKind.Int64)
            {
                value = numericValue;
                return true;
            }

            value = 0L;
            return false;
        }

        public bool TryGetFloat(out float value)
        {
            if (kind == UIPresentationParameterKind.Float)
            {
                value = BitConverter.Int32BitsToSingle(
                    unchecked((int)numericValue));
                return true;
            }

            value = 0f;
            return false;
        }

        public bool TryGetString(out string value)
        {
            if (kind == UIPresentationParameterKind.String)
            {
                value = stringValue ?? string.Empty;
                return true;
            }

            value = string.Empty;
            return false;
        }

        public bool TryGetVector2(out Vector2 value)
        {
            if (kind == UIPresentationParameterKind.Vector2)
            {
                value = new Vector2(vectorValue.x, vectorValue.y);
                return true;
            }

            value = default;
            return false;
        }

        public bool TryGetVector4(out Vector4 value)
        {
            if (kind == UIPresentationParameterKind.Vector4)
            {
                value = vectorValue;
                return true;
            }

            value = default;
            return false;
        }

        public bool TryGetColor(out Color value)
        {
            if (kind == UIPresentationParameterKind.Color)
            {
                value = new Color(
                    vectorValue.x,
                    vectorValue.y,
                    vectorValue.z,
                    vectorValue.w);
                return true;
            }

            value = default;
            return false;
        }

        public bool TryGetObject(out UnityEngine.Object value)
        {
            if (kind == UIPresentationParameterKind.Object)
            {
                value = objectValue;
                return true;
            }

            value = null;
            return false;
        }

        public bool Equals(UIPresentationParameterValue other)
        {
            return kind == other.kind
                && numericValue == other.numericValue
                && vectorValue == other.vectorValue
                && ReferenceEquals(objectValue, other.objectValue)
                && string.Equals(
                    stringValue,
                    other.stringValue,
                    StringComparison.Ordinal);
        }

        public override bool Equals(object obj)
        {
            return obj is UIPresentationParameterValue other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = (int)kind;
                hash = (hash * 397) ^ numericValue.GetHashCode();
                hash = (hash * 397) ^ vectorValue.GetHashCode();
                hash = (hash * 397) ^ (stringValue != null
                    ? stringValue.GetHashCode()
                    : 0);
                return hash;
            }
        }

        public static bool operator ==(
            UIPresentationParameterValue left,
            UIPresentationParameterValue right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(
            UIPresentationParameterValue left,
            UIPresentationParameterValue right)
        {
            return !left.Equals(right);
        }
    }
}
