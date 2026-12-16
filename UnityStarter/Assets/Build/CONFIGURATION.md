# Configuration Assets

English | [简体中文](CONFIGURATION.SCH.md)

Build configuration assets are persistent `ScriptableObject` assets referenced by
a Build Profile. The Build Profile owns the build recipe; each build node owns
one typed configuration supplied by its registered step or provider.

## Ownership

| Level | Owner | Data |
| --- | --- | --- |
| Build Profile | `BuildProfile` | Product identity, scenes, build recipe, incrementality |
| Step configuration | `BuildRecipeInvocation.configuration` | Provider or step settings |
| Player extension selection | `PlayerBuildExtensionSelection` | Ordered extension markers |
| Vendor settings | `ProjectSettings` or provider-owned assets | Algorithms, keys, package rules, platform settings |

Configuration assets contain selection and policy. Vendor secrets and large rule sets remain in vendor-owned settings.

## Create menu

| Menu | Type | Default asset name |
| --- | --- | --- |
| `CycloneGames/Build/Build Profile` | `BuildProfile` | `BuildProfile` |
| `CycloneGames/Build/Content/Addressables` | `AddressablesBuildConfiguration` | `AddressablesBuildConfiguration` |
| `CycloneGames/Build/Content/YooAsset` | `YooAssetBuildConfiguration` | `YooAssetBuildConfiguration` |
| `CycloneGames/Build/Hot Update/HybridCLR` | `HybridCLRBuildConfiguration` | `HybridCLRBuildConfiguration` |
| `CycloneGames/Build/Hot Update/HybridCLR + Obfuz` | `HybridCLRObfuzBuildConfiguration` | `HybridCLRObfuzBuildConfiguration` |
| `CycloneGames/Build/Atlas/CycloneGames Atlas Pipeline` | `CycloneGamesAtlasPipelineBuildConfiguration` | `CycloneGamesAtlasPipelineBuildConfiguration` |
| `CycloneGames/Build/Obfuz/Build Policy` | `ObfuzBuildPolicy` | `ObfuzBuildPolicy` |
| `CycloneGames/Build/Obfuz/Provisioning Profile` | `ObfuzProvisioningProfile` | `ObfuzProvisioningProfile` |
| `CycloneGames/Build/Validation/Asset Path Audit` | `AssetPathAuditConfiguration` | `AssetPathAuditConfiguration` |
| `CycloneGames/Build/Validation/Data Table` | `DataTableValidationConfiguration` | `DataTableValidationConfiguration` |
| `CycloneGames/Build/Player Extensions/Selection` | `PlayerBuildExtensionSelection` | `PlayerBuildExtensionSelection` |
`VersionInfoData` and `PlayerBuildMetadataData` have no Create menu entry.
They are generated during a Player build; the former restores its previous
asset state afterward, and the latter is removed. Do not author either type
as a configuration asset.

An existing `VersionInfoData` remains valid as a Profile compatibility target.
Selecting it stores its asset path and preserves its bytes and `.meta` around
the build. Its serialized fields are not copied into the generated asset.

`BuildProfile` is the neutral filename used before a build recipe is assigned. Rename
the instance before saving it. Use `Player.asset` for a single starter Profile.
For multiple environments, use `<Environment>_<BuildGoal>`, such as
`Development_FullPlayer.asset` or `Release_UpdateBundle.asset`. Keep the target
platform in `-buildTarget`.

Create the Build Profile first. It is the root asset for product identity and
the build recipe. Step configuration assets participate in a build only after a
build node in that Profile references them.

## Create from an invocation

### Player without extensions

Leave the `player` configuration empty. A null configuration builds a normal Player without extension adapters.

### Required step configuration

1. Select an enabled `asset-content`, `hot-update`, or custom invocation.
2. Click **Create** on the invocation card.
3. Choose a concrete provider when the declared configuration type is abstract.
4. Save the asset below `Assets/`.

The asset is created, validated, and assigned to the invocation in one operation.

### Player extension selection

1. Click **Add optional** on the `player` invocation.
2. Create or select a `PlayerBuildExtensionSelection`.
3. Add provider markers from **Ordered Player Extensions**.
4. Save the profile, selection, marker, and vendor settings.

Extension adapters begin in selection order and dispose in reverse order after `BuildPlayer`.

### Optional DataTable validation

1. Add a `data-table-validation` invocation.
2. Create `DataTableValidationConfiguration` when the default launcher or
   profile does not match the project.
3. Add a `Required` dependency from `asset-content` to the validation invocation.
4. Save the profile and configuration.

