using UnityEngine;

namespace Build.Pipeline.Editor
{
    // The step runs the DataTable pipeline check command.
    [BuildConfigurationAuthoring(
        BuildConfigurationRole.StepConfiguration,
        OwnerStepTypeId = "data-table-validation",
        Purpose = "Optional tuning for the Luban/DataTable consistency check that gates Player builds against stale generated tables.",
        ParameterSource = "The DataTable/Luban workbooks, schema and generated outputs; this asset only selects the profile and launcher.",
        WiringHint = "Assign this asset to an enabled 'data-table-validation' invocation, then make 'asset-content' depend on that invocation.")]
    [CreateAssetMenu(
        menuName = "CycloneGames/Build/Validation/Data Table",
        fileName = "DataTableValidationConfiguration")]
    public sealed class DataTableValidationConfiguration : ScriptableObject
    {
        public const string DefaultLauncherRelativePath =
            "../DataTable/Luban/gen_code_bin_to_project_lazyload";

        [Tooltip("Pipeline profile passed to the check command.")]
        public string profile = "client";

        [Tooltip("Launcher path relative to the Unity project root, without the platform extension. Empty resolves DefaultLauncherRelativePath. The step appends .bat on Windows and .sh elsewhere, so one asset works on every platform.")]
        public string launcherRelativePath = string.Empty;

        [Tooltip("Maximum time the check command may run before the step reports failure.")]
        public int timeoutSeconds = 600;
    }
}
