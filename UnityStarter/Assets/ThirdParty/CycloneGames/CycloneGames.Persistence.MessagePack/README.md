# CycloneGames.Persistence.MessagePack

English | [简体中文](README.SCH.md)

`CycloneGames.Persistence.MessagePack` provides an `IPersistenceCodec<T>` implementation for [CycloneGames.Persistence](../CycloneGames.Persistence/README.md). `MessagePackPersistenceCodec<T>` serializes one DTO through `MessagePackPersistenceProfile`. Persistence Core owns record framing, checksums, payload ceilings, and storage orchestration.

The recommended wire id is `messagepack-nocompress`. The profile uses explicit formatters and does not enable compression or `MessagePackMessageProcessor`.

## Contents

- [Overview](#overview)
- [Assembly and dependencies](#assembly-and-dependencies)
- [Getting started](#getting-started)
- [Public API](#public-api)
- [Construction and limit validation](#construction-and-limit-validation)
- [Serialization and deserialization](#serialization-and-deserialization)
- [Wire identity](#wire-identity)
- [Security policy](#security-policy)
- [AOT and IL2CPP](#aot-and-il2cpp)
- [Tests](#tests)
- [Troubleshooting](#troubleshooting)

## Overview

| Item | Value |
| --- | --- |
| Namespace | `CycloneGames.Persistence.MessagePack` |
| Assembly | `CycloneGames.Persistence.MessagePack` |
| Recommended wire id | `messagepack-nocompress` |
| Contract | `IPersistenceCodec<T>` |
| Wire profile | Uncompressed, no `MessagePackMessageProcessor`, explicit DTO formatters |

The codec owns no file path, no global resolver, and no application state.

## Assembly and dependencies

| Assembly | References | `defineConstraints` | `autoReferenced` |
| --- | --- | --- | --- |
| `CycloneGames.Persistence.MessagePack` | `CycloneGames.Persistence.Core`, `MessagePack.dll` | `CYCLONEGAMES_HAS_MESSAGEPACK` | `false` |
| `CycloneGames.Persistence.Tests.MessagePack` | Core, provider, `MessagePack.dll`, `SerializerFoundation.dll`, `System.Runtime.CompilerServices.Unsafe.dll` | `UNITY_INCLUDE_TESTS`, `CYCLONEGAMES_HAS_MESSAGEPACK` | `false` |

Both asmdefs declare the same `versionDefines` entry: `com.messagepack-csharp.unity` in the range `[4.0.0,5.0.0)` defines `CYCLONEGAMES_HAS_MESSAGEPACK`. Without that package, the provider and tests are excluded from compilation. Do not add the symbol through PlayerSettings.

To activate the provider, install the matching `MessagePack` NuGet DLL, `SerializerFoundation`, and source generator, then install `com.messagepack-csharp.unity`. MessagePack 4.0 annotations are included in `MessagePack.dll`. The consumer asmdef must explicitly reference `CycloneGames.Persistence.MessagePack`.

```mermaid
flowchart LR
    App["Application composition root"] --> Codec["MessagePack provider"]
    Codec --> Core["Persistence.Core"]
    Codec --> Dll["MessagePack.dll"]
    Gate["versionDefines capability symbol"] -.-> Codec
```

## Getting started

The following code belongs in a runtime composition root. The example uses `UnityPersistentStorage`, which requires `CycloneGames.Persistence.SystemIO`.

### Step 1: define the binary contract

```csharp
using MessagePack;

[MessagePackObject]
public sealed class PlayerPreferences
{
    [Key(0)] public float LookSensitivity { get; set; }
    [Key(1)] public bool InvertY { get; set; }
}
```

Use `[MessagePackObject]` with explicit integer `[Key]` values. The MessagePack 4.0 source generator registers a formatter for this type in its generated formatter factory.

### Step 2: create the wire profile

```csharp
MessagePackPersistenceProfile wireProfile = MessagePackPersistenceProfile.CreateAot(
    "messagepack-nocompress",
    maxDepth: 64,
    maxBufferedMessageSize: 1024 * 1024);
```

`CreateAot` starts from `MessagePackFormatterFactory.DefaultAot`, enables hash-flooding protection and strict validation, and excludes `MessageProcessor`. The profile requires positive limits. Creating `MessagePackPersistenceCodec<T>` also requires `MaxBufferedMessageSize` to be at most `PersistenceLimits.HardMaximumPayloadBytes`.

### Step 3: create and bind the codec

```csharp
var codec = new MessagePackPersistenceCodec<PlayerPreferences>(
    wireProfile);

IPersistenceStorage storage =
    UnityPersistentStorage.Create("Settings/input.cgp");

var profile = new PersistenceProfile<PlayerPreferences>(
    codec,
    new PersistenceLimits(256 * 1024));

var store = new PersistenceStore<PlayerPreferences>(storage, profile);
```

### Step 4: save and load

Place this code in an async method that receives `CancellationToken ct`.

```csharp
var preferences = new PlayerPreferences
{
    LookSensitivity = 0.65f,
    InvertY = false
};

PersistenceOperationResult saved = await store.SaveAsync(in preferences, ct);
PersistenceLoadResult<PlayerPreferences> loaded = await store.LoadAsync(ct);

if (loaded.Status == PersistenceLoadStatus.Loaded)
{
    ApplyPreferences(loaded.Value); // Product-owned method.
}
```

## Public API

| Member | Description |
| --- | --- |
| `MessagePackPersistenceCodec(MessagePackPersistenceProfile profile)` | Validates the profile buffer limit against `PersistenceLimits.HardMaximumPayloadBytes`. |
| `CodecId` | The validated `profile.WireId`, converted to `PersistenceCodecId`. |
| `Serialize(in T value, IBufferWriter<byte> destination, in PersistenceWriteContext context)` | Writes to an `IBufferWriter<byte>` and checks cancellation before and after serialization. |
| `Deserialize(ReadOnlyMemory<byte> payload, in PersistenceReadContext context)` | Reads one top-level value and checks cancellation before and after deserialization. |

The codec holds the profile for its lifetime. Use a separate profile and codec when a record needs a different wire contract or resource policy.

## Construction and limit validation

| Option | Value |
| --- | --- |
| `MessagePackPersistenceCodec<T>` profile argument | Must not be null |
| `MessagePackPersistenceProfileSettings` limits | `MaxDepth` and `MaxBufferedMessageSize` must be positive |
| `MaxBufferedMessageSize` and Persistence | Must be at most `PersistenceLimits.HardMaximumPayloadBytes` when the codec is created |

## Serialization and deserialization

| Path | Behavior |
| --- | --- |
| `Serialize` | Writes directly into the core store's `IBufferWriter<byte>`; the codec does not create an intermediate payload array. |
| `Deserialize` | Reads the borrowed `ReadOnlyMemory<byte>` with `MessagePackReader` and checks `BytesRemaining`. |
| Trailing bytes | Throws `InvalidDataException` naming the unread byte count. |
| Truncated payload | The MessagePack reader throws; the store classifies it as `DeserializeFailed`. |

One record carries one top-level MessagePack value. Rejecting trailing bytes catches double encoding and framing errors.

## Wire identity

`messagepack-nocompress` is uncompressed MessagePack with explicit keys. `MessagePackPersistenceProfile` starts from a source-generated `DefaultAot` chain and omits contractless and typeless formatters from the routine path. The codec stores `profile.WireId` in each record. Change the wire id when the encoded contract changes.

`MessagePackPersistenceProfile` belongs to this provider package. Persistence.MessagePack does not depend on DataTable or Networking.

The settings overload is suitable for a hot-update composition root:

```csharp
var settings = new MessagePackPersistenceProfileSettings(
    "messagepack-nocompress",
    maxDepth: 64,
    maxBufferedMessageSize: PersistenceLimits.HardMaximumPayloadBytes,
    validateRequiredMembers: false,
    validateNullableAnnotations: false,
    throwOnLegacyFormatter: false);

MessagePackPersistenceProfile compatibilityProfile =
    MessagePackPersistenceProfile.CreateAot(settings);
```

`MessagePackPersistenceProfile.CreateValidated(wireId, options)` accepts complete external options but still rejects `MessageProcessor`, a resolver without hash-flooding protection, and non-positive limits.

For HybridCLR, keep `CycloneGames.Persistence.MessagePack` in the AOT Player. The hot-update assembly should own DTOs, formatter factories, profile settings, and storage composition while the AOT provider remains the stable codec implementation.

The provider assembly carries `[assembly: Preserve]` and is compiled only while `CYCLONEGAMES_HAS_MESSAGEPACK` is active. The attribute only controls managed-code stripping; it does not register formatters or perform runtime discovery. Before loading or executing the hot-update assembly, read the build output's `AOT.bytes` manifest and load each referenced metadata DLL through `HybridCLR.RuntimeApi.LoadMetadataForAOTAssembly` with the mode required by the target configuration. Keep the provider asmdef out of the hot-update assembly list. For broader external-assembly preservation, use a project-level `link.xml` under `Assets`; Unity 2022.3 does not consume package-local `link.xml` files.

## Security policy

`MessagePackPersistenceProfile` requires a resolver with hash-flooding protection and excludes `MessageProcessor`. Required-member validation, nullable-annotation validation, and legacy-formatter rejection default to enabled and can be configured through settings. `MessagePackPersistenceCodec<T>` separately checks the Persistence hard payload ceiling.

Both codec APIs run synchronously on the calling thread. Allocation depends on the DTO and formatter and should be measured with the shipping configuration.

## AOT and IL2CPP

IL2CPP needs a generated or explicitly registered formatter for every persisted DTO. The profile starts from `DefaultAot`; pass only explicit custom or Unity formatter factories as its additional factory. Verify the shipping DTO set with a Player build using the shipping stripping configuration. Keep the MessagePack NuGet package, `SerializerFoundation`, the source generator, and the Unity packages on one release.

## Tests

`CycloneGames.Persistence.Tests.MessagePack` is an EditMode assembly gated by `UNITY_INCLUDE_TESTS` and `CYCLONEGAMES_HAS_MESSAGEPACK`. `MessagePackPersistenceCodecTests.cs` covers class and struct round trips, profile-derived codec identity, trailing and truncated payloads, null profile rejection, hard-limit rejection, and byte-for-byte equality with the profile's uncompressed wire shape.

## Troubleshooting

| Symptom | Cause | Action |
| --- | --- | --- |
| Provider assembly does not compile | `com.messagepack-csharp.unity` is absent or outside `[4.0.0,5.0.0)` | Install the matching Unity package so `versionDefines` resolves the symbol. |
| Exception during the first serialize or deserialize | The resolver has no formatter for `T` | Add `[MessagePackObject]` and `[Key]` attributes and confirm the MessagePack 4.0 source generator runs. |
| `ArgumentException` in the constructor | The profile buffer limit exceeds the persistence hard limit | Recreate the profile with `maxBufferedMessageSize` at or below `PersistenceLimits.HardMaximumPayloadBytes`. |
| `InvalidDataException` mentioning trailing bytes | The payload contains data after the first value | Check for double encoding or an appended block. |
| Deserialized fields hold wrong values | Key numbers do not match the DTO | Align the DTO key attributes with the serialized data. |
| Missing formatter in an IL2CPP Player | The DTO formatter was not generated, registered, or preserved | Add the MessagePack contract attributes, run the source generator, and verify formatter coverage in the Player build. |
| `RecordFormatMismatch` on load | The record was written with a different codec id | Bind the codec that wrote the record, or write it again with the current profile. |