Leaving the configuration empty selects the step defaults. The
[DataTable validation guide](Editor/BuildPipeline/Integrations/DataTable/README.md)
owns the default values, launcher resolution, and failure handling.

## Generated Player metadata

`VersionInfoData` owns display, content/package versions, and the complete
build/source provenance projected from `BuildVersionContext` (one canonical
`source*` field set only). Provider payloads and machine identity do not belong
in its serialized fields. The Player step writes a
sibling Runtime asset:

```text
<VersionInfo Directory>/PlayerBuildMetadata.asset
```

The generated asset contains the generic envelope fields `schemaVersion`,
`buildInstanceId`, `buildNumber`, `target`, `scriptingBackend`,
`unityVersion`, and `transientGenerated`, plus an ordered `contributions`
array. Each contribution has `providerId`, `schemaVersion`, and opaque
`payload`.

Build steps register contributions with
`BuildExecutionContext.RegisterBuildMetadataContribution`. The Player
requirement freezes the set before either Runtime asset is installed. Late
contributions fail the build. The same frozen entries are written to the
Result Manifest under `buildMetadata`.

The fixed `PlayerBuildMetadata.asset` filename is a reserved generated path.
If an interrupted build leaves a `transientGenerated` asset there, the next
Player build replaces it. An incompatible authored asset at that path blocks
the build.

## Asset factory contract

`BuildConfigurationAssetFactory` enforces:

- The assigned type derives from `ScriptableObject`.
- The type is concrete and constructible.
- The type is the primary class of a same-named `.cs` file.
- The saved asset contains a resolvable `m_Script` GUID.
- The destination is a project-relative path below `Assets/`.
- The destination folder exists and does not contain an existing asset.
- Validation or assignment failure rolls back the newly created asset.

## Inspector contract

The most specific `[CustomEditor]` owns the layout. Open provider base types
use fallback Editors. A third-party configuration can therefore be edited
without changing the Build package.

| Contract | Inspector |
| --- | --- |
| `HotUpdateBuildConfiguration` | Generic provider fallback |
| `AssetContentBuildConfiguration` | Generic provider fallback |
| `AtlasPipelineBuildConfiguration` | Generic provider fallback |
| `PlayerBuildExtensionConfiguration` | Shared marker Inspector |
| `YooAssetCryptographyConfiguration` | Generic cryptography fallback |
| `HybridCLRBuildConfiguration` | Specialized Inspector plus provider-specific fields |
| `CycloneGamesAtlasPipelineBuildConfiguration` | Atlas mode, package API readiness, project assets, and processing guidance |
| `DataTableValidationConfiguration` | Launcher resolution, profile, timeout, and validation status |

Specialized Editors declare fields they draw. `BuildInspectorSerializedFields` draws every remaining visible serialized field once, including inherited and subclass `[SerializeField]` members. It ignores `[HideInInspector]` and `m_Script`.

Sealed configuration types do not support subclass fallback. Keep closed runtime contracts sealed.

## Configuration asset reference check

Open:

```text
Build > Pipeline > Configuration Assets
```

The window reports one state per asset:

| State | Meaning |
| --- | --- |
| `ROOT` | A Build Profile |
| `WIRED` | Reachable from at least one profile |
| `ORPHAN` | No profile reaches the asset |
| `BROKEN` | Missing or invalid `MonoScript` reference |

The same ownership information appears in each configuration Inspector.

## Add a configuration type

```csharp
[BuildConfigurationAuthoring(
    BuildConfigurationRole.StepConfiguration,
    OwnerStepTypeId = "my-step",
    Purpose = "Configures the my-step invocation.",
    WiringHint = "Assign to an enabled my-step invocation.")]
[CreateAssetMenu(
    menuName = "CycloneGames/Build/Validation/My Step",
    fileName = "MyStepConfiguration")]
public sealed class MyStepConfiguration : ScriptableObject
{
    [SerializeField] private string profile = "default";
}
```

Requirements:

1. The class and `.cs` file names match.
2. The asset type is accepted by the step registration.
3. The step consumes the configuration through `GetConfiguration<T>()`.
4. Invalid or missing configuration fails preflight before Unity state changes.

## Troubleshooting

| Symptom | Action |
| --- | --- |
| `Configuration is required` | Create and assign the declared type |
| Type mismatch | Replace the asset with the provider-specific type |
| `BROKEN` | Recreate the asset after fixing the class/file name |
| `ORPHAN` | Assign the asset to the intended invocation or delete it |
| Save path rejected | Use an existing project-relative directory below `Assets/` |
| Player extension unavailable | Install the package and compile its Editor adapter |
