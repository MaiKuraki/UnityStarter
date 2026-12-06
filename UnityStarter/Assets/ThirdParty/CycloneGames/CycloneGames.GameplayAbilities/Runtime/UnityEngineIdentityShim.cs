// Package-local Unity identity adapter. Unity 6.6 exposes EntityId and sort-free scene queries, while
// 2022 LTS exposes instance IDs. Each assembly copies only the APIs it uses so no cross-package
// assembly reference is introduced. Duplicate internal types collide as CS0436.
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
