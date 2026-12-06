using System;
using CycloneGames.AnimationRuntime.Core;
using UnityEngine;

namespace CycloneGames.AnimationRuntime
{
    /// <summary>How one active playback participates in binding-level root-motion filtering.</summary>
    public enum AnimationRootMotionMode : byte
    {
        /// <summary>Do not override binding-level behavior.</summary>
        External = 0,

        /// <summary>Remove the specified channels from the resolved runtime contribution.</summary>
        Suppress = 1,

        /// <summary>Contribute the specified channels with position and rotation scale.</summary>
        Provide = 2
    }

    /// <summary>
    /// Immutable root-motion contribution authored on a layer or playback request. External policies are ignored;
    /// Suppress removes axes; Provide adds axes. Normalized range is inclusive.
    /// </summary>
    [Serializable]
    public struct AnimationRootMotionPolicy
    {
        [SerializeField] private AnimationRootMotionMode _mode;
        [SerializeField] private RootMotionAxis _axes;
        [SerializeField, Min(0f)] private float _positionScale;
        [SerializeField, Range(0f, 1f)] private float _rotationScale;
        [SerializeField, Range(0f, 1f)] private float _startNormalized;
        [SerializeField, Range(0f, 1f)] private float _endNormalized;

        public AnimationRootMotionPolicy(
            AnimationRootMotionMode mode,
            RootMotionAxis axes,
            float positionScale = 1f,
            float rotationScale = 1f,
            float startNormalized = 0f,
            float endNormalized = 1f)
        {
            _mode = mode == AnimationRootMotionMode.Suppress || mode == AnimationRootMotionMode.Provide
                ? mode
                : AnimationRootMotionMode.External;
            _axes = axes & RootMotionAxis.All;
            _positionScale = SanitizePositionScale(positionScale);
            _rotationScale = SanitizeRotationScale(rotationScale);
            _startNormalized = SanitizeNormalized(startNormalized, 0f);
            float end = SanitizeNormalized(endNormalized, 1f);
            _endNormalized = end < _startNormalized ? _startNormalized : end;
        }

        public AnimationRootMotionMode Mode => _mode;
        public RootMotionAxis Axes => _axes;
        public float PositionScale => _positionScale;
        public float RotationScale => _rotationScale;
        public float StartNormalized => _startNormalized;
        public float EndNormalized => _endNormalized;
        public bool IsExternal => _mode == AnimationRootMotionMode.External;

        public bool ContainsNormalized(float normalizedTime)
        {
            return _mode != AnimationRootMotionMode.External
                && AnimationClockMath.IsFinite(normalizedTime)
                && normalizedTime >= _startNormalized
                && normalizedTime <= _endNormalized;
        }

        internal AnimationRootMotionPolicy Sanitized()
        {
            return new AnimationRootMotionPolicy(
                _mode,
                _axes,
                _positionScale,
                _rotationScale,
                _startNormalized,
                _endNormalized);
        }

        private static float SanitizePositionScale(float value)
        {
            return float.IsNaN(value) || float.IsInfinity(value) || value < 0f ? 0f : value;
        }

        private static float SanitizeRotationScale(float value)
        {
            if (float.IsNaN(value) || float.IsNegativeInfinity(value))
            {
                return 0f;
            }

            if (float.IsPositiveInfinity(value))
            {
                return 1f;
            }

            return value < 0f ? 0f : (value > 1f ? 1f : value);
        }

        private static float SanitizeNormalized(float value, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value < 0f || value > 1f)
            {
                return fallback;
            }

            return value;
        }
    }

    /// <summary>Compact binding-level result of all active root-motion policies.</summary>
    public readonly struct AnimationRootMotionFilter
    {
        private readonly bool _hasOverride;
        private readonly RootMotionAxis _axes;
        private readonly float _positionScale;
        private readonly float _rotationScale;

        public AnimationRootMotionFilter(
            bool hasOverride,
            RootMotionAxis axes,
            float positionScale,
            float rotationScale)
        {
            _hasOverride = hasOverride;
            _axes = hasOverride ? axes & RootMotionAxis.All : RootMotionAxis.None;
            _positionScale = hasOverride && AnimationClockMath.IsFinite(positionScale) && positionScale > 0f
                ? positionScale
                : 0f;
            _rotationScale = hasOverride && AnimationClockMath.IsFinite(rotationScale)
                ? (rotationScale < 0f ? 0f : (rotationScale > 1f ? 1f : rotationScale))
                : 0f;
        }

        public bool HasOverride => _hasOverride;
        public RootMotionAxis Axes => _axes;
        public float PositionScale => _positionScale;
        public float RotationScale => _rotationScale;

        public Vector3 ApplyPosition(Vector3 delta)
        {
            if (!_hasOverride)
            {
                return delta;
            }

            if ((_axes & RootMotionAxis.X) == 0) delta.x = 0f;
            if ((_axes & RootMotionAxis.Y) == 0) delta.y = 0f;
            if ((_axes & RootMotionAxis.Z) == 0) delta.z = 0f;
            return delta * _positionScale;
        }

        public Quaternion ApplyRotation(Quaternion deltaRotation)
        {
            if (!_hasOverride)
            {
                return deltaRotation;
            }

            if ((_axes & RootMotionAxis.Rotation) == 0 || _rotationScale <= 0f)
            {
                return Quaternion.identity;
            }

            return _rotationScale >= 1f
                ? deltaRotation
                : Quaternion.Slerp(Quaternion.identity, deltaRotation, _rotationScale);
        }
    }
}
