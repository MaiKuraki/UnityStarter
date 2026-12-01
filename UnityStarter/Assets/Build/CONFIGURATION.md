# Configuration assets

[简体中文](CONFIGURATION.SCH.md)

Configuration assets are persistent `ScriptableObject` main assets under `Assets/`. A `BuildData` profile selects them through serialized references, and the Inspector, batch-mode entry point and runner read the same references. There is no separate CI-only configuration format.

This guide covers the ownership model, the three authoring paths, creation rules, verification and troubleshooting. For the recipe and runner model, see [README.md](README.md).

## Contents

- [1. Ownership model](#1-ownership-model)
- [2. Path A: a profile with no configuration](#2-path-a-a-profile-with-no-configuration)
- [3. Path B: a required step configuration](#3-path-b-a-required-step-configuration)
- [4. Path C: Player extensions](#4-path-c-player-extensions)
- [5. Creation rules](#5-creation-rules)
- [6. Verify wiring](#6-verify-wiring)
- [7. Add a configuration type](#7-add-a-configuration-type)
- [8. Troubleshooting](#8-troubleshooting)

## 1. Ownership model

| Level | Declared by | Holds | Role |
| --- | --- | --- | --- |
| Profile | `BuildData` | `recipeInvocations` | `Profile` |
| Invocation configuration | `recipeInvocations[i].configuration` | Provider or step settings | `StepConfiguration` |
| Player extension container | `PlayerBuildConfiguration` assigned to `player` | Ordered `extensions` array | `PlayerExtension` |
| Provider marker | `extensions[i]` | Provider id, no tunable fields | `PlayerExtension` |
| Vendor settings | External, for example `ProjectSettings/*.asset` | Vendor parameters | Outside the asset graph |

A profile reaches a configuration through `recipeInvocations[i].configuration`, and a `PlayerBuildConfiguration` reaches its marker through the ordered `extensions` list. The marker selects a provider; its tunable parameters stay in vendor settings.

The reverse ownership graph is derived from serialized object references each time it is inspected. Assets do not store back-references, so moving or deleting an asset cannot leave a stale owner field behind. The walk is bounded to 8 levels, and only types carrying `[BuildConfigurationAuthoring]` are indexed.

`player` is the only built-in step with `ConfigurationRequired = false`. A null configuration builds an unextended Player, and an assigned `PlayerBuildConfiguration` with an empty extension list does the same. Create the container only when at least one extension is needed.

| Built-in step | Configuration | Required | Multiplicity |
| --- | --- | --- | --- |
| `player` | `PlayerBuildConfiguration` | No | Single |
| `asset-content` | `AssetContentBuildConfiguration` subtype | Yes | Multiple |
| `hot-update` | `HotUpdateBuildConfiguration` subtype | Yes | Multiple |
| Custom step | Type declared by `[BuildStepRegistration]` | Declared by the registration | Declared by the registration |

## 2. Path A: a profile with no configuration

For a plain Player build.

1. Choose `Assets/Create/CycloneGames/Build/Build Profile` and save it under a version-controlled directory, for example `Assets/Settings/Build/WindowsRelease.asset`.
2. Open the profile and apply the `Player Only` Quick Setup preset.
3. Leave `Configuration` on the `player` card empty. The card reports `Included / no config`.
4. Click **Save Build Authoring Assets**.
5. Run **Run Saved Recipe** from the Inspector, or pass the profile with `-pipelineProfile` in batch mode.

No configuration assets are created.

## 3. Path B: a required step configuration

For a recipe that includes `asset-content`, `hot-update`, or a custom step whose registration sets `ConfigurationRequired = true`.

1. Apply a Quick Setup preset that includes the step, or add the invocation in **Advanced DAG & CI**. The card reports `Config required`.
2. Click **Create** on that card. When the declared configuration type is abstract, the menu lists concrete providers registered in the Editor; a missing compatible provider leaves the menu item disabled.
3. Pick a version-controlled `.asset` path below `Assets/`. The proposed file name comes from the provider display name.
4. The asset is created and written into `recipeInvocations[i].configuration` in one operation. Fill its provider fields in the Inspector.
5. Save the profile and the new asset.

To reuse an existing asset, drag it into the `Configuration` field; the card then reports `Included`. The advanced invocation list has the same **Create** action with the same validation.

## 4. Path C: Player extensions

For a provider that must wrap the Unity Player build, such as an obfuscation pipeline.

1. On the `player` card, click **Add optional**. This creates a `PlayerBuildConfiguration` and assigns it to the invocation.
2. Open the new asset. Its Inspector shows **Ordered Player Extensions** as a reorderable list; list order is execution order around `BuildPlayer`.
3. Click the list add button and select a provider. Entries whose adapter or package dependency is missing appear as `(Dependency Unavailable)` and are disabled.
4. Pick a version-controlled `.asset` path. The provider marker is created and appended to the list in one operation. `Reference Existing Asset` adds an empty slot for drag-and-drop instead.
5. Read `Real parameters` in the marker Inspector and set the vendor parameters there. The marker has no tunable fields of its own.
6. Save the profile, the container and the marker, and commit all three.

Provider markers declare `AllowStandaloneCreation = false` and carry no `[CreateAssetMenu]`, so they do not appear in the global `Assets/Create` menu and must be created from the extension list. A standalone marker has no effect because no profile reaches it.

To disable extensions without deleting assets, clear the entries from the list. To return to Path A, clear `recipeInvocations[i].configuration` on the `player` card.

## 5. Creation rules

Every Inspector creation path calls `BuildConfigurationAssetFactory.TryCreateAndAssign`, which checks these in order:

| Stage | Rule |
| --- | --- |
| Type | Concrete `ScriptableObject` with a public parameterless constructor |
| MonoScript | `MonoScript.FromScriptableObject` resolves to a source file named `<TypeName>.cs` |
| Path | Project-relative `Assets/.../*.asset`; destination folder exists; no existing asset or file at the path |
| Persistence | `AssetDatabase.CreateAsset` followed by `SaveAssets` |
| YAML check | Saved `.asset` contains a `m_Script` GUID reference and no class-identifier fallback |
| Assignment | The reference is written into the owning serialized property |
| Failure | The created asset is deleted if validation or assignment fails |

The MonoScript rule follows Unity's asset serialization. A `ScriptableObject` type that is not the primary class of a same-named `.cs` file has no dedicated `MonoScript`, and Unity writes a class-identifier fallback instead:

```yaml
# Resolvable
m_Script: {fileID: 11500000, guid: 0123456789abcdef0123456789abcdef, type: 3}
m_EditorClassIdentifier:
```

```yaml
# Rejected by the factory
m_Script: {fileID: 0}
m_EditorClassIdentifier: Assembly:Namespace:TypeName
```

Default file names come from `BuildConfigurationAssetFactory.SuggestAssetName`: non-alphanumeric characters are removed, and `Config` is appended unless the name already ends with `Config` or `Configuration`.

### The authoring contract

Each configuration type declares `[BuildConfigurationAuthoring]`:

| Member | Meaning |
| --- | --- |
| `Role` | `Profile`, `StepConfiguration`, `PlayerExtension`, or `Support` |
| `OwnerStepTypeId` | Step type the configuration belongs to, when applicable |
| `Purpose` | One-sentence description shown in the Inspector |
| `ParameterSource` | Where the real parameters live, when they are vendor-owned |
| `AllowStandaloneCreation` | Whether a global `Assets/Create` entry is allowed |
| `WiringHint` | Instruction shown in the Inspector and the audit window |

Types with `AllowStandaloneCreation = true` expose `[CreateAssetMenu]`. Context-only types set it to `false` and omit the menu attribute. Card actions remain the preferred path because they write the reference in the same step.

## 6. Verify wiring

Every configuration asset shows its title, role, purpose, owner, `Real parameters`, script-reference status, reachable `BuildData` profiles, containers and wiring hint in the Inspector header. Click **Refresh wiring information** after moving or reassigning assets; the snapshot is taken on demand because the graph walk reads serialized project assets.

`Build > Pipeline > Configuration Assets` opens a project-wide list with counts, an `Only orphans and broken script references` filter, and asset selection. It does not modify or delete assets.

| Status | Meaning | Action |
| --- | --- | --- |
| `BROKEN` | The `.asset` has no resolvable `MonoScript` GUID | Move the type into a same-named `.cs` file, then recreate the asset |
| `ROOT` | The asset is a `BuildData` profile | Pass it to the Inspector or `-pipelineProfile` |
| `WIRED` | At least one profile reaches this asset | None |
| `ORPHAN` | No profile reaches this asset | Assign it to a container or profile, or remove the unused asset |

Click **Refresh** after external file changes. The index reads types through `TypeCache.GetTypesWithAttribute<BuildConfigurationAuthoringAttribute>` and assets through `AssetDatabase.FindAssets("t:<TypeName>")`.

## 7. Add a configuration type

Place the type in an Editor assembly, with the file name matching the class name.

A standalone step configuration:

```csharp
using Build.Pipeline.Editor;
using UnityEngine;

namespace Example.Editor
{
    [BuildConfigurationAuthoring(
        BuildConfigurationRole.StepConfiguration,
        OwnerStepTypeId = "example-step",
        Purpose = "Parameters for the example step.",
        ParameterSource = "Fields on this asset.",
        WiringHint = "Assign to an 'example-step' invocation in a BuildData profile.")]
    [CreateAssetMenu(
        menuName = "Example/Build/Example Config",
        fileName = "ExampleConfig")]
    public sealed class ExampleConfig : ScriptableObject
    {
    }
}
```

Save it as `ExampleConfig.cs` and register the owning step with `[BuildStepRegistration("example-step", ConfigurationType = typeof(ExampleConfig), ConfigurationRequired = true)]`.

A context-only Player extension marker:

```csharp
using Build.Pipeline.Editor;
using UnityEngine;

namespace Example.Editor
{
    [BuildConfigurationAuthoring(
        BuildConfigurationRole.PlayerExtension,
        Purpose = "Selects the example Player pipeline.",
        ParameterSource = "Vendor settings.",
        AllowStandaloneCreation = false,
        WiringHint = "Add to a PlayerBuildConfiguration extension list.")]
    [PlayerBuildExtensionAuthoring(
        "example",
        DisplayName = "Example",
        Description = "Wraps the Player build with the example pipeline.",
        RequiredEditorTypeName = "Example.Editor.ExampleSettings")]
    public sealed class ExamplePlayerExtensionConfiguration :
        PlayerBuildExtensionConfiguration
    {
        public override string ProviderId => "example";
    }
}
```

Save it as `ExamplePlayerExtensionConfiguration.cs`, then register the implementation with `[PlayerBuildExtensionAdapterRegistration]` and implement `IPlayerBuildExtensionAdapter`. Add `[PlayerBuildEnvironmentGuardRegistration]` with `IPlayerBuildEnvironmentGuard` when the provider needs environment checks that also apply to builds without the extension selected.

After adding a type, create one asset through the owning card and confirm the audit window reports `WIRED`. `Tests/Editor/BuildConfigurationAuthoringTests.cs` covers type validation, YAML detection, atomic assignment, rollback and reverse-index results.

## 8. Troubleshooting

| Symptom | Cause | Fix |
| --- | --- | --- |
| `Config required` on a card | Required configuration is null | Use **Create** or assign an existing asset |
| `Included / no config` on the `player` card | Valid unextended Player path | No action |
| `has no dedicated MonoScript` | Type is not the primary class of a same-named `.cs` file | Rename or split the file, recompile, retry |
| `resolves to '<path>'` | The resolved script file name differs from the type name | Move the type into `<TypeName>.cs` |
| `Unity saved '<path>' without a resolvable MonoScript reference` | Unity emitted `m_Script: {fileID: 0}` | Fix the source file name; the failed asset is rolled back |
| `BROKEN` in the audit window | An existing `.asset` was created before the fix | Delete it and recreate it through the owning card |
| `ORPHAN` in the audit window | No profile reaches the asset | Assign it to a container or invocation |
| `An asset already exists at '<path>'` | Creation refuses to overwrite | Pick another file name |
| `The destination folder '<dir>' does not exist` | The save path points at a missing folder | Create the folder first |
| `No concrete configuration types are installed` | No registered provider matches the abstract base type | Install and provision the optional integration |
| `(Dependency Unavailable)` in the extension menu | Adapter or vendor Editor API is missing | Install and provision the supported package version |
| `Extension entry N is empty.` | The list contains a null slot | Assign an existing marker or remove the entry |
| `Player extension provider '<id>' is configured more than once.` | Duplicate provider id in the list | Remove the duplicate entry |
| `No authoring registration is available for Player extension provider '<id>'.` | The marker type has no `[PlayerBuildExtensionAuthoring]` | Add the attribute with a matching provider id |
| Audit window shows stale owners | The snapshot is on demand | Click **Refresh** |
