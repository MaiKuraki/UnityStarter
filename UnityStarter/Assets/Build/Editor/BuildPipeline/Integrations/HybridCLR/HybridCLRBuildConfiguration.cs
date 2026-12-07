using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    /// <summary>
    /// One independently published HybridCLR assembly output.
    /// </summary>
    [Serializable]
    public sealed class HybridCLRAssemblyOutputGroup
    {
        internal const string EnabledPropertyName = nameof(enabled);
        internal const string DeploymentGroupIdPropertyName =
            nameof(deploymentGroupId);
        internal const string CapabilityGatePropertyName =
            nameof(capabilityGate);
        internal const string AssemblyDefinitionsPropertyName =
            nameof(assemblyDefinitions);
        internal const string DllOutputDirectoryPropertyName =
            nameof(dllOutputDirectory);

        [SerializeField] private bool enabled = true;
        [SerializeField] private string deploymentGroupId = "assembly-output";

        [Tooltip("Optional build capability condition evaluated before this output group is generated.")]
        [SerializeField] private BuildCapabilityGate capabilityGate =
            new BuildCapabilityGate();

        [Tooltip("Assembly Definition Assets compiled into this assembly output.")]
        [SerializeField] private List<AssemblyDefinitionAsset> assemblyDefinitions =
            new List<AssemblyDefinitionAsset>();

        [Tooltip("Build-exclusive Assets directory for this assembly output.")]
        [SerializeField] private DefaultAsset dllOutputDirectory;

        public bool Enabled => enabled;
        public string DeploymentGroupId => deploymentGroupId;
        public BuildCapabilityGate CapabilityGate => capabilityGate;

        public bool IsActive(BuildRequest request)
        {
            return enabled
                && (capabilityGate == null
                    || capabilityGate.IsSatisfied(request));
        }

        public IReadOnlyList<string> AssemblyNames
        {
            get
            {
                var names = new List<string>();
                if (assemblyDefinitions == null)
                {
                    return names;
                }

                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (AssemblyDefinitionAsset assembly in assemblyDefinitions)
                {
                    if (assembly == null)
                    {
                        continue;
                    }

                    string assetPath = AssetDatabase.GetAssetPath(assembly);
                    if (string.IsNullOrEmpty(assetPath)
                        || !assetPath.StartsWith("Assets/", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    try
                    {
                        var data = JsonUtility.FromJson<AsmDefJson>(assembly.text);
                        if (!string.IsNullOrWhiteSpace(data?.name) && seen.Add(data.name))
                        {
                            names.Add(data.name);
                        }
                    }
                    catch (Exception exception)
                    {
                        Debug.LogError(
                            $"[HybridCLRBuildConfiguration] Failed to parse asmdef '{assetPath}': {exception.Message}");
                    }
                }

                return names;
            }
        }

        internal IReadOnlyList<string> AssemblyAssetPaths
        {
            get
            {
                var paths = new List<string>();
                if (assemblyDefinitions == null)
                {
                    return paths;
                }

                foreach (AssemblyDefinitionAsset assembly in assemblyDefinitions)
                {
                    if (assembly == null)
                    {
                        continue;
                    }

                    string assetPath = AssetDatabase.GetAssetPath(assembly);
                    if (!string.IsNullOrWhiteSpace(assetPath))
                    {
                        paths.Add(assetPath.Replace('\\', '/'));
                    }
                }

                return paths;
            }
        }

        public string DllOutputDirectoryPath =>
            dllOutputDirectory == null
                ? null
                : AssetDatabase.GetAssetPath(dllOutputDirectory);

        [Serializable]
        private sealed class AsmDefJson
        {
            public string name = string.Empty;
        }
    }

    /// <summary>Stable artifact names consumed by the runtime assembly loader.</summary>
    internal static class HybridCLRArtifactContracts
    {
        /// <summary>Binary managed assembly copied from HybridCLR output.</summary>
        internal const string ManagedAssemblyArtifactSuffix = ".dll.bytes";

        /// <summary>JSON manifest listing the binary assemblies for one output group.</summary>
        internal const string HotUpdateManifestFileName = "HotUpdate.bytes";

        /// <summary>JSON manifest listing shared AOT metadata assemblies.</summary>
        internal const string AOTManifestFileName = "AOT.bytes";
    }

    internal static class HybridCLROutputRolePolicy
    {
        internal const string AOTOutputRole = "AOT";
        internal const string AssemblyOutputRolePrefix = "AssemblyOutput.";

        internal static string GetAssemblyOutputRole(string groupId)
        {
            BuildIdentityPolicy.ValidateBuildIdentifier(
                groupId,
                "assembly output group id");
            return AssemblyOutputRolePrefix + groupId;
        }

        internal static bool IsAssemblyOutputRole(string role)
        {
            if (string.IsNullOrWhiteSpace(role)
                || !role.StartsWith(
                    AssemblyOutputRolePrefix,
                    StringComparison.Ordinal))
            {
                return false;
            }

            string groupId = role.Substring(AssemblyOutputRolePrefix.Length);
            try
            {
                BuildIdentityPolicy.ValidateBuildIdentifier(
                    groupId,
                    "assembly output group id");
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }
    }

    internal enum HybridCLRBuildVariant
    {
        Standard,
        Obfuz
    }

    // No RequiredEditorTypeNames: the HybridCLR type names moved between package
    // versions and the static list cannot express alternates. Availability is
    // resolved by HybridCLRPackageApi at validation time.
    [HotUpdateProviderAuthoring(
        HybridCLRHotUpdateProviderIds.Standard,
        "HybridCLR",
        Description = "Compile and publish HybridCLR hot-update and AOT metadata assemblies.",
        Order = 100)]
    [BuildConfigurationAuthoring(
        BuildConfigurationRole.StepConfiguration,
        OwnerStepTypeId = "hot-update",
        Purpose = "Selects the standard HybridCLR hot-update provider and declares the hot-update asmdefs and transactional DLL output folders.",
        ParameterSource = "ProjectSettings/HybridCLRSettings.asset and the installed HybridCLR toolchain.",
        WiringHint = "Assign this asset to an enabled 'hot-update' invocation. Make 'asset-content' and 'player' depend on that invocation with IfSelected edges.")]
    [CreateAssetMenu(
        menuName = "CycloneGames/Build/Hot Update/HybridCLR",
        fileName = "HybridCLRBuildConfiguration")]
    public class HybridCLRBuildConfiguration : HotUpdateBuildConfiguration
    {
        public const int MaximumAssemblyOutputGroupCount = 16;

        internal const string AssemblyOutputGroupsPropertyName =
            nameof(assemblyOutputGroups);
        internal const string AOTDllOutputDirectoryPropertyName =
            nameof(aotDllOutputDirectory);
        internal const string AutoProvisionToolchainPropertyName =
            nameof(autoProvisionToolchain);

        [Tooltip("Independent assembly output groups compiled by one HybridCLR generation session.")]
        [SerializeField] private List<HybridCLRAssemblyOutputGroup> assemblyOutputGroups =
            new List<HybridCLRAssemblyOutputGroup>();

        [Tooltip("Build-exclusive Assets directory for transactionally published AOT metadata DLLs.")]
        [SerializeField] private DefaultAsset aotDllOutputDirectory;

        [Tooltip(
            "Install or repair the HybridCLR toolchain during preflight when missing or mismatched. "
            + "Requires git on PATH and network access to the repository URLs in ProjectSettings/HybridCLRSettings.asset. "
            + "When disabled, a missing toolchain is reported as a build error.")]
        [SerializeField] private bool autoProvisionToolchain = false;

        public override string ProviderId => HybridCLRHotUpdateProviderIds.Standard;

        internal virtual HybridCLRBuildVariant Variant =>
            HybridCLRBuildVariant.Standard;

        public IReadOnlyList<HybridCLRAssemblyOutputGroup> AssemblyOutputGroups
        {
            get
            {
                var groups = new List<HybridCLRAssemblyOutputGroup>();
                if (assemblyOutputGroups == null)
                {
                    return groups;
                }

                foreach (HybridCLRAssemblyOutputGroup group in assemblyOutputGroups)
                {
                    if (group != null && group.Enabled)
                    {
                        groups.Add(group);
                    }
                }

                return groups;
            }
        }

        public IReadOnlyList<HybridCLRAssemblyOutputGroup>
            GetActiveAssemblyOutputGroups(BuildRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            var groups = new List<HybridCLRAssemblyOutputGroup>();
            IReadOnlyList<HybridCLRAssemblyOutputGroup> enabledGroups =
                AssemblyOutputGroups;
            foreach (HybridCLRAssemblyOutputGroup group in enabledGroups)
            {
                if (group.IsActive(request))
                {
                    groups.Add(group);
                }
            }

            return groups;
        }

        public IReadOnlyList<string> GetActiveAssemblyNames(
            BuildRequest request)
        {
            var names = new List<string>();
            foreach (HybridCLRAssemblyOutputGroup group in
                     GetActiveAssemblyOutputGroups(request))
            {
                names.AddRange(group.AssemblyNames);
            }

            return names;
        }

        public IReadOnlyList<string> AssemblyNames
        {
            get
            {
                var names = new List<string>();
                foreach (HybridCLRAssemblyOutputGroup group in AssemblyOutputGroups)
                {
                    names.AddRange(group.AssemblyNames);
                }

                return names;
            }
        }

        internal IReadOnlyList<string> AssemblyAssetPaths
        {
            get
            {
                var paths = new List<string>();
                foreach (HybridCLRAssemblyOutputGroup group in AssemblyOutputGroups)
                {
                    paths.AddRange(group.AssemblyAssetPaths);
                }

                return paths;
            }
        }

        public string AOTDllOutputDirectoryPath =>
            aotDllOutputDirectory == null
                ? null
                : AssetDatabase.GetAssetPath(aotDllOutputDirectory);

        public bool AutoProvisionToolchain => autoProvisionToolchain;

    }
}
