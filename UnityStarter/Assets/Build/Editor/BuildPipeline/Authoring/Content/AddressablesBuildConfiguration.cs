using System;
using System.Collections.Generic;
using UnityEngine;

namespace Build.Pipeline.Editor
{
    [Serializable]
    public sealed class AddressablesPublicationRoot
    {
        [Tooltip("Project-relative Addressables artifact source root. Use this only for custom group build paths outside the active profile roots.")]
        public string sourceDirectory;

        [Tooltip("Single safe folder name used below the target publication directory.")]
        public string destinationFolder = "AdditionalContent";
    }

    [AssetContentProviderAuthoring(
        AddressablesBuildConfiguration.ProviderIdValue,
        "Addressables",
        Description = "Build and publish Unity Addressables content.",
        RequiredEditorTypeName = "UnityEditor.AddressableAssets.Settings.AddressableAssetSettings",
        Order = 100)]
    [BuildConfigurationAuthoring(
        BuildConfigurationRole.StepConfiguration,
        OwnerStepTypeId = "asset-content",
        Purpose = "Configures how Unity Addressables content is built and published for one asset-content invocation.",
        WiringHint = "Assign this asset to an enabled 'asset-content' invocation in a Build Profile.")]
    [CreateAssetMenu(
        menuName = "CycloneGames/Build/Content/Addressables",
        fileName = "AddressablesBuildConfiguration")]
    public sealed class AddressablesBuildConfiguration : AssetContentBuildConfiguration
    {
        public const string ProviderIdValue = "addressables";

        // The default publication layout adds an invocation-id segment and
        // PublicationStagingPathReserve on top of this root; long roots exceed
        // Win32 MAX_PATH in deep checkouts. See BuildPathPolicy path budgets.
        internal const string DefaultBuildOutputBaseDirectory = "Build/Bundles";

        public override string ProviderId => ProviderIdValue;

        [HideInInspector]
        public bool buildRemoteCatalog = false;

        [HideInInspector]
        public bool copyToOutputDirectory = true;

        [Tooltip("Optional PackageVersion for the Addressables content set. Empty uses the build ContentVersion.")]
        public string packageVersionOverride = string.Empty;

        // An empty value selects the invocation-isolated default layout
        // (see DefaultBuildOutputBaseDirectory). The initializer runs at creation only.
        [HideInInspector]
        public string buildOutputDirectory = "Build/Addressables";

        [HideInInspector]
        [Tooltip("Official addressables_content_state.bin from a previous pipeline publication. Used only by Incremental asset-content invocations.")]
        public UnityEngine.Object contentUpdateBaselineAsset;

        [HideInInspector]
        [Tooltip("Portable project-relative path to a previously published addressables_content_state.bin. CI can restore the baseline at this path before invoking the pipeline.")]
        public string contentUpdateBaselinePath = "";

        [HideInInspector]
        [Tooltip("Allow evaluated Addressables profile build paths outside the Unity project. Keep disabled unless the external source is explicitly owned by CI.")]
        public bool allowExternalProfilePublicationSources;

        [HideInInspector]
        public List<AddressablesPublicationRoot> additionalPublicationRoots = new List<AddressablesPublicationRoot>();
    }
}
