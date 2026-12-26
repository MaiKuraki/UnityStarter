using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

namespace CycloneGames.UIFramework.Editor
{
    [InitializeOnLoad]
    internal static class UIWindowAssemblyValidator
    {
        private const int MaxAssemblyDefinitionBytes = 256 * 1024;

        [Serializable]
        private sealed class AssemblyDefinitionData
        {
            public string name = string.Empty;
            public string[] references = Array.Empty<string>();
            public string[] includePlatforms = Array.Empty<string>();
            public string[] excludePlatforms = Array.Empty<string>();
            public string[] defineConstraints = Array.Empty<string>();
            public VersionDefineData[] versionDefines = Array.Empty<VersionDefineData>();
            public bool autoReferenced = true;
            public bool noEngineReferences = false;
        }

        [Serializable]
        private sealed class VersionDefineData
        {
            public string name = string.Empty;
            public string expression = string.Empty;
            public string define = string.Empty;
        }

        [Serializable]
        private sealed class AssemblyReferenceData
        {
            public string reference = string.Empty;
        }

        private static readonly Dictionary<string, List<UIWindowAssemblyTarget>> s_definitionsByName =
            new Dictionary<string, List<UIWindowAssemblyTarget>>(StringComparer.Ordinal);
        private static readonly Dictionary<string, UIWindowAssemblyTarget> s_definitionsByGuid =
            new Dictionary<string, UIWindowAssemblyTarget>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> s_activeEditorAssemblies =
            new HashSet<string>(StringComparer.Ordinal);
        private static bool s_indexBuilt;
        private static bool s_activeEditorAssembliesBuilt;

        internal static void InvalidateCache()
        {
            s_indexBuilt = false;
            s_activeEditorAssembliesBuilt = false;
            s_definitionsByName.Clear();
            s_definitionsByGuid.Clear();
            s_activeEditorAssemblies.Clear();
        }

        static UIWindowAssemblyValidator()
        {
            // The active-assembly list is cached. Rebuild it after every compilation so a runtime assembly
            // that just gained its first script (or just changed platforms/defines) is never reported as
            // "not active" from a stale graph.
            CompilationPipeline.compilationFinished -= OnCompilationFinished;
            CompilationPipeline.compilationFinished += OnCompilationFinished;
        }

        private static void OnCompilationFinished(object context)
        {
            s_activeEditorAssembliesBuilt = false;
            s_activeEditorAssemblies.Clear();
        }

        internal static void Validate(
            in UIWindowCreationPaths paths,
            bool useMvp,
            List<string> errors)
        {
            if (!TryResolveOutputAssembly(paths.ScriptFilePath, out UIWindowAssemblyTarget viewAssembly, out string viewError))
            {
                errors.Add("- Window/View output: " + viewError);
                return;
            }

            if (!TryResolveRuntimeAssembly(out UIWindowAssemblyTarget runtimeAssembly, out string runtimeError))
            {
                errors.Add("- Runtime assembly: " + runtimeError);
                return;
            }

            UIWindowAssemblyRules.ValidateViewAssembly(
                viewAssembly,
                runtimeAssembly,
                errors,
                IsActiveInCurrentEditorCompilation);
            if (!useMvp)
            {
                return;
            }

            if (!TryResolveOutputAssembly(paths.PresenterFilePath, out UIWindowAssemblyTarget presenterAssembly, out string presenterError))
            {
                errors.Add("- Presenter output: " + presenterError);
                return;
            }

            UIWindowAssemblyRules.ValidatePresenterAssembly(
                viewAssembly,
                presenterAssembly,
                runtimeAssembly,
                errors,
                IsActiveInCurrentEditorCompilation);
        }

        internal static bool TryResolveNamedAssembly(
            string assemblyName,
            out UIWindowAssemblyTarget target,
            out string error)
        {
            EnsureDefinitionIndex();
            if (!s_definitionsByName.TryGetValue(assemblyName, out List<UIWindowAssemblyTarget> matches) ||
                matches.Count == 0)
            {
                target = default;
                error = $"Assembly '{assemblyName}' was not found in the current checkout.";
                return false;
            }
            if (matches.Count != 1)
            {
                target = default;
                error = $"Assembly name '{assemblyName}' is duplicated in the current checkout.";
                return false;
            }

            target = matches[0];
            error = string.Empty;
            return true;
        }

        internal static bool TryResolveOutputAssemblyName(
            string outputFilePath,
            out string assemblyName,
            out string error)
        {
            if (TryResolveOutputAssembly(outputFilePath, out UIWindowAssemblyTarget target, out error))
            {
                assemblyName = target.Name;
                return true;
            }

            assemblyName = string.Empty;
            return false;
        }

