// Keep the Unity version branch at this seam instead of spreading symbols through Build editor code.
using UnityEngine;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// Maps Unity objects to session-scoped identities without truncating Unity 6.6+ entity ids.
    /// Never persist or replicate these values.
    /// </summary>
    internal static class UnityObjectId
    {
        internal const ulong None = 0UL;

        internal static ulong Of(Object target)
        {
            if (target == null)
            {
                return None;
            }

#if UNITY_6000_6_OR_NEWER
            return EntityId.ToULong(target.GetEntityId());
#else
            // Zero-extend the signed legacy id so hashing and conversions stay deterministic.
            return unchecked((ulong)(uint)target.GetInstanceID());
#endif
        }

        /// <summary>
        /// Produces a deterministic 32-bit session hash without discarding the high EntityId word.
        /// </summary>
        internal static int Hash(Object target)
        {
            ulong id = Of(target);
            return unchecked((int)(id ^ (id >> 32)));
        }
    }
}
