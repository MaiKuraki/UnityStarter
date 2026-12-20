# CycloneGames.Settings.Persistence

English | [简体中文](README.SCH.md)

`CycloneGames.Settings.Persistence` connects `SettingsState<T>` to one `PersistenceStore<T>`. It loads a record, validates the decoded value, commits it through a revision check, and saves an isolated state snapshot.

## Features

- Startup load into validated settings state.
- Revision-conflict protection during asynchronous reads.
- Schema validation before commit.
- Isolated snapshots for save operations.
- One active load, save, or delete per `PersistentSettings<T>` instance.
- Explicit persistence, state-commit, cancellation, and observer-warning results.
- Owner-local operation and record-size counters.

## Installation and dependencies

| Item | Value |
| --- | --- |
| Package | `com.cyclone-games.settings.persistence` `1.0.0` |
| Unity | `2022.3` |
| Runtime dependencies | Settings `1.0.0`, Persistence `1.0.0` |
| Assembly | `CycloneGames.Settings.Persistence` |

The application still selects the codec, storage provider, and settings schema.

## Quick start

Runtime composition context. `ProductSettings` and `ProductSettingsSchema` are product-owned implementations of the Settings contracts:

```csharp
var schema = new ProductSettingsSchema();
var state = new SettingsState<ProductSettings>(schema);

IPersistenceCodec<ProductSettings> codec =
    new VYamlPersistenceCodec<ProductSettings>(GeneratedResolver.Instance);

IPersistenceStorage storage =
    UnityPersistentStorage.Create("Settings/product.cgp");

var store = new PersistenceStore<ProductSettings>(
    storage,
    new PersistenceProfile<ProductSettings>(codec));

var settings = new PersistentSettings<ProductSettings>(state, store);
```

The integration owns neither `state` nor `store`. Retain both in the application composition root.

## Core concepts

`PersistentSettings<T>` captures `SettingsState<T>.Revision` before reading. The record is committed only if the revision is unchanged and schema validation succeeds. A newer in-memory state wins over a stale loaded record.

Observer failures occur after commit. They are returned as warnings and do not roll back the authoritative settings state.

## First workflow

Load at startup and save after a user-triggered change:

```csharp
PersistentSettingsLoadResult loaded = await settings.LoadAsync(cancellationToken);

if (loaded.IsMissing)
{
    await settings.SaveAsync(cancellationToken);
}

SettingsUpdateResult update = state.Update(
    (ref ProductSettings candidate) => candidate.Language = selectedLanguage);

if (update.Succeeded)
{
    PersistenceOperationResult saved =
        await settings.SaveAsync(cancellationToken);
}
```

Do not reset runtime state when `DeleteStoredValueAsync` removes the stored record.

## Concurrency and cancellation

- An overlapping operation throws `InvalidOperationException` synchronously.
- Cancellation before commit leaves state unchanged.
- A completed state commit is not reclassified as cancelled.
- Continuations may run on a worker thread. A Unity observer must dispatch its value to the main thread.

## Validation

`CycloneGames.Settings.Persistence.Tests.Core` is the EditMode assembly.

```powershell
& '.scratch/cyclonegames-quality-review/scripts/run-unity-tests.ps1' -Platform EditMode -AssemblyName 'CycloneGames.Settings.Persistence.Tests.Core' -WaveDirectory '.scratch/cyclonegames-quality-review/validation/wave-02/settings-persistence-editmode'
```

## Deep references

- [Integration reference](Documentation~/IntegrationReference.md)
- [完整中文 Integration 参考](Documentation~/IntegrationReference.SCH.md)
