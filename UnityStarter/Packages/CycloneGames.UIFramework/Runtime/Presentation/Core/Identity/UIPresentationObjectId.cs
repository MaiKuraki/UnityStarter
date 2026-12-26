using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    internal static class UIPresentationObjectId
    {
        internal static int Of(UnityEngine.Object target)
        {
            if (target == null)
            {
                return 0;
            }

#if UNITY_6000_6_OR_NEWER
            ulong entityId = EntityId.ToULong(target.GetEntityId());
            ulong folded = entityId ^ (entityId >> 32);
            return unchecked((int)(uint)folded);
#else
            return target.GetInstanceID();
#endif
        }

        internal static ulong TokenValueOf(UnityEngine.Object target)
        {
            if (target == null)
            {
                return 0UL;
            }

#if UNITY_6000_6_OR_NEWER
            ulong value = EntityId.ToULong(target.GetEntityId());
#else
            ulong value = unchecked((ulong)(uint)target.GetInstanceID());
#endif
            return value != 0UL ? value : 1UL;
        }

    }
}