        private static bool TryResolveOutputAssembly(
            string outputFilePath,
            out UIWindowAssemblyTarget target,
            out string error)
        {
            target = default;
            if (!UIWindowPathUtility.TryValidateAssetFilePath(
                    outputFilePath,
                    ".cs",
                    out string canonicalPath,
                    out error))
            {
                return false;
            }

            string folder = Path.GetDirectoryName(canonicalPath)?.Replace('\\', '/');
            while (!string.IsNullOrEmpty(folder) &&
                   (string.Equals(folder, "Assets", StringComparison.Ordinal) ||
                    folder.StartsWith("Assets/", StringComparison.Ordinal)))
            {
                if (!TryFindBoundaryFile(folder, out string boundaryPath, out error))
                {
                    return false;
                }

                if (!string.IsNullOrEmpty(boundaryPath))
                {
                    if (boundaryPath.EndsWith(".asmdef", StringComparison.OrdinalIgnoreCase))
                    {
                        return TryReadAssemblyDefinition(boundaryPath, boundaryPath, out target, out error);
                    }

                    return TryResolveAssemblyReference(boundaryPath, out target, out error);
                }

                if (string.Equals(folder, "Assets", StringComparison.Ordinal))
                {
                    target = UIWindowAssemblyTarget.Predefined;
                    error = string.Empty;
                    return true;
                }

                int separator = folder.LastIndexOf('/');
                folder = separator > 0 ? folder.Substring(0, separator) : "Assets";
            }

            error = $"Could not resolve an assembly boundary for '{canonicalPath}'.";
            return false;
        }

        private static bool TryFindBoundaryFile(
            string assetFolder,
            out string boundaryPath,
            out string error)
        {
            boundaryPath = string.Empty;
            error = string.Empty;
            string absoluteFolder = Path.GetFullPath(Path.Combine(
                Application.dataPath,
                "..",
                assetFolder));
            if (!Directory.Exists(absoluteFolder))
            {
                error = $"Output folder '{assetFolder}' does not exist.";
                return false;
            }

            string[] definitions = Directory.GetFiles(absoluteFolder, "*.asmdef", SearchOption.TopDirectoryOnly);
            string[] references = Directory.GetFiles(absoluteFolder, "*.asmref", SearchOption.TopDirectoryOnly);
            if (definitions.Length + references.Length > 1)
            {
                error = $"Folder '{assetFolder}' contains multiple asmdef/asmref boundaries.";
                return false;
            }

            if (definitions.Length == 1)
            {
                boundaryPath = assetFolder + "/" + Path.GetFileName(definitions[0]);
            }
            else if (references.Length == 1)
            {
                boundaryPath = assetFolder + "/" + Path.GetFileName(references[0]);
            }

            return true;
        }

        private static bool TryResolveAssemblyReference(
            string asmrefPath,
            out UIWindowAssemblyTarget target,
            out string error)
        {
            target = default;
            if (!TryReadBoundedText(asmrefPath, out string json, out error))
            {
                return false;
            }

            AssemblyReferenceData referenceData = new AssemblyReferenceData();
            JsonUtility.FromJsonOverwrite(json, referenceData);
            string reference = referenceData.reference?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(reference))
            {
                error = $"Assembly reference '{asmrefPath}' has no target.";
                return false;
            }

            if (!TryResolveReferenceTarget(asmrefPath, reference, out UIWindowAssemblyTarget resolved, out error))
            {
                return false;
            }

            target = new UIWindowAssemblyTarget(
                resolved.Name,
                resolved.Guid,
                asmrefPath,
                resolved.DefinitionPath,
                resolved.References,
                resolved.IncludePlatforms,
                resolved.ExcludePlatforms,
                resolved.HasConditionalActivation,
                resolved.AutoReferenced,
                resolved.NoEngineReferences,
                false);
            error = string.Empty;
            return true;
        }

        // Resolves the asmref "reference" field, which is either an assembly name or a "GUID:<guid>" token.
        internal static bool TryResolveReferenceTarget(
            string asmrefPath,
            string reference,
            out UIWindowAssemblyTarget target,
            out string error)
        {
            target = default;
            EnsureDefinitionIndex();
            if (reference.StartsWith("GUID:", StringComparison.OrdinalIgnoreCase))
            {
                string guid = reference.Substring("GUID:".Length);
                if (!s_definitionsByGuid.TryGetValue(guid, out target))
                {
                    error = $"Assembly reference '{asmrefPath}' targets missing GUID '{guid}'.";
                    return false;
                }
            }
            else
            {
                if (!s_definitionsByName.TryGetValue(reference, out List<UIWindowAssemblyTarget> matches) ||
                    matches.Count == 0)
                {
                    error = $"Assembly reference '{asmrefPath}' targets missing assembly '{reference}'.";
                    return false;
                }
                if (matches.Count != 1)
                {
                    error = $"Assembly reference '{asmrefPath}' targets ambiguous assembly name '{reference}'.";
                    return false;
                }

                target = matches[0];
            }

            error = string.Empty;
            return true;
        }

