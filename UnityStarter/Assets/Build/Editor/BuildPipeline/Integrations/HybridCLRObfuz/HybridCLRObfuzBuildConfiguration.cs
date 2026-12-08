using UnityEngine;

namespace Build.Pipeline.Editor
{
    // HybridCLR type names are resolved by HybridCLRPackageApi (they moved between
    // package versions). Obfuz entries stay pinned; those packages have not
    // changed their type locations.
    [HotUpdateProviderAuthoring(
        HybridCLRHotUpdateProviderIds.Obfuz,
        "HybridCLR + Obfuz",
        Description = "Compile HybridCLR assemblies and obfuscate hot-update DLLs through Obfuz4HybridCLR.",
        RequiredEditorTypeNames = new[]
        {
            "Obfuz.Settings.ObfuzSettings",
            "Obfuz4HybridCLR.PrebuildCommandExt"
        },
        Order = 110)]
    [BuildConfigurationAuthoring(
        BuildConfigurationRole.StepConfiguration,
        OwnerStepTypeId = "hot-update",
        Purpose = "Selects the combined HybridCLR + Obfuz4HybridCLR hot-update provider and its Obfuz build policy. Clean generation and baseline-backed Incremental generation are supported.",
        ParameterSource = "An ObfuzBuildPolicy, ProjectSettings/Obfuz.asset, the generated Encryption VM, and ProjectSettings/HybridCLRSettings.asset.",
        WiringHint = "Assign this asset to a 'hot-update' invocation and assign the same ObfuzBuildPolicy used by any selected Obfuz Player extension. Incremental requires a matching Release baseline; unsupported Vendor layouts fall back to Clean. A Player invocation is optional.")]
    [CreateAssetMenu(
        menuName = "CycloneGames/Build/Hot Update/HybridCLR + Obfuz",
        fileName = "HybridCLRObfuzBuildConfiguration")]
    public sealed class HybridCLRObfuzBuildConfiguration : HybridCLRBuildConfiguration
    {
        internal const string ObfuzBuildPolicyPropertyName =
            nameof(obfuzBuildPolicy);

        [Tooltip("Obfuz build policy for this provider. When a Player Obfuz extension is also selected, both must reference the same policy asset.")]
        [SerializeField] private ObfuzBuildPolicy obfuzBuildPolicy;

        public override string ProviderId => HybridCLRHotUpdateProviderIds.Obfuz;
        public ObfuzBuildPolicy ObfuzPolicy => obfuzBuildPolicy;

        internal override HybridCLRBuildVariant Variant =>
            HybridCLRBuildVariant.Obfuz;
    }
}
