using UnityEngine;

namespace CycloneGames.UIFramework.Runtime
{
    public static class UIWindowTransitionUtility
    {
        public static CanvasGroup GetOrAddCanvasGroup(UIWindow window)
        {
            if (window == null)
            {
                return null;
            }

            CanvasGroup group = window.GetComponent<CanvasGroup>();
            return group != null ? group : window.gameObject.AddComponent<CanvasGroup>();
        }
    }
}
