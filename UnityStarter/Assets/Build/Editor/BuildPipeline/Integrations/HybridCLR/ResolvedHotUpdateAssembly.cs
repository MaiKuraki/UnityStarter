using System;
using System.Collections.Generic;
using UnityEditorInternal;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// Validated hot-update assembly resolved from a persistent asmdef asset.
    /// </summary>
    public sealed class ResolvedHotUpdateAssembly
    {
        internal ResolvedHotUpdateAssembly(
            string name,
            string assetPath,
            AssemblyDefinitionAsset definition,
            IReadOnlyList<string> references,
            bool isEditorOnly,
            bool isTestAssembly)
        {
            Name = name;
            AssetPath = assetPath;
            Definition = definition;
            References = references ??
                (IReadOnlyList<string>)Array.Empty<string>();
            IsEditorOnly = isEditorOnly;
            IsTestAssembly = isTestAssembly;
        }

        public string Name { get; }
        public string AssetPath { get; }
        public AssemblyDefinitionAsset Definition { get; }
        public IReadOnlyList<string> References { get; }
        public bool IsEditorOnly { get; }
        public bool IsTestAssembly { get; }

        public bool IsPackageAssembly =>
            AssetPath != null
            && AssetPath.StartsWith("Packages/", StringComparison.Ordinal);
    }
}
