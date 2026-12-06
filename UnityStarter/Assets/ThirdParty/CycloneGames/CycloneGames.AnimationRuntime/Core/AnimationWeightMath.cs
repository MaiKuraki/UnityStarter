namespace CycloneGames.AnimationRuntime.Core
{
    /// <summary>Allocation-free normalization shared by every public animation weight boundary.</summary>
    public static class AnimationWeightMath
    {
        /// <summary>
        /// Maps NaN to 0, clamps infinities to the nearest bound and clamps finite values to [0,1].
        /// Zero remains a valid weight and is never treated as an unset sentinel.
        /// </summary>
        public static float SanitizeWeight01(float value)
        {
            if (float.IsNaN(value) || value <= 0f)
            {
                return 0f;
            }

            return value >= 1f ? 1f : value;
        }
    }
}
