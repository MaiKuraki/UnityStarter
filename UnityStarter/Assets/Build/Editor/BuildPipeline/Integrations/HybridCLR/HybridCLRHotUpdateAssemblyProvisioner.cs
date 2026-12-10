using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// Makes the selected Assembly Output Groups the only hot-update assemblies
    /// visible to HybridCLR for the duration of a build run.
    /// </summary>
    internal sealed class HybridCLRHotUpdateAssemblyProvisioner :
        IBuildPreflightProvisioner
    {
        private const string DebugFlag = "<color=cyan>[HybridCLR]</color>";

        public string ProvisionerId => "hybridclr-hot-update-assemblies";

        public IReadOnlyList<string> Validate(BuildExecutionContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            var errors = new List<string>();
            if (!TryResolveSelection(
                    context,
                    out HybridCLRBuildConfiguration configuration,
                    out IReadOnlyList<HybridCLRAssemblyOutputGroup> activeGroups,
                    out _,
                    errors))
            {
                return errors;
            }

            try
            {
                HybridCLRHotUpdateAssemblyPolicy.ValidateSettingsAccess();
                HybridCLRHotUpdateAssemblyPolicy.ResolveDefinitions(activeGroups);
            }
            catch (Exception exception) when (
                !(exception is OutOfMemoryException))
            {
                errors.Add(
                    "Hot-update assembly scope: " + exception.Message +
                    " Verify the installed HybridCLR package and that every " +
                    "output group declares persistent .asmdef assets.");
            }

            return errors;
        }

        public IDisposable Begin(BuildExecutionContext context)
        {
            var errors = new List<string>();
            if (!TryResolveSelection(
                    context,
                    out _,
                    out IReadOnlyList<HybridCLRAssemblyOutputGroup> activeGroups,
                    out _,
                    errors))
            {
                if (errors.Count > 0)
                {
                    throw new InvalidOperationException(
                        string.Join(Environment.NewLine, errors));
                }

                return null;
            }

            IReadOnlyList<AssemblyDefinitionAsset> definitions =
                HybridCLRHotUpdateAssemblyPolicy.ResolveDefinitions(
                    activeGroups);
            HybridCLRHotUpdateAssemblyScope scope =
                HybridCLRHotUpdateAssemblyPolicy.Apply(
                    definitions,
                    out IReadOnlyList<string> effectiveAssemblies);
            Debug.Log(
                $"{DebugFlag} Hot-update assembly scope: " +
                $"{string.Join(", ", effectiveAssemblies)}. " +
                "The effective list follows active Assembly Output Groups and " +
                "will be restored after the build run.");
            return scope;
        }

        private static bool TryResolveSelection(
            BuildExecutionContext context,
            out HybridCLRBuildConfiguration configuration,
            out IReadOnlyList<HybridCLRAssemblyOutputGroup> activeGroups,
            out BuildRequest request,
            ICollection<string> errors)
        {
            configuration = null;
            activeGroups = Array.Empty<HybridCLRAssemblyOutputGroup>();
            request = context.Request;
            var matches = new List<HybridCLRBuildConfiguration>();
            foreach (CompiledBuildStep step in context.Plan)
            {
                if (!step.IsApplicable
                    || !string.Equals(
                        step.Invocation.StepTypeId,
                        BuildStepTypeIds.HotUpdate,
                        StringComparison.OrdinalIgnoreCase)
                    || !(step.Invocation.Configuration is
                        HybridCLRBuildConfiguration candidate))
                {
                    continue;
                }

                matches.Add(candidate);
            }

            if (matches.Count == 0)
            {
                return false;
            }

            if (matches.Count > 1)
            {
                errors.Add(
                    "Hot-update assembly scope: more than one active HybridCLR " +
                    "invocation selected this run's hot-update assembly settings. " +
                    "Enable a single HybridCLR invocation per build recipe.");
                return false;
            }

            configuration = matches[0];
            activeGroups =
                configuration.GetActiveAssemblyOutputGroups(request);
            if (activeGroups.Count == 0)
            {
                errors.Add(
                    "Hot-update assembly scope: no Assembly Output Group is " +
                    "active for this request. Enable a group or relax its " +
                    "capability gate.");
                return false;
            }

            return true;
        }
    }

    /// <summary>
    /// Captures and restores HybridCLR's process-global hot-update assembly
    /// fields without saving ProjectSettings.
    /// </summary>
    internal sealed class HybridCLRHotUpdateAssemblyScope : IDisposable
    {
        private readonly HotUpdateAssemblySnapshot snapshot;
        private bool disposed;

        internal HybridCLRHotUpdateAssemblyScope(
            HotUpdateAssemblySnapshot snapshot)
        {
            this.snapshot = snapshot
                ?? throw new ArgumentNullException(nameof(snapshot));
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            snapshot.Restore();
        }

        internal sealed class HotUpdateAssemblySnapshot
        {
            private readonly object settings;
            private readonly FieldInfo definitionsField;
            private readonly FieldInfo assembliesField;
            private readonly FieldInfo preservedAssembliesField;
            private readonly AssemblyDefinitionAsset[] definitions;
            private readonly string[] assemblies;
            private readonly string[] preservedAssemblies;

            private HotUpdateAssemblySnapshot(
                object settings,
                FieldInfo definitionsField,
                FieldInfo assembliesField,
                FieldInfo preservedAssembliesField)
            {
                this.settings = settings;
                this.definitionsField = definitionsField;
                this.assembliesField = assembliesField;
                this.preservedAssembliesField = preservedAssembliesField;
                definitions = CloneDefinitions(definitionsField.GetValue(settings));
                assemblies = CloneStrings(assembliesField.GetValue(settings));
                preservedAssemblies =
                    CloneStrings(preservedAssembliesField.GetValue(settings));
            }

            internal static HotUpdateAssemblySnapshot Capture()
            {
                HybridCLRHotUpdateAssemblyPolicy.ValidateSettingsAccess(
                    out object settings,
                    out FieldInfo definitionsField,
                    out FieldInfo assembliesField,
                    out FieldInfo preservedAssembliesField);
                return new HotUpdateAssemblySnapshot(
                    settings,
                    definitionsField,
                    assembliesField,
                    preservedAssembliesField);
            }

            internal void Apply(
                IReadOnlyList<AssemblyDefinitionAsset> activeDefinitions)
            {
                definitionsField.SetValue(
                    settings,
                    activeDefinitions.ToArray());
                assembliesField.SetValue(settings, Array.Empty<string>());
                preservedAssembliesField.SetValue(
                    settings,
                    Array.Empty<string>());
            }

            internal void Restore()
            {
                definitionsField.SetValue(
                    settings,
                    definitions == null ? null : definitions.ToArray());
                assembliesField.SetValue(
                    settings,
                    assemblies == null ? null : assemblies.ToArray());
                preservedAssembliesField.SetValue(
                    settings,
                    preservedAssemblies == null
                        ? null
                        : preservedAssemblies.ToArray());
            }

            private static AssemblyDefinitionAsset[] CloneDefinitions(
                object value)
            {
                return value == null
                    ? null
                    : ((AssemblyDefinitionAsset[])value).ToArray();
            }

            private static string[] CloneStrings(object value)
            {
                return value == null
                    ? null
                    : ((string[])value).ToArray();
            }
        }
    }

    internal static class HybridCLRHotUpdateAssemblyPolicy
    {
        internal const string DefinitionsFieldName =
            "hotUpdateAssemblyDefinitions";
        internal const string AssembliesFieldName = "hotUpdateAssemblies";
        internal const string PreservedAssembliesFieldName =
            "preserveHotUpdateAssemblies";

        internal static void ValidateSettingsAccess()
        {
            ValidateSettingsAccess(
                out _,
                out _,
                out _,
                out _);
        }

        internal static HybridCLRHotUpdateAssemblyScope Apply(
            IReadOnlyList<AssemblyDefinitionAsset> definitions,
            out IReadOnlyList<string> effectiveAssemblies)
        {
            if (definitions == null)
            {
                throw new ArgumentNullException(nameof(definitions));
            }

            if (definitions.Count == 0)
            {
                throw new InvalidOperationException(
                    "At least one active HybridCLR assembly definition is " +
                    "required for the run-scoped hot-update assembly list.");
            }

            var names = new List<string>(definitions.Count);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (AssemblyDefinitionAsset definition in definitions)
            {
                string name = ReadAssemblyName(definition);
                if (seen.Add(name))
                {
                    names.Add(name);
                }
            }

            HybridCLRHotUpdateAssemblyScope.HotUpdateAssemblySnapshot snapshot =
                HybridCLRHotUpdateAssemblyScope.HotUpdateAssemblySnapshot
                    .Capture();
            try
            {
                snapshot.Apply(definitions);
            }
            catch
            {
                snapshot.Restore();
                throw;
            }

            effectiveAssemblies = names
                .OrderBy(value => value, StringComparer.Ordinal)
                .ToArray();
            return new HybridCLRHotUpdateAssemblyScope(snapshot);
        }

        internal static string GetCanonicalSettingsJson(
            BuildRequest request,
            HybridCLRBuildConfiguration configuration)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (configuration == null)
            {
                throw new ArgumentNullException(nameof(configuration));
            }

            ValidateSettingsAccess(
                out object settings,
                out _,
                out _,
                out _);
            using (Apply(
                       ResolveDefinitions(
                           configuration.GetActiveAssemblyOutputGroups(
                               request)),
                       out _))
            {
                return EditorJsonUtility.ToJson(
                    (UnityEngine.Object)settings,
                    false);
            }
        }

        internal static IReadOnlyList<AssemblyDefinitionAsset> ResolveDefinitions(
            IReadOnlyList<HybridCLRAssemblyOutputGroup> activeGroups)
        {
            if (activeGroups == null)
            {
                throw new ArgumentNullException(nameof(activeGroups));
            }

            var paths = new List<string>();
            foreach (HybridCLRAssemblyOutputGroup group in activeGroups
                         .OrderBy(
                             value => value.DeploymentGroupId,
                             StringComparer.Ordinal))
            {
                paths.AddRange(group.AssemblyAssetPaths);
            }

            var definitions = new List<AssemblyDefinitionAsset>();
            foreach (string rawPath in paths
                         .Distinct(StringComparer.Ordinal)
                         .OrderBy(value => value, StringComparer.Ordinal))
            {
                string path = rawPath?.Replace('\\', '/');
                if (string.IsNullOrWhiteSpace(path)
                    || !path.StartsWith("Assets/", StringComparison.Ordinal)
                    || !path.EndsWith(
                        ".asmdef",
                        StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        "HybridCLR hot-update assembly definitions must be " +
                        $".asmdef assets below Assets: '{path ?? "<null>"}'.");
                }

                AssemblyDefinitionAsset definition =
                    AssetDatabase.LoadAssetAtPath<AssemblyDefinitionAsset>(
                        path);
                if (definition == null
                    || !ReferenceEquals(
                        AssetDatabase.LoadMainAssetAtPath(path),
                        definition))
                {
                    throw new InvalidOperationException(
                        "HybridCLR hot-update assembly definition is not a " +
                        $"persistent main asset: '{path}'.");
                }

                definitions.Add(definition);
            }

            if (definitions.Count == 0)
            {
                throw new InvalidOperationException(
                    "Active HybridCLR Assembly Output Groups do not declare " +
                    "any assembly definition assets.");
            }

            return definitions;
        }

        internal static void ValidateSettingsAccess(
            out object settings,
            out FieldInfo definitionsField,
            out FieldInfo assembliesField,
            out FieldInfo preservedAssembliesField)
        {
            if (!HybridCLRPackageApi.TryGetSettingsInstance(out settings))
            {
                throw new InvalidOperationException(
                    "HybridCLR settings are unavailable while applying the " +
                    "run-scoped hot-update assembly list. " +
                    HybridCLRPackageApi.DescribeResolution());
            }

            definitionsField = RequireArrayField(
                settings,
                DefinitionsFieldName,
                typeof(AssemblyDefinitionAsset));
            assembliesField = RequireArrayField(
                settings,
                AssembliesFieldName,
                typeof(string));
            preservedAssembliesField = RequireArrayField(
                settings,
                PreservedAssembliesFieldName,
                typeof(string));
        }

        private static FieldInfo RequireArrayField(
            object settings,
            string fieldName,
            Type elementType)
        {
            FieldInfo field = settings.GetType().GetField(
                fieldName,
                BindingFlags.Public | BindingFlags.Instance);
            if (field == null
                || field.IsInitOnly
                || field.FieldType != elementType.MakeArrayType())
            {
                throw new InvalidOperationException(
                    $"HybridCLR settings field '{fieldName}' must be a " +
                    $"writable {elementType.Name}[] field. " +
                    HybridCLRPackageApi.DescribeResolution());
            }

            return field;
        }

        private static string ReadAssemblyName(
            AssemblyDefinitionAsset definition)
        {
            if (definition == null)
            {
                throw new InvalidOperationException(
                    "HybridCLR hot-update assembly definitions may not contain null entries.");
            }

            string path = AssetDatabase.GetAssetPath(definition);
            try
            {
                var data = JsonUtility.FromJson<AssemblyDefinitionData>(
                    definition.text);
                if (string.IsNullOrWhiteSpace(data?.name))
                {
                    throw new InvalidOperationException(
                        "Assembly definition name is empty.");
                }

                return data.name;
            }
            catch (Exception exception)
            {
                throw new InvalidOperationException(
                    $"Failed to read HybridCLR assembly definition '{path}': " +
                    exception.Message,
                    exception);
            }
        }

        [Serializable]
        private sealed class AssemblyDefinitionData
        {
            public string name;
        }
    }
}
