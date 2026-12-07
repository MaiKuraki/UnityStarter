using System.Text;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    /// <summary>Selects the Obfuz build policy used by a Player build.</summary>
    /// <remarks>
    /// Keep this type as the primary class of a same-named .cs file. Unity only
    /// assigns a MonoScript to the class matching the file name; otherwise the
    /// asset serializes a class-identifier fallback instead of a script GUID.
    /// </remarks>
    [BuildConfigurationAuthoring(
        BuildConfigurationRole.PlayerExtensionMarker,
        Purpose = "Selects a project-owned Obfuz build policy that controls Player and HotUpdate obfuscation, run-scoped pass settings, and optional environment-backed secret provisioning.",
        ParameterSource = "ProjectSettings/Obfuz.asset as the vendor baseline, an ObfuzBuildPolicy, the generated Encryption VM, and optional build-environment secret variables.",
        AllowStandaloneCreation = false,
        WiringHint = "Add to a PlayerBuildExtensionSelection, then assign an ObfuzBuildPolicy. Build preflight applies the policy in memory and restores ProjectSettings/Obfuz.asset after the run.")]
    [PlayerBuildExtensionAuthoring(
        ObfuzPlayerBuildExtensionIds.Provider,
        DisplayName = "Obfuz",
        Description = "Applies a run-scoped Obfuz build policy, validates Player and HotUpdate scope plus the Encryption VM, and can provision secret files from environment variables.",
        RequiredEditorTypeName = "Obfuz.Settings.ObfuzSettings")]
    public sealed class ObfuzPlayerBuildExtensionConfiguration :
        PlayerBuildExtensionConfiguration,
        IPlayerBuildExtensionFingerprintContributor
    {
        [Tooltip("Project-owned policy for Player and HotUpdate obfuscation.")]
        [SerializeField] private ObfuzBuildPolicy buildPolicy;

        public override string ProviderId => ObfuzPlayerBuildExtensionIds.Provider;
        public ObfuzBuildPolicy BuildPolicy => buildPolicy;

        public void AppendFingerprint(StringBuilder builder)
        {
            ObfuzIntegrator.AppendPolicyFingerprint(builder, buildPolicy);
        }
    }
}
