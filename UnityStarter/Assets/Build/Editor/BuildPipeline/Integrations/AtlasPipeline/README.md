# CycloneGames Atlas Pipeline Provider

English | [简体中文](README.SCH.md)

The Build module owns the provider-neutral `atlas-pipeline` step. This
integration registers the CycloneGames provider through
`CycloneGamesAtlasPipelineBuildConfiguration`.

The Atlas integration assembly references only `Build.Pipeline.Editor` in its
asmdef. The provider adapter resolves `CycloneGames.AtlasPipeline.Editor`
through reflection.

## Processing modes

| Mode | Behavior |
| --- | --- |
| `Disabled` | No provider lookup, validation, or generation. |
| `ValidateOnly` | Validates provider configuration and manifest drift without writing files. |
| `Generate` | Validates the committed manifest, then generates atlas outputs before dependent steps. |

`Generate` rejects a stale manifest. Run the provider locally after source or
rule changes, then commit the manifest path configured in the project's
`AtlasPipelineSettings` asset.

## Build dependencies

Create `CycloneGamesAtlasPipelineBuildConfiguration` from:

```text
Assets/Create/CycloneGames/Build/Atlas/CycloneGames Atlas Pipeline
```

Assign it to an `atlas-pipeline` invocation. The concrete configuration asset
selects the provider; a build recipe does not store a second provider field.

When Atlas output is collected by YooAsset or Addressables, make the relevant
`asset-content` invocation depend on the Atlas invocation:

```text
atlas -> asset-content -> player
```

When Atlas output is baked directly into the Player, make the Player invocation
depend on Atlas instead. Dependencies use invocation ids, so projects with
multiple content invocations can place Atlas at the exact required position.

The generic `atlas-pipeline` step supports multiple invocations. Use distinct
configuration assets and invocation ids when a project prepares independent
Atlas groups through different providers.

The CycloneGames provider owns one project-wide manifest and therefore permits
one active CycloneGames invocation per run. A second active invocation is
rejected during preflight.

## Project-owned assets

The CycloneGames provider uses these project paths. The defaults are shown;
the settings asset can live anywhere under `Assets/`, and `Manifest Path` and
`Default Rule Folder` are selected in that asset. Paths are stored as GUIDs
with project-relative fallbacks and must remain under `Assets/`.

```text
Settings asset: any path under Assets/ (default: Assets/Editor/AtlasPipeline/AtlasPipelineSettings.asset)
Manifest: Manifest Path (default: Assets/Editor/AtlasPipeline/AtlasPipelineManifest.txt)
Rules: any path under Assets/ (default new-rule folder: Assets/Editor/AtlasPipeline/AtlasRules)
```

Commit the settings asset, manifest, and rule assets. The generated atlas
directory is resolved from `Output Atlas Folder`; ignore that directory in Git.

Settings, rule assets, and the manifest are editor-only. Keep them below an
`Editor` folder; the default root is `Assets/Editor/AtlasPipeline`.

The Build integration does not copy rule or packing settings. The Editor
window, import processor, validation, and build adapter use the same provider
configuration.

## Distribution policy

Atlas textures must have one owner:

| Delivery | Atlas setting | Content provider |
| --- | --- | --- |
| Baked into the Player | `Include In Build` enabled | Do not collect the Atlas output folder |
| Delivered by YooAsset or Addressables | `Include In Build` disabled | Collect the Atlas output folder |

Collecting the output folder while `Include In Build` is enabled bakes the same
textures into both the Player and a content bundle.

## Provider extension

A project can use a different Atlas implementation without changing the Build
core. Implement the provider contract in an Editor assembly:

```csharp
[AtlasPipelineProviderAuthoring("studio-atlas", "Studio Atlas")]
public sealed class StudioAtlasBuildConfiguration :
    AtlasPipelineBuildConfiguration
{
    public override string ProviderId => "studio-atlas";
}

[AtlasPipelineAdapterRegistration(
    "studio-atlas",
    typeof(StudioAtlasBuildConfiguration))]
public sealed class StudioAtlasBuildAdapter : IAtlasPipelineBuildAdapter
{
    public string ProviderId => "studio-atlas";
    public Type ConfigurationType => typeof(StudioAtlasBuildConfiguration);

    public BuildStepRequirements GetRequirements(
        AtlasPipelineBuildRequest request) => BuildStepRequirements.None;

    public IReadOnlyList<string> Validate(AtlasPipelineBuildRequest request) =>
        Array.Empty<string>();

    public void Execute(AtlasPipelineBuildRequest request)
    {
        // Invoke the project's Atlas tool.
    }
}
```

Apply the authoring attribute to the concrete configuration type. Do not apply
it to the abstract base type. Compile both types in Editor-only assemblies; the adapter
assembly must reference the assembly that declares the configuration type.
`RequiredEditorTypeNames` controls package availability in the Build Profile
configuration UI.

Providers that write mutually exclusive absolute output paths may also
implement `IAtlasPipelineBuildOutputClaimProvider`.

## Reflection contract

The CycloneGames adapter resolves:

```text
CycloneGames.AtlasPipeline.AtlasPipeline
```

The required public members are:

```text
ValidateForBuild(bool, ICollection<string>)
ValidateManifestDrift()
RunForBuild(bool)
SettingsAssetPath
ManifestPath
```

The reflection contract is cached for the current domain. A missing package or
incompatible signature fails validation only when the provider is enabled.
`Disabled` remains a no-op.
