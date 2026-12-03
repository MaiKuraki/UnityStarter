using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    public static class BuildConfigurationAuthoringIndex
    {
        private const int MaximumGraphDepth = 8;

        // \s matches newlines and would consume the next YAML field name.
        private static readonly Regex MissingScriptPattern =
            new Regex(@"m_Script:[ \t]*\{fileID:[ \t]*0\b", RegexOptions.Compiled);

        private static readonly Regex ClassIdentifierFallbackPattern =
            new Regex(@"m_EditorClassIdentifier:[ \t]*\S+", RegexOptions.Compiled);

        private static readonly Regex ValidScriptPattern =
            new Regex(
                @"m_Script:[ \t]*\{fileID:[ \t]*(?!0\b)\d+,[ \t]*guid:[ \t]*[0-9a-fA-F]{32}",
                RegexOptions.Compiled);

        public static IReadOnlyList<Type> GetConfigurationTypes()
        {
            return TypeCache.GetTypesWithAttribute<BuildConfigurationAuthoringAttribute>()
                .Where(type => !type.IsAbstract
                               && !type.ContainsGenericParameters
                               && typeof(ScriptableObject).IsAssignableFrom(type))
                .OrderBy(type => type.FullName, StringComparer.Ordinal)
                .ToArray();
        }

        public static BuildConfigurationAuthoringAttribute GetContract(Type type)
        {
            if (type == null)
            {
                return null;
            }

            return (BuildConfigurationAuthoringAttribute)Attribute.GetCustomAttribute(
                type,
                typeof(BuildConfigurationAuthoringAttribute),
                inherit: false);
        }

        public static IReadOnlyList<ScriptableObject> FindAllConfigurationAssets()
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var assets = new List<ScriptableObject>();
            foreach (Type type in GetConfigurationTypes())
            {
                foreach (string guid in AssetDatabase.FindAssets("t:" + type.Name))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (string.IsNullOrWhiteSpace(path) || !seen.Add(path))
                    {
                        continue;
                    }

                    if (AssetDatabase.LoadAssetAtPath(path, type) is ScriptableObject asset)
                    {
                        assets.Add(asset);
                    }
                }
            }

            return assets
                .OrderBy(asset => AssetDatabase.GetAssetPath(asset), StringComparer.Ordinal)
                .ToArray();
        }

        public static BuildConfigurationUsage Describe(ScriptableObject asset)
        {
            return DescribeCore(asset, BuildReverseGraph());
        }

        public static IReadOnlyList<BuildConfigurationUsage> DescribeAll()
        {
            IReadOnlyList<ScriptableObject> assets = FindAllConfigurationAssets();
            Dictionary<string, List<BuildConfigurationReference>> graph =
                BuildReverseGraph(assets);
            var result = new List<BuildConfigurationUsage>(assets.Count);
            foreach (ScriptableObject asset in assets)
            {
                result.Add(DescribeCore(asset, graph));
            }

            return result;
        }

        private static BuildConfigurationUsage DescribeCore(
            ScriptableObject asset,
            Dictionary<string, List<BuildConfigurationReference>> graph)
        {
            if (asset == null)
            {
                throw new ArgumentNullException(nameof(asset));
            }

            Type type = asset.GetType();
            BuildConfigurationAuthoringAttribute contract = GetContract(type);
            string assetPath = AssetDatabase.GetAssetPath(asset);

            string title = type.Name;
            string roleLabel = "Configuration asset";
            string purpose = string.Empty;
            string ownerLabel = string.Empty;
            string parameterSource = contract?.ParameterSource ?? string.Empty;
            string wiringHint = contract?.WiringHint ?? string.Empty;
            bool standalone = contract?.AllowStandaloneCreation ?? true;

            if (contract != null)
            {
                roleLabel = DescribeRole(contract.Role);
                purpose = contract.Purpose ?? string.Empty;
                ownerLabel = ResolveOwnerLabel(contract.OwnerStepTypeId);
            }

            ResolveFromCatalog(type, ref title, ref purpose, ref ownerLabel);

            if (string.IsNullOrWhiteSpace(wiringHint))
            {
                wiringHint = DefaultWiringHint(roleLabel, contract?.Role);
            }

            IReadOnlyList<BuildConfigurationReference> direct =
                FindDirectReferences(asset, graph);
            IReadOnlyList<BuildConfigurationReference> profiles =
                FindProfileReferences(asset, graph);

            return new BuildConfigurationUsage(
                title,
                roleLabel,
                purpose,
                ownerLabel,
                parameterSource,
                wiringHint,
                standalone,
                direct,
                profiles,
                string.IsNullOrWhiteSpace(assetPath)
                || HasResolvableScriptReference(assetPath),
                contract?.Role ?? BuildConfigurationRole.Support,
                assetPath,
                type.Name);
        }

        public static IReadOnlyList<BuildConfigurationReference> FindDirectReferences(
            UnityEngine.Object target)
        {
            return FindDirectReferences(target, BuildReverseGraph());
        }

        private static IReadOnlyList<BuildConfigurationReference> FindDirectReferences(
            UnityEngine.Object target,
            Dictionary<string, List<BuildConfigurationReference>> graph)
        {
            string path = target == null
                ? string.Empty
                : AssetDatabase.GetAssetPath(target);
            if (string.IsNullOrWhiteSpace(path))
            {
                return Array.Empty<BuildConfigurationReference>();
            }

            return graph.TryGetValue(path, out List<BuildConfigurationReference> references)
                ? references.OrderBy(reference => reference.Label, StringComparer.Ordinal).ToArray()
                : Array.Empty<BuildConfigurationReference>();
        }

        public static IReadOnlyList<BuildConfigurationReference> FindProfileReferences(
            UnityEngine.Object target)
        {
            return FindProfileReferences(target, BuildReverseGraph());
        }

        private static IReadOnlyList<BuildConfigurationReference> FindProfileReferences(
            UnityEngine.Object target,
            Dictionary<string, List<BuildConfigurationReference>> graph)
        {
            string start = target == null
                ? string.Empty
                : AssetDatabase.GetAssetPath(target);
            if (string.IsNullOrWhiteSpace(start))
            {
                return Array.Empty<BuildConfigurationReference>();
            }

            var visited = new HashSet<string>(StringComparer.Ordinal) { start };
            var queue = new Queue<(string Path, int Depth)>();
            queue.Enqueue((start, 0));

            var profiles = new List<BuildConfigurationReference>();
            while (queue.Count > 0)
            {
                (string current, int depth) = queue.Dequeue();
                if (depth >= MaximumGraphDepth
                    || !graph.TryGetValue(current, out List<BuildConfigurationReference> parents))
                {
                    continue;
                }

                foreach (BuildConfigurationReference parent in parents)
                {
                    if (!visited.Add(parent.ContainerAssetPath))
                    {
                        continue;
                    }

                    if (parent.ContainerRole == BuildConfigurationRole.Profile)
                    {
                        profiles.Add(parent);
                        continue;
                    }

                    queue.Enqueue((parent.ContainerAssetPath, depth + 1));
                }
            }

            return profiles
                .OrderBy(reference => reference.Label, StringComparer.Ordinal)
                .ToArray();
        }

        public static bool HasResolvableScriptReference(string assetPath)
        {
            if (string.IsNullOrWhiteSpace(assetPath))
            {
                return false;
            }

            string fullPath = ResolveProjectPath(assetPath);
            if (!File.Exists(fullPath))
            {
                return false;
            }

            string yaml = File.ReadAllText(fullPath);
            return ValidScriptPattern.IsMatch(yaml)
                   && !MissingScriptPattern.IsMatch(yaml)
                   && !ClassIdentifierFallbackPattern.IsMatch(yaml);
        }

        internal static string ResolveProjectPath(string assetPath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName
                                 ?? Application.dataPath;
            return Path.GetFullPath(Path.Combine(
                projectRoot,
                assetPath.Replace('/', Path.DirectorySeparatorChar)));
        }

        private static Dictionary<string, List<BuildConfigurationReference>> BuildReverseGraph()
        {
            return BuildReverseGraph(FindAllConfigurationAssets());
        }

        private static Dictionary<string, List<BuildConfigurationReference>> BuildReverseGraph(
            IReadOnlyList<ScriptableObject> assets)
        {
            var known = new HashSet<string>(
                assets.Select(asset => AssetDatabase.GetAssetPath(asset)),
                StringComparer.Ordinal);
            var graph = new Dictionary<string, List<BuildConfigurationReference>>(
                StringComparer.Ordinal);

            foreach (ScriptableObject container in assets)
            {
                string containerPath = AssetDatabase.GetAssetPath(container);
                if (string.IsNullOrWhiteSpace(containerPath))
                {
                    continue;
                }

                BuildConfigurationRole role = GetContract(container.GetType())?.Role
                                              ?? BuildConfigurationRole.Support;

                var serialized = new SerializedObject(container);
                try
                {
                    SerializedProperty iterator = serialized.GetIterator();
                    while (iterator.NextVisible(true))
                    {
                        if (iterator.propertyType != SerializedPropertyType.ObjectReference)
                        {
                            continue;
                        }

                        UnityEngine.Object value = iterator.objectReferenceValue;
                        if (value == null || !(value is ScriptableObject))
                        {
                            continue;
                        }

                        string targetPath = AssetDatabase.GetAssetPath(value);
                        if (!known.Contains(targetPath))
                        {
                            continue;
                        }

                        if (!graph.TryGetValue(
                                targetPath,
                                out List<BuildConfigurationReference> edges))
                        {
                            edges = new List<BuildConfigurationReference>();
                            graph.Add(targetPath, edges);
                        }

                        edges.Add(new BuildConfigurationReference(
                            containerPath,
                            PrettifyPropertyPath(iterator.propertyPath),
                            role));
                    }
                }
                finally
                {
                    serialized.Dispose();
                }
            }

            return graph;
        }

        internal static string PrettifyPropertyPath(string propertyPath)
        {
            if (string.IsNullOrWhiteSpace(propertyPath))
            {
                return string.Empty;
            }

            return Regex.Replace(
                propertyPath,
                @"\.Array\.data\[(\d+)\]",
                "[$1]");
        }

        private static void ResolveFromCatalog(
            Type type,
            ref string title,
            ref string purpose,
            ref string ownerLabel)
        {
            try
            {
                // Exact provider identities take precedence over the generic step type.
                foreach (AssetContentProviderDescriptor provider in
                         BuildPipelineRegistry.GetAssetContentProviderDescriptors())
                {
                    if (provider.ConfigurationType == type)
                    {
                        ApplyCatalogEntry(
                            provider.DisplayName,
                            provider.Description,
                            "asset-content provider '" + provider.ProviderId + "'",
                            ref title,
                            ref purpose,
                            ref ownerLabel);
                        return;
                    }
                }

                foreach (HotUpdateProviderDescriptor provider in
                         HotUpdateBuildAdapterRegistry.GetProviderDescriptors())
                {
                    if (provider.ConfigurationType == type)
                    {
                        ApplyCatalogEntry(
                            provider.DisplayName,
                            provider.Description,
                            "hot-update provider '" + provider.ProviderId + "'",
                            ref title,
                            ref purpose,
                            ref ownerLabel);
                        return;
                    }
                }

                foreach (AtlasPipelineProviderDescriptor provider in
                         AtlasPipelineBuildAdapterRegistry.GetProviderDescriptors())
                {
                    if (provider.ConfigurationType == type)
                    {
                        ApplyCatalogEntry(
                            provider.DisplayName,
                            provider.Description,
                            "atlas-pipeline provider '"
                            + provider.ProviderId
                            + "'",
                            ref title,
                            ref purpose,
                            ref ownerLabel);
                        return;
                    }
                }

                foreach (PlayerBuildExtensionDescriptor extension in
                         PlayerBuildExtensionRegistry.GetDescriptors())
                {
                    if (extension.ConfigurationType == type)
                    {
                        ApplyCatalogEntry(
                            extension.DisplayName,
                            extension.Description,
                            "player extension provider '" + extension.ProviderId + "'",
                            ref title,
                            ref purpose,
                            ref ownerLabel);
                        return;
                    }
                }

                foreach (BuildStepDescriptor step in
                         BuildPipelineRegistry.GetBuildStepDescriptors())
                {
                    if (step.ConfigurationType != null
                        && step.ConfigurationType.IsAssignableFrom(type))
                    {
                        ApplyCatalogEntry(
                            step.DisplayName,
                            step.Description,
                            "step '" + step.StepTypeId + "'",
                            ref title,
                            ref purpose,
                            ref ownerLabel);
                        return;
                    }
                }
            }
            catch (Exception)
            {
                // The catalog may be incomplete when a provider assembly is missing.
            }
        }

        private static void ApplyCatalogEntry(
            string displayName,
            string description,
            string owner,
            ref string title,
            ref string purpose,
            ref string ownerLabel)
        {
            if (!string.IsNullOrWhiteSpace(displayName))
            {
                title = displayName;
            }

            if (string.IsNullOrWhiteSpace(purpose)
                && !string.IsNullOrWhiteSpace(description))
            {
                purpose = description;
            }

            if (string.IsNullOrWhiteSpace(ownerLabel))
            {
                ownerLabel = owner;
            }
        }

        private static string ResolveOwnerLabel(string ownerStepTypeId)
        {
            if (string.IsNullOrWhiteSpace(ownerStepTypeId))
            {
                return string.Empty;
            }

            try
            {
                BuildStepDescriptor step = BuildPipelineRegistry.GetBuildStepDescriptors()
                    .FirstOrDefault(descriptor => string.Equals(
                        descriptor.StepTypeId,
                        ownerStepTypeId,
                        StringComparison.OrdinalIgnoreCase));
                return step == null
                    ? "step '" + ownerStepTypeId + "'"
                    : step.DisplayName + " (step '" + step.StepTypeId + "')";
            }
            catch (Exception)
            {
                return "step '" + ownerStepTypeId + "'";
            }
        }

        private static string DescribeRole(BuildConfigurationRole role)
        {
            switch (role)
            {
                case BuildConfigurationRole.Profile:
                    return "Build profile";
                case BuildConfigurationRole.StepConfiguration:
                    return "Build step configuration";
                case BuildConfigurationRole.PlayerExtensionSelection:
                    return "Player extension selection";
                case BuildConfigurationRole.PlayerExtensionMarker:
                    return "Player extension marker";
                case BuildConfigurationRole.Support:
                    return "Supporting configuration";
                default:
                    return "Configuration asset";
            }
        }

        private static string DefaultWiringHint(
            string roleLabel,
            BuildConfigurationRole? role)
        {
            if (role == BuildConfigurationRole.Profile)
            {
                return "Pass this profile to the Inspector or -pipelineProfile in CI.";
            }

            if (role == BuildConfigurationRole.PlayerExtensionSelection)
            {
                return "Attach this asset to a PlayerBuildExtensionSelection, then assign that "
                       + "configuration to the player invocation in a BuildData profile.";
            }

            if (role == BuildConfigurationRole.PlayerExtensionMarker)
            {
                return "Add this marker to a PlayerBuildExtensionSelection, then assign that "
                       + "selection to the player invocation in a BuildData profile.";
            }

            return "Assign this asset to the matching " + roleLabel
                   + " slot in a BuildData profile.";
        }
    }
}
