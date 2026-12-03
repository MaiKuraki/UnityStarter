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
        Purpose = "Selects the combined HybridCLR + Obfuz4HybridCLR hot-update provider, which obfuscates hot-update DLLs after generation. Clean incrementality only.",
        ParameterSource = "ProjectSettings/Obfuz.asset, the generated Encryption VM, and ProjectSettings/HybridCLRSettings.asset.",
        WiringHint = "Assign this asset to an enabled 'hot-update' invocation with Clean incrementality. A run cannot combine this provider with another HybridCLR-family invocation. Player assembly obfuscation uses a separate Player extension marker.")]
    [CreateAssetMenu(
        menuName = "CycloneGames/Build/Hot Update/HybridCLR + Obfuz",
        fileName = "HybridCLRObfuzBuildConfiguration")]
    public sealed class HybridCLRObfuzBuildConfiguration : HybridCLRBuildConfiguration
    {
        public override string ProviderId => HybridCLRHotUpdateProviderIds.Obfuz;

        internal override HybridCLRBuildVariant Variant =>
            HybridCLRBuildVariant.Obfuz;
    }
}
