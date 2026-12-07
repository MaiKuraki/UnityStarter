using System.Text;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    /// <summary>Selection marker for the Obfuz Player pipeline and optional CI provisioning profile.</summary>
    /// <remarks>
    /// Keep this type as the primary class of a same-named .cs file. Unity only
    /// assigns a MonoScript to the class matching the file name; otherwise the
    /// asset serializes a class-identifier fallback instead of a script GUID.
    /// </remarks>
    [BuildConfigurationAuthoring(
        BuildConfigurationRole.PlayerExtensionMarker,
        Purpose = "Selects Player assembly obfuscation through the persisted Obfuz BuildPipeline integration and optionally resolves environment-backed secret seeds during the build.",
        ParameterSource = "ProjectSettings/Obfuz.asset, an optional ObfuzProvisioningProfile, the generated Encryption VM, and build-environment secret variables.",
        AllowStandaloneCreation = false,
        WiringHint = "Add to a PlayerBuildExtensionSelection, then assign that selection to a BuildData 'player' invocation. Assign an ObfuzProvisioningProfile for automatic development or CI secret-file provisioning.")]
    [PlayerBuildExtensionAuthoring(
        ObfuzPlayerBuildExtensionIds.Provider,
        DisplayName = "Obfuz",
        Description = "Uses the persisted Obfuz BuildPipeline integration, validates its generated Encryption VM, and can provision secret files from non-serialized CI environment variables.",
        RequiredEditorTypeName = "Obfuz.Settings.ObfuzSettings")]
    public sealed class ObfuzPlayerBuildExtensionConfiguration :
        PlayerBuildExtensionConfiguration,
        IPlayerBuildExtensionFingerprintContributor
    {
        [SerializeField] private ObfuzProvisioningProfile provisioningProfile;

        public override string ProviderId => ObfuzPlayerBuildExtensionIds.Provider;
        public ObfuzProvisioningProfile ProvisioningProfile => provisioningProfile;

        public void AppendFingerprint(StringBuilder builder)
        {
            ObfuzIntegrator.AppendProvisioningFingerprint(
                builder,
                provisioningProfile);
        }
    }
}
