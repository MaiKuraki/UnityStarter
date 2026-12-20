using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// Resolves hot-update assembly sources into validated dependency graphs.
    /// Member and external references are parsed from asmdef JSON; paths may
    /// live below Assets/ or Packages/.
    /// </summary>
    public static class HotUpdateAssemblyResolver
    {
        private const string AssetsRootPrefix = "Assets/";
        private const string PackagesRootPrefix = "Packages/";
        private const string AssemblyDefinitionExtension = ".asmdef";
        private const string GuidReferencePrefix = "GUID:";

        public static HotUpdateAssemblyGraph Resolve(
            HotUpdateAssemblySource source,
            string deploymentGroupId)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            string sourcePath = AssetDatabase.GetAssetPath(source);
            string sourceLabel = string.IsNullOrWhiteSpace(sourcePath)
                ? source.name
                : sourcePath.Replace('\\', '/');
            string groupLabel = string.IsNullOrWhiteSpace(deploymentGroupId)
                ? "<empty>"
                : deploymentGroupId;

            IReadOnlyList<string> paths;
            try
            {
                paths = source.GetAssemblyDefinitionPaths(deploymentGroupId);
            }
            catch (Exception exception) when (!(exception is OutOfMemoryException))
            {
                throw new InvalidOperationException(
                    $"Hot-update assembly source '{sourceLabel}' failed for " +
                    $"output group '{groupLabel}': {exception.Message}",
                    exception);
            }

            if (paths == null || paths.Count == 0)
            {
                throw new InvalidOperationException(
                    $"Hot-update assembly source '{sourceLabel}' declares no " +
                    $"assembly definitions for output group '{groupLabel}'.");
            }

            return ResolvePaths(
                paths,
                $"output group '{groupLabel}' from source '{sourceLabel}'");
        }

        public static HotUpdateAssemblyGraph ResolvePaths(
            IReadOnlyList<string> assetPaths)
        {
            if (assetPaths == null)
            {
                throw new ArgumentNullException(nameof(assetPaths));
            }

            return ResolvePaths(assetPaths, "assembly definition list");
        }

        public static ResolvedHotUpdateAssembly ResolveAssetPath(
            string assetPath)
        {
            string normalized = NormalizeAssetDefinitionPath(assetPath);
            return ResolveNormalizedPath(normalized);
        }

        public static string NormalizeAssetDefinitionPath(string assetPath)
        {
            if (string.IsNullOrWhiteSpace(assetPath))
            {
                throw new ArgumentException(
                    "A hot-update assembly definition asset path is required.",
                    nameof(assetPath));
            }

            string normalized = assetPath.Replace('\\', '/');
            if (!normalized.StartsWith(AssetsRootPrefix, StringComparison.Ordinal)
                && !normalized.StartsWith(PackagesRootPrefix, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Hot-update assembly definition must be below Assets/ or " +
                    $"Packages/: '{assetPath}'.");
            }

            if (!normalized.EndsWith(
                    AssemblyDefinitionExtension,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "Hot-update assembly definition must use the .asmdef " +
                    $"extension: '{assetPath}'.");
            }

            BuildPathPolicy.ValidatePortableProjectRelativePath(
                normalized,
                "Hot-update assembly definition path");
            return normalized;
        }

        private static HotUpdateAssemblyGraph ResolvePaths(
            IReadOnlyList<string> assetPaths,
            string label)
        {
            var errors = new List<string>();
            var assemblies = new List<ResolvedHotUpdateAssembly>();
            var seenPaths = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < assetPaths.Count; index++)
            {
                string normalized;
                try
                {
                    normalized = NormalizeAssetDefinitionPath(
                        assetPaths[index]);
                }
                catch (Exception exception) when (
                    !(exception is OutOfMemoryException))
                {
                    errors.Add($"entry {index}: {exception.Message}");
                    continue;
                }

                if (!seenPaths.Add(normalized))
                {
                    errors.Add(
                        $"assembly definition '{normalized}' is listed more than once.");
                    continue;
                }

                try
                {
                    assemblies.Add(ResolveNormalizedPath(normalized));
                }
                catch (Exception exception) when (
                    !(exception is OutOfMemoryException))
                {
                    errors.Add(exception.Message);
                }
            }

            HotUpdateAssemblyGraph graph = null;
            if (errors.Count == 0)
            {
                Dictionary<string, string> index = BuildAsmdefNameIndex();
                var externalCache = new Dictionary<string, ResolvedHotUpdateAssembly>(
                    StringComparer.Ordinal);
                graph = BuildGraph(
                    assemblies,
                    name => ResolveExternalAssembly(
                        name,
                        index,
                        externalCache),
                    errors);
            }

            if (errors.Count > 0)
            {
                throw new InvalidOperationException(
                    $"Hot-update assembly graph is invalid for {label}:" +
                    Environment.NewLine + "- " +
                    string.Join(Environment.NewLine + "- ", errors));
            }

            return graph;
        }

        private static ResolvedHotUpdateAssembly ResolveNormalizedPath(
            string normalizedPath)
        {
            AssemblyDefinitionAsset definition =
                AssetDatabase.LoadAssetAtPath<AssemblyDefinitionAsset>(
                    normalizedPath);
            if (definition == null)
            {
                throw new InvalidOperationException(
                    "Hot-update assembly definition was not found as an " +
                    $"assembly definition asset: '{normalizedPath}'.");
            }

            if (!ReferenceEquals(
                    AssetDatabase.LoadMainAssetAtPath(normalizedPath),
                    definition))
            {
                throw new InvalidOperationException(
                    "Hot-update assembly definition is not a persistent main " +
                    $"asset: '{normalizedPath}'.");
            }

            AsmdefData data = ParseAsmdef(normalizedPath, definition);
            string name = data.name;
            if (string.IsNullOrWhiteSpace(name)
                || !string.Equals(name, name.Trim(), StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Assembly definition name is missing or contains " +
                    $"surrounding whitespace: '{normalizedPath}'.");
            }

            var references = new List<string>();
            var seenReferences = new HashSet<string>(StringComparer.Ordinal);
            string[] rawReferences = data.references
                ?? Array.Empty<string>();
            for (int index = 0; index < rawReferences.Length; index++)
            {
                string reference = ResolveReference(
                    rawReferences[index],
                    normalizedPath);
                if (string.IsNullOrEmpty(reference))
                {
                    continue;
                }

                if (seenReferences.Add(reference))
                {
                    references.Add(reference);
                }
            }

            return new ResolvedHotUpdateAssembly(
                name,
                normalizedPath,
                definition,
                references,
                DetermineEditorOnly(data),
                DetermineTestAssembly(data));
        }

        private static string ResolveReference(
            string rawReference,
            string ownerPath)
        {
            if (string.IsNullOrWhiteSpace(rawReference)
                || !string.Equals(
                    rawReference,
                    rawReference.Trim(),
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Assembly definition '{ownerPath}' contains an empty or " +
                    "untrimmed reference.");
            }

            if (!rawReference.StartsWith(
                    GuidReferencePrefix,
                    StringComparison.Ordinal))
            {
                return rawReference;
            }

            string guid = rawReference.Substring(GuidReferencePrefix.Length);
            if (string.IsNullOrWhiteSpace(guid))
            {
                throw new InvalidOperationException(
                    $"Assembly definition '{ownerPath}' contains an empty GUID " +
                    "reference.");
            }

            string referencedPath = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrWhiteSpace(referencedPath))
            {
                // Installed packages can reference assemblies from packages absent
                // from this project; Unity ignores those GUIDs, so package asmdefs
                // skip them while project asmdefs remain fail-closed.
                if (ownerPath.StartsWith(
                        PackagesRootPrefix,
                        StringComparison.Ordinal))
                {
                    return null;
                }

                throw new InvalidOperationException(
                    $"Assembly definition '{ownerPath}' references missing " +
                    $"assembly definition GUID '{guid}'.");
            }

            string normalized;
            try
            {
                normalized = NormalizeAssetDefinitionPath(referencedPath);
            }
            catch (Exception exception) when (
                !(exception is OutOfMemoryException))
            {
                throw new InvalidOperationException(
                    $"Assembly definition '{ownerPath}' references GUID " +
                    $"'{guid}', which is not an .asmdef asset below Assets/ or " +
                    $"Packages/: '{referencedPath}'.",
                    exception);
            }

            AssemblyDefinitionAsset referencedDefinition =
                AssetDatabase.LoadAssetAtPath<AssemblyDefinitionAsset>(
                    normalized);
            if (referencedDefinition == null
                || !ReferenceEquals(
                    AssetDatabase.LoadMainAssetAtPath(normalized),
                    referencedDefinition))
            {
                throw new InvalidOperationException(
                    $"Assembly definition '{ownerPath}' references GUID " +
                    $"'{guid}', which is not a persistent .asmdef main asset: " +
                    $"'{normalized}'.");
            }

            AsmdefData referencedData = ParseAsmdef(
                normalized,
                referencedDefinition);
            string referencedName = referencedData.name;
            if (string.IsNullOrWhiteSpace(referencedName)
                || !string.Equals(
                    referencedName,
                    referencedName.Trim(),
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Referenced assembly definition has a missing or invalid " +
                    $"name: '{normalized}'.");
            }

            return referencedName;
        }

        private static AsmdefData ParseAsmdef(
            string normalizedPath,
            AssemblyDefinitionAsset definition)
        {
            string text = definition.text;
            if (string.IsNullOrWhiteSpace(text))
            {
                throw new InvalidOperationException(
                    $"Assembly definition JSON is empty: '{normalizedPath}'.");
            }

            AsmdefData data;
            try
            {
                data = JsonUtility.FromJson<AsmdefData>(text);
            }
            catch (Exception exception) when (
                !(exception is OutOfMemoryException))
            {
                throw new InvalidOperationException(
                    $"Failed to parse assembly definition '{normalizedPath}': " +
                    exception.Message,
                    exception);
            }

            if (data == null)
            {
                throw new InvalidOperationException(
                    $"Failed to parse assembly definition '{normalizedPath}'.");
            }

            return data;
        }

        private static bool DetermineEditorOnly(AsmdefData data)
        {
            string[] includePlatforms = data.includePlatforms;
            if (includePlatforms == null || includePlatforms.Length == 0)
            {
                return false;
            }

            for (int index = 0; index < includePlatforms.Length; index++)
            {
                if (!string.Equals(
                        includePlatforms[index]?.Trim(),
                        "Editor",
                        StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool DetermineTestAssembly(AsmdefData data)
        {
            if (ContainsValue(
                    data.optionalUnityReferences,
                    "TestAssemblies",
                    StringComparison.Ordinal)
                || ContainsValue(
                    data.defineConstraints,
                    "UNITY_INCLUDE_TESTS",
                    StringComparison.Ordinal)
                || ContainsValue(
                    data.precompiledReferences,
                    "nunit.framework.dll",
                    StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return false;
        }

        private static bool ContainsValue(
            string[] values,
            string expected,
            StringComparison comparison)
        {
            if (values == null)
            {
                return false;
            }

            for (int index = 0; index < values.Length; index++)
            {
                if (string.Equals(
                        values[index]?.Trim(),
                        expected,
                        comparison))
                {
                    return true;
                }
            }

            return false;
        }

        private static Dictionary<string, string> BuildAsmdefNameIndex()
        {
            var index = new Dictionary<string, string>(StringComparer.Ordinal);
            string[] guids = AssetDatabase.FindAssets(
                "t:AssemblyDefinitionAsset",
                new[] { "Assets", "Packages" });
            for (int guidIndex = 0; guidIndex < guids.Length; guidIndex++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[guidIndex]);
                if (string.IsNullOrWhiteSpace(path))
                {
                    continue;
                }

                string normalized;
                try
                {
                    normalized = NormalizeAssetDefinitionPath(path);
                }
                catch (Exception exception) when (
                    !(exception is OutOfMemoryException))
                {
                    continue;
                }

                AssemblyDefinitionAsset definition =
                    AssetDatabase.LoadAssetAtPath<AssemblyDefinitionAsset>(
                        normalized);
                if (definition == null
                    || !ReferenceEquals(
                        AssetDatabase.LoadMainAssetAtPath(normalized),
                        definition))
                {
                    continue;
                }

                AsmdefData data;
                try
                {
                    data = ParseAsmdef(normalized, definition);
                }
                catch (Exception exception) when (
                    !(exception is OutOfMemoryException))
                {
                    continue;
                }

                string name = data.name;
                if (string.IsNullOrWhiteSpace(name)
                    || !string.Equals(
                        name,
                        name.Trim(),
                        StringComparison.Ordinal)
                    || index.ContainsKey(name))
                {
                    continue;
                }

                index.Add(name, normalized);
            }

            return index;
        }

        private static ResolvedHotUpdateAssembly ResolveExternalAssembly(
            string assemblyName,
            IReadOnlyDictionary<string, string> index,
            IDictionary<string, ResolvedHotUpdateAssembly> cache)
        {
            if (cache.TryGetValue(assemblyName, out ResolvedHotUpdateAssembly cached))
            {
                return cached;
            }

            if (!index.TryGetValue(assemblyName, out string path))
            {
                cache.Add(assemblyName, null);
                return null;
            }

            ResolvedHotUpdateAssembly resolved = ResolveNormalizedPath(path);
            cache.Add(assemblyName, resolved);
            return resolved;
        }

        internal static HotUpdateAssemblyGraph BuildGraph(
            IReadOnlyList<ResolvedHotUpdateAssembly> assemblies,
            Func<string, ResolvedHotUpdateAssembly> resolveExternalAssembly,
            ICollection<string> errors)
        {
            if (assemblies == null)
            {
                throw new ArgumentNullException(nameof(assemblies));
            }

            if (errors == null)
            {
                throw new ArgumentNullException(nameof(errors));
            }

            if (assemblies.Count == 0)
            {
                errors.Add(
                    "At least one hot-update assembly definition is required.");
                return null;
            }

            var byName = new Dictionary<string, ResolvedHotUpdateAssembly>(
                StringComparer.Ordinal);
            var byPath = new Dictionary<string, ResolvedHotUpdateAssembly>(
                StringComparer.Ordinal);
            var members = new List<ResolvedHotUpdateAssembly>(assemblies.Count);
            for (int index = 0; index < assemblies.Count; index++)
            {
                ResolvedHotUpdateAssembly assembly = assemblies[index];
                if (assembly == null)
                {
                    errors.Add("Hot-update assembly list contains a null entry.");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(assembly.Name))
                {
                    errors.Add(
                        "Hot-update assembly definition has an empty assembly " +
                        $"name: '{assembly.AssetPath}'.");
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(assembly.AssetPath)
                    && !byPath.TryAdd(assembly.AssetPath, assembly))
                {
                    errors.Add(
                        "Assembly definition path is listed more than once: " +
                        $"'{assembly.AssetPath}'.");
                    continue;
                }

                if (!byName.TryAdd(assembly.Name, assembly))
                {
                    errors.Add(
                        $"Assembly name '{assembly.Name}' is declared by more " +
                        "than one assembly definition: " +
                        $"'{byName[assembly.Name].AssetPath}' and " +
                        $"'{assembly.AssetPath}'.");
                    continue;
                }

                if (assembly.IsEditorOnly)
                {
                    errors.Add(
                        $"Hot-update assembly '{assembly.Name}' " +
                        $"('{assembly.AssetPath}') is Editor-only; hot-update " +
                        "assemblies must compile for the Player.");
                }

                if (assembly.IsTestAssembly)
                {
                    errors.Add(
                        $"Hot-update assembly '{assembly.Name}' " +
                        $"('{assembly.AssetPath}') is a test assembly and " +
                        "cannot be a hot-update member.");
                }

                members.Add(assembly);
            }

            if (errors.Count > 0)
            {
                return null;
            }

            int count = members.Count;
            var nameToIndex = new Dictionary<string, int>(
                count,
                StringComparer.Ordinal);
            for (int index = 0; index < count; index++)
            {
                nameToIndex.Add(members[index].Name, index);
            }

            var dependencies = new HashSet<int>[count];
            var dependents = new List<int>[count];
            for (int index = 0; index < count; index++)
            {
                dependencies[index] = new HashSet<int>();
                dependents[index] = new List<int>();
            }

            for (int index = 0; index < count; index++)
            {
                ResolvedHotUpdateAssembly assembly = members[index];
                for (int referenceIndex = 0;
                     referenceIndex < assembly.References.Count;
                     referenceIndex++)
                {
                    string reference = assembly.References[referenceIndex];
                    if (nameToIndex.TryGetValue(reference, out int dependencyIndex))
                    {
                        if (dependencyIndex == index)
                        {
                            errors.Add(
                                $"Hot-update assembly '{assembly.Name}' " +
                                "references itself.");
                            continue;
                        }

                        if (dependencies[index].Add(dependencyIndex))
                        {
                            dependents[dependencyIndex].Add(index);
                        }

                        continue;
                    }

                    ResolvedHotUpdateAssembly external =
                        resolveExternalAssembly?.Invoke(reference);
                    if (external == null)
                    {
                        continue;
                    }

                    if (external.IsEditorOnly)
                    {
                        errors.Add(
                            $"Hot-update assembly '{assembly.Name}' references " +
                            $"Editor-only assembly '{reference}' " +
                            $"('{external.AssetPath}'); references outside the " +
                            "member set must be AOT runtime assemblies.");
                    }

                    if (external.IsTestAssembly)
                    {
                        errors.Add(
                            $"Hot-update assembly '{assembly.Name}' references " +
                            $"test assembly '{reference}' " +
                            $"('{external.AssetPath}'); references outside the " +
                            "member set must be AOT runtime assemblies.");
                    }
                }
            }

            if (errors.Count > 0)
            {
                return null;
            }

            var inDegree = new int[count];
            var ready = new SortedSet<int>();
            for (int index = 0; index < count; index++)
            {
                inDegree[index] = dependencies[index].Count;
                if (inDegree[index] == 0)
                {
                    ready.Add(index);
                }
            }

            var order = new List<int>(count);
            while (ready.Count > 0)
            {
                int next = ready.Min;
                ready.Remove(next);
                order.Add(next);

                List<int> nextDependents = dependents[next];
                for (int index = 0; index < nextDependents.Count; index++)
                {
                    int dependent = nextDependents[index];
                    inDegree[dependent]--;
                    if (inDegree[dependent] == 0)
                    {
                        ready.Add(dependent);
                    }
                }
            }

            if (order.Count != count)
            {
                var cycleAssemblies = new List<string>();
                for (int index = 0; index < count; index++)
                {
                    if (inDegree[index] > 0)
                    {
                        cycleAssemblies.Add(members[index].Name);
                    }
                }

                cycleAssemblies.Sort(StringComparer.Ordinal);
                errors.Add(
                    "Hot-update assembly dependency cycle detected among: " +
                    string.Join(", ", cycleAssemblies) + ".");
                return null;
            }

            var ordered = new List<ResolvedHotUpdateAssembly>(count);
            for (int index = 0; index < order.Count; index++)
            {
                ordered.Add(members[order[index]]);
            }

            return new HotUpdateAssemblyGraph(ordered);
        }

        [Serializable]
        private sealed class AsmdefData
        {
            public string name;
            public string[] references;
            public string[] includePlatforms;
            public string[] excludePlatforms;
            public string[] optionalUnityReferences;
            public string[] defineConstraints;
            public string[] precompiledReferences;
        }
    }
}
