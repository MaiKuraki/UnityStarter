using System;
using CycloneGames.AnimationRuntime.Core;

namespace CycloneGames.AnimationRuntime
{
    /// <summary>
    /// Inclusive normalized window inside one animation clip. Endpoints use Q16 storage so replay and platform
    /// comparisons do not depend on decimal formatting or extended-precision floating-point paths.
    /// </summary>
    public readonly struct AnimationClipRange
    {
        private const int MaxQ16 = ushort.MaxValue;

        public const int SizeBytes = sizeof(ushort) * 2;

        private readonly ushort _startQ16;
        private readonly ushort _endQ16;

        public AnimationClipRange(float startNormalized, float endNormalized)
        {
            ushort start = Encode(startNormalized, 0f);
            ushort end = Encode(endNormalized, 1f);
            if (end < start)
            {
                ushort swap = start;
                start = end;
                end = swap;
            }

            if (end == start)
            {
                if (start == 0)
                {
                    end = MaxQ16;
                }
                else if (start == MaxQ16)
                {
                    start = MaxQ16 - 1;
                }
                else
                {
                    end = (ushort)(start + 1);
                }
            }

            _startQ16 = start;
            _endQ16 = end;
        }

        public float StartNormalized => EffectiveStart / (float)MaxQ16;
        public float EndNormalized => EffectiveEnd / (float)MaxQ16;
        public bool IsFull => EffectiveStart == 0 && EffectiveEnd == MaxQ16;
        public uint PackedValue => ((uint)EffectiveStart << 16) | (uint)EffectiveEnd;

        /// <summary>Logical duration after speed, pause and loop folding are applied by the playback clock.</summary>
        public double GetLogicalLength(double clipLength)
        {
            if (!AnimationClockMath.IsFinite(clipLength) || clipLength <= 0d)
            {
                return 0d;
            }

            return clipLength * ((EffectiveEnd - EffectiveStart) / (double)MaxQ16);
        }

        /// <summary>Maps range-relative logical time to source clip time.</summary>
        public double ResolveSourceTime(double localTime, double clipLength, AnimationLoopMode loop)
        {
            if (!AnimationClockMath.IsFinite(clipLength) || clipLength <= 0d)
            {
                return 0d;
            }

            double logicalLength = GetLogicalLength(clipLength);
            if (logicalLength <= 0d)
            {
                return clipLength * (EffectiveStart / (double)MaxQ16);
            }

            double time = AnimationClockMath.IsFinite(localTime) && localTime > 0d ? localTime : 0d;
            double folded;
            switch (loop)
            {
                case AnimationLoopMode.Loop:
                {
                    folded = time % logicalLength;
                    if (folded < 0d)
                    {
                        folded += logicalLength;
                    }

                    break;
                }

                case AnimationLoopMode.PingPong:
                {
                    double span = logicalLength * 2d;
                    double phase = time % span;
                    if (phase < 0d)
                    {
                        phase += span;
                    }

                    folded = phase > logicalLength ? span - phase : phase;
                    break;
                }

                default:
                    folded = time > logicalLength ? logicalLength : time;
                    break;
            }

            return (clipLength * (EffectiveStart / (double)MaxQ16)) + folded;
        }

        /// <summary>Maps source clip time to range-relative progress in [0,1].</summary>
        public float NormalizeSourceTime(double sourceTime, double clipLength)
        {
            double logicalLength = GetLogicalLength(clipLength);
            if (logicalLength <= 0d || !AnimationClockMath.IsFinite(sourceTime))
            {
                return 0f;
            }

            double start = clipLength * (EffectiveStart / (double)MaxQ16);
            double normalized = (sourceTime - start) / logicalLength;
            return normalized <= 0d ? 0f : (normalized >= 1d ? 1f : (float)normalized);
        }

        private int EffectiveStart => _startQ16;

        private int EffectiveEnd
        {
            get
            {
                if (_endQ16 > _startQ16)
                {
                    return _endQ16;
                }

                if (_startQ16 == 0)
                {
                    return MaxQ16;
                }

                return _startQ16 < MaxQ16 ? _startQ16 + 1 : MaxQ16;
            }
        }

        private static ushort Encode(float value, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                value = fallback;
            }
            else if (value < 0f)
            {
                value = 0f;
            }
            else if (value > 1f)
            {
                value = 1f;
            }

            return (ushort)Math.Round(value * MaxQ16, MidpointRounding.AwayFromZero);
        }
    }
}
