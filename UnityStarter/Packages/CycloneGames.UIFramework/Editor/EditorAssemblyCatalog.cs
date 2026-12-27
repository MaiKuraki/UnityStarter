namespace CycloneGames.UIFramework.Editor
{
    internal static class EditorAssemblyCatalog
    {
        internal static System.Collections.Generic.IReadOnlyList<System.Reflection.Assembly> GetLoadedAssemblies()
        {
#if UNITY_6000_7_OR_NEWER
            return UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies();
#else
            return System.AppDomain.CurrentDomain.GetAssemblies();
#endif
        }
    }
}
