# CycloneGames.Persistence

English | [简体中文](README.SCH.md)

`CycloneGames.Persistence` provides bounded single-record persistence around an explicit codec and storage provider. It owns record framing, checksum verification, payload limits, save/load/delete orchestration, cancellation, and result classification.

## Features

- One codec and one storage location per `PersistenceStore<T>`.
- Stable `PersistenceCodecId` identity in every record.
- Bounded payload and encoded-record sizes.
- XXH64 record checksum with deterministic record encoding.
- Explicit `Loaded`, `Missing`, `Cancelled`, integrity, format, and I/O results.
- Optional resilience orchestration in `CycloneGames.Persistence.Resilience`.
- No global serializer or filesystem selection.

## Installation and dependencies

| Item | Value |
| --- | --- |
| Package | `com.cyclone-games.persistence` `1.0.0` |
| Unity | `2022.3` |
| Runtime dependency | `com.cyclone-games.hash` `1.0.0` |
| Core assembly | `CycloneGames.Persistence.Core` |
| Resilience assembly | `CycloneGames.Persistence.Resilience` |

Choose a codec package such as VYaml or MessagePack and a storage package such as SystemIO in the application composition root.

## Quick start

The following Runtime composition uses `CycloneGames.Persistence.VYaml` and `CycloneGames.Persistence.SystemIO` in addition to this package:

```csharp
using CycloneGames.Persistence;
using CycloneGames.Persistence.Unity;
using CycloneGames.Persistence.VYaml;
using VYaml.Annotations;

[YamlObject]
public sealed partial class PlayerSettings
{
    public int MasterVolume { get; set; } = 80;
}

var codec = new VYamlPersistenceCodec<PlayerSettings>(
    GeneratedResolver.Instance);

IPersistenceStorage storage =
    UnityPersistentStorage.Create("Settings/player.cgp");

var store = new PersistenceStore<PlayerSettings>(
    storage,
    new PersistenceProfile<PlayerSettings>(
        codec,
        new PersistenceLimits(256 * 1024)));
```

`UnityPersistentStorage.Create` runs on the Unity main thread. The returned storage can then be used by asynchronous store operations.

## Core concepts

| Contract | Responsibility |
| --- | --- |
| `IPersistenceCodec<T>` | Converts one DTO to and from an encoded payload and supplies `CodecId` |
| `IPersistenceStorage` | Reads bounded bytes, writes atomically, and deletes one location |
| `PersistenceProfile<T>` | Binds the codec and configured limits |
| `PersistenceStore<T>` | Frames records and orchestrates save, load, and delete |

The store rejects a record with a different codec id before decoding. A valid checksum proves record integrity, not publisher identity or product trust.

## First workflow

Save and load the current DTO:

```csharp
var settings = new PlayerSettings { MasterVolume = 65 };

PersistenceOperationResult saved = await store.SaveAsync(in settings, cancellationToken);
if (!saved.IsSuccess)
{
    HandlePersistenceFailure(saved);
}

PersistenceLoadResult<PlayerSettings> loaded =
    await store.LoadAsync(cancellationToken);

if (loaded.Status == PersistenceLoadStatus.Loaded)
{
    ApplyPlayerSettings(loaded.Value);
}
```

Product code decides when to save and how to recover from each result. The store does not merge DTOs or maintain a global save slot.

## Lifecycle and limits

- Only one store operation runs at a time for one store instance.
- Cancellation does not rewrite an already committed record.
- The storage provider owns file or platform semantics. The store owns record validity.
- Set `PersistenceLimits` from measured product data, not from the hard maximum.
- Keep format ids stable when serialized field meaning must remain readable.

## Validation

- `CycloneGames.Persistence.Tests.Core`
- `CycloneGames.Persistence.Resilience.Tests`

```powershell
& '.scratch/cyclonegames-quality-review/scripts/run-unity-tests.ps1' -Platform EditMode -AssemblyName 'CycloneGames.Persistence.Tests.Core;CycloneGames.Persistence.Resilience.Tests' -WaveDirectory '.scratch/cyclonegames-quality-review/validation/wave-02/persistence-editmode'
```

## Deep references

- [Runtime reference](Documentation~/RuntimeReference.md)
- [Record format](Documentation~/RecordFormat.md)
- [完整中文 Runtime 参考](Documentation~/RuntimeReference.SCH.md)
- [Record 格式](Documentation~/RecordFormat.SCH.md)