        private static bool TryResolveRuntimeAssembly(
            out UIWindowAssemblyTarget runtimeAssembly,
            out string error)
        {
            return TryResolveNamedAssembly(UIWindowAssemblyRules.RuntimeAssemblyName, out runtimeAssembly, out error);
        }

        private static void EnsureDefinitionIndex()
        {
            if (s_indexBuilt)
            {
                return;
            }

            s_definitionsByName.Clear();
            s_definitionsByGuid.Clear();
            // FindAssets only searches Assets/ by default, so include Packages/ explicitly. The runtime
            // assembly lives under Packages/ when the framework is referenced as a UPM package, and the
            // creator still needs its asmdef metadata to validate the generated script's references.
            string[] guids = AssetDatabase.FindAssets(
                "t:AssemblyDefinitionAsset",
                new[] { "Assets", "Packages" });
            for (int i = 0; i < guids.Length; i++)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!TryReadAssemblyDefinition(assetPath, assetPath, out UIWindowAssemblyTarget target, out _))
                {
                    continue;
                }

                if (!s_definitionsByName.TryGetValue(target.Name, out List<UIWindowAssemblyTarget> matches))
                {
                    matches = new List<UIWindowAssemblyTarget>(1);
                    s_definitionsByName.Add(target.Name, matches);
                }
                matches.Add(target);
                if (!string.IsNullOrEmpty(target.Guid))
                {
                    s_definitionsByGuid[target.Guid] = target;
                }
            }

            s_indexBuilt = true;
        }

        private static bool TryReadAssemblyDefinition(
            string asmdefPath,
            string boundaryPath,
            out UIWindowAssemblyTarget target,
            out string error)
        {
            target = default;
            if (!TryReadBoundedText(asmdefPath, out string json, out error))
            {
                return false;
            }

            AssemblyDefinitionData data = new AssemblyDefinitionData();
            JsonUtility.FromJsonOverwrite(json, data);
            if (string.IsNullOrWhiteSpace(data.name))
            {
                error = $"Assembly definition '{asmdefPath}' has no name.";
                return false;
            }

            target = new UIWindowAssemblyTarget(
                data.name.Trim(),
                AssetDatabase.AssetPathToGUID(asmdefPath),
                boundaryPath,
                asmdefPath,
                data.references,
                data.includePlatforms,
                data.excludePlatforms,
                data.defineConstraints != null && data.defineConstraints.Length > 0,
                data.autoReferenced,
                data.noEngineReferences,
                false);
            error = string.Empty;
            return true;
        }

        private static bool TryReadBoundedText(
            string assetPath,
            out string text,
            out string error)
        {
            text = string.Empty;
            error = string.Empty;

            // Assembly boundaries can live under Packages/ (UPM, registry, git) as well as Assets/.
            // Reading through the asset database avoids the Assets/-only path check that rejects packaged
            // asmdef/asmref files, while output-folder validation (TryResolveAssetPath) stays Assets-only.
            // This only reads assembly metadata and does not change what the creator writes or selects.
            TextAsset textAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(assetPath);
            if (textAsset == null)
            {
                error = $"Assembly boundary file '{assetPath}' does not exist.";
                return false;
            }

            text = textAsset.text ?? string.Empty;
            if (text.Length > MaxAssemblyDefinitionBytes)
            {
                error = $"Assembly boundary file '{assetPath}' exceeds {MaxAssemblyDefinitionBytes} bytes.";
                text = string.Empty;
                return false;
            }

            return true;
        }

        private static bool IsActiveInCurrentEditorCompilation(string assemblyName)
        {
            if (!s_activeEditorAssembliesBuilt)
            {
                s_activeEditorAssemblies.Clear();
                UnityEditor.Compilation.Assembly[] assemblies =
                    CompilationPipeline.GetAssemblies(AssembliesType.Editor);
                for (int i = 0; i < assemblies.Length; i++)
                {
                    if (!string.IsNullOrEmpty(assemblies[i].name))
                    {
                        s_activeEditorAssemblies.Add(assemblies[i].name);
                    }
                }

                s_activeEditorAssembliesBuilt = true;
            }

            return s_activeEditorAssemblies.Contains(assemblyName);
        }
    }
}
