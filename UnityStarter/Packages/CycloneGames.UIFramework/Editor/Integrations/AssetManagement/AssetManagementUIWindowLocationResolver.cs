using CycloneGames.AssetManagement.Editor;
using CycloneGames.UIFramework.Editor;

namespace CycloneGames.UIFramework.Editor.Integrations
{
    public sealed class AssetManagementUIWindowLocationResolver : IUIWindowLocationResolver
    {
        public string ResolveLocation(string assetGuid, string assetPath)
        {
            return AssetRefLocationResolverRegistry.Resolve(assetGuid, assetPath);
        }
    }
}
