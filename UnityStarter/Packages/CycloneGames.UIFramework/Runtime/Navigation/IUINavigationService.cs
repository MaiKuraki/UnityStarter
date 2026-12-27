using System.Collections.Generic;

namespace CycloneGames.UIFramework.Runtime
{
    public interface IUINavigationService
    {
        // Last surviving node in registration order, not the visually topmost (UILayer/Priority)
        // or UGUI-focused window; SetVisible does not change it. Resolve Back via opener/host rules.
        string CurrentWindow { get; }

        bool CanNavigateBack { get; }

        bool Register(string windowId, string openerId = null, object context = null);

        bool Unregister(
            string windowId,
            ChildClosePolicy policy,
            List<string> affectedWindowIds);

        void Clear();

        string GetOpener(string windowId);

        object GetContext(string windowId);

        string ResolveBackTarget(string windowId);

        int CopyAncestors(string windowId, List<string> destination);

        int CopyChildren(string windowId, List<string> destination);

        int CopyHistory(List<UINavigationEntry> destination);
    }
}
