// Keep the Unity identity shim package-local and aligned with the supported Unity API boundaries.
// Runtime packages must not ship scene-wide queries. Assemblies that share InternalsVisibleTo access
// use inline version branches instead of duplicate shim types, which would collide as CS0436.
using UnityEngine;

namespace CycloneGames.UnityObjectIdentity
{
    /// <summary>
    /// Maps a Unity object to a 64-bit identity token for dictionaries, comparisons and contracts that
    /// must stay engine-independent. Tokens are session-scoped: never persist or replicate them.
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
            // Zero-extend: a negative instance id must not sign-extend into 0xFFFF_FFFF_xxxx_xxxx,
            // which would break equality with the uint-truncated form used elsewhere.
            return unchecked((ulong)(uint)target.GetInstanceID());
#endif
        }
    }
}
