namespace Build.Pipeline.Editor
{
    /// <summary>Selection marker for the Obfuz Player pipeline. Contains no settings.</summary>
    /// <remarks>
    /// Keep this type as the primary class of a same-named .cs file. Unity only
    /// assigns a MonoScript to the class matching the file name; otherwise the
    /// asset serializes a class-identifier fallback instead of a script GUID.
    /// </remarks>
    [BuildConfigurationAuthoring(
        BuildConfigurationRole.PlayerExtensionMarker,
        Purpose = "Selects Player assembly obfuscation through the persisted Obfuz BuildPipeline integration. Contains no tuning settings.",
        ParameterSource = "ProjectSettings/Obfuz.asset (buildPipelineSettings.enable), assembly rules, and the generated Encryption VM.",
        AllowStandaloneCreation = false,
        WiringHint = "Add to a PlayerBuildExtensionSelection, then assign that selection to a BuildData 'player' invocation. Leave the invocation configuration empty when Player assembly obfuscation is not needed.")]
    [PlayerBuildExtensionAuthoring(
        ObfuzPlayerBuildExtensionIds.Provider,
        DisplayName = "Obfuz",
        Description = "Uses the persisted Obfuz BuildPipeline integration and validates its generated Encryption VM.",
        RequiredEditorTypeName = "Obfuz.Settings.ObfuzSettings")]
    public sealed class ObfuzPlayerBuildExtensionConfiguration :
        PlayerBuildExtensionConfiguration
    {
        public override string ProviderId => ObfuzPlayerBuildExtensionIds.Provider;
    }
}
