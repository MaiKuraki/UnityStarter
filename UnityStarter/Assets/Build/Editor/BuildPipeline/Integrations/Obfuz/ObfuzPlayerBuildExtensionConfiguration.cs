namespace Build.Pipeline.Editor
{
    /// <summary>Selection marker for the Obfuz Player pipeline. Contains no settings.</summary>
    /// <remarks>
    /// Keep this type as the primary class of a same-named .cs file. Unity only
    /// assigns a MonoScript to the class matching the file name; otherwise the
    /// asset serializes a class-identifier fallback instead of a script GUID.
    /// </remarks>
    [BuildConfigurationAuthoring(
        BuildConfigurationRole.PlayerExtension,
        Purpose = "Selects Obfuz for the Player build. Contains no settings.",
        ParameterSource = "ProjectSettings/Obfuz.asset (buildPipelineSettings.enable) and the generated Encryption VM.",
        AllowStandaloneCreation = false,
        WiringHint = "Add to a PlayerBuildConfiguration extension list, then assign that configuration to a BuildData 'player' invocation. Leave the invocation configuration empty when Player obfuscation is not needed.")]
    [PlayerBuildExtensionAuthoring(
        ObfuzPlayerBuildExtensionIds.Provider,
        DisplayName = "Obfuz",
        Description = "Uses the durable Obfuz Player pipeline and validates its generated Encryption VM.",
        RequiredEditorTypeName = "Obfuz.Settings.ObfuzSettings")]
    public sealed class ObfuzPlayerBuildExtensionConfiguration :
        PlayerBuildExtensionConfiguration
    {
        public override string ProviderId => ObfuzPlayerBuildExtensionIds.Provider;
    }
}
