# CycloneGames.Persistence.MessagePack

English | [简体中文](README.SCH.md)

`CycloneGames.Persistence.MessagePack` provides an `IPersistenceCodec<T>` backed by source-generated MessagePack formatters. `CycloneGames.Persistence.Core` retains record framing, checksums, and storage orchestration.

## Features

- Explicit MessagePack keys for persisted DTOs.
- Source-generated AOT formatter support.
- Hash-flooding-resistant resolver configuration.
- No `MessageProcessor` and no compression in the `messagepack-nocompress` profile.
- Configurable depth, buffer size, required-member validation, and nullable-annotation validation.
- Trailing-byte and truncated-payload rejection.

## Installation and dependencies

| Item | Value |
| --- | --- |
| Package | `com.cyclone-games.persistence.messagepack` `1.0.0` |
| Unity | `2022.3` |
| Runtime dependency | Persistence `1.0.0` |
| External provider | MessagePack Unity provider `com.messagepack-csharp.unity` `4.0.0` (installed separately) |
| Assembly | `CycloneGames.Persistence.MessagePack` |
| Capability symbol | `CYCLONEGAMES_HAS_MESSAGEPACK` |

`com.messagepack-csharp.unity` is not a package dependency. Install it separately in `[4.0.0,5.0.0)` together with the matching MessagePack NuGet binaries; Unity then defines `CYCLONEGAMES_HAS_MESSAGEPACK` through `versionDefines` and compiles the provider. Without it the package resolves but its runtime and test assemblies are excluded from compilation. The consumer asmdef must reference `CycloneGames.Persistence.MessagePack`.

## Quick start

Runtime context:

```csharp
using MessagePack;

[MessagePackObject]
public sealed class PlayerPreferences
{
    [Key(0)] public float LookSensitivity { get; set; }
    [Key(1)] public bool InvertY { get; set; }
}

var wireProfile = MessagePackPersistenceProfile.CreateAot(
    "messagepack-nocompress",
    maxDepth: 64,
    maxBufferedMessageSize: 1024 * 1024);

var codec = new MessagePackPersistenceCodec<PlayerPreferences>(wireProfile);
```

Use explicit integer `[Key]` values. Rebuild the project after changing the generated MessagePack contract.

## Core concepts

`MessagePackPersistenceProfile` owns a validated `MessagePackSerializerOptions` instance and the wire id. `MessagePackPersistenceCodec<T>` validates that its buffer limit fits the Persistence hard payload limit and exposes the profile wire id as `CodecId`.

`CreateAot` starts from `MessagePackFormatterFactory.DefaultAot`. Pass only an additional formatter factory when the product owns custom or Unity formatters.

## First workflow

Bind the codec to a persistence store and round trip one record:

```csharp
IPersistenceStorage storage =
    UnityPersistentStorage.Create("Settings/input.cgp");

var store = new PersistenceStore<PlayerPreferences>(
    storage,
    new PersistenceProfile<PlayerPreferences>(
        codec,
        new PersistenceLimits(256 * 1024)));

var value = new PlayerPreferences
{
    LookSensitivity = 0.65f,
    InvertY = false
};

PersistenceOperationResult saved = await store.SaveAsync(in value, cancellationToken);
PersistenceLoadResult<PlayerPreferences> loaded =
    await store.LoadAsync(cancellationToken);
```

This example also requires `CycloneGames.Persistence.SystemIO`.

## Limits and AOT

- The profile depth and buffer limits must be positive.
- The profile buffer limit cannot exceed `PersistenceLimits.HardMaximumPayloadBytes` when the codec is created.
- A persisted DTO needs a generated or explicitly registered formatter in IL2CPP.
- Change the wire id when the encoded DTO contract changes.
- Keep the MessagePack DLL, `SerializerFoundation`, source generator, and Unity package on one release.

## Validation

`CycloneGames.Persistence.Tests.MessagePack` is an EditMode assembly.

```powershell
& '.scratch/cyclonegames-quality-review/scripts/run-unity-tests.ps1' -Platform EditMode -AssemblyName 'CycloneGames.Persistence.Tests.MessagePack' -WaveDirectory '.scratch/cyclonegames-quality-review/validation/wave-02/persistence-messagepack-editmode'
```

## Deep references

- [Codec reference](Documentation~/CodecReference.md)
- [完整中文 Codec 参考](Documentation~/CodecReference.SCH.md)
