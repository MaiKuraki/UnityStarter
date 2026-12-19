using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// Shared project-neutral source that stores explicit asmdef asset
    /// references for output groups that do not need a custom source.
    /// </summary>
    [CreateAssetMenu(
        menuName = "CycloneGames/Build/Hot Update/Assembly Definition Source",
        fileName = "HotUpdateAssemblyDefinitionSource")]
    public sealed class HotUpdateAssemblyDefinitionSource :
        HotUpdateAssemblySource
    {
        internal const string AssemblyDefinitionsPropertyName =
            nameof(assemblyDefinitions);

        [Tooltip(
            "Assembly definition assets compiled into the referencing output group. "
            + "Assets/ and Packages/ asmdefs are both supported.")]
        [SerializeField] private List<AssemblyDefinitionAsset> assemblyDefinitions =
            new List<AssemblyDefinitionAsset>();

        public IReadOnlyList<AssemblyDefinitionAsset> AssemblyDefinitions =>
            assemblyDefinitions ?? (IReadOnlyList<AssemblyDefinitionAsset>)
                Array.Empty<AssemblyDefinitionAsset>();

        public override IReadOnlyList<string> GetAssemblyDefinitionPaths(
            string deploymentGroupId)
        {
            var paths = new List<string>();
            if (assemblyDefinitions == null)
            {
                return paths;
            }

            for (int index = 0; index < assemblyDefinitions.Count; index++)
            {
                AssemblyDefinitionAsset definition = assemblyDefinitions[index];
                if (definition == null)
                {
                    throw new InvalidOperationException(
                        $"Hot-update assembly definition source '{name}' contains " +
                        $"a null entry at index {index}.");
                }

                string assetPath = AssetDatabase.GetAssetPath(definition);
                if (string.IsNullOrWhiteSpace(assetPath))
                {
                    throw new InvalidOperationException(
                        $"Hot-update assembly definition source '{name}' contains " +
                        $"a non-persistent assembly definition at index {index}.");
                }

                paths.Add(assetPath.Replace('\\', '/'));
            }

            return paths;
        }
    }
}
