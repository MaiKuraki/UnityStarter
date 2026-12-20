# CycloneGames.Persistence.VYaml

English | [简体中文](README.SCH.md)

`CycloneGames.Persistence.VYaml` provides a UTF-8 YAML `IPersistenceCodec<T>` backed by generated VYaml formatters. The Persistence core owns record framing, checksums, payload limits, and storage.

## Features

- Generated formatter resolution for `[YamlObject]` DTOs.
- Canonical UTF-8 output without BOM and with LF line endings.
- Fixed format id `vyaml-utf8-lf`.
- Fixed resolver order: generated resolver, VYaml standard resolver, Unity resolver.
- Destination-budget enforcement through the core buffer writer.
- No global resolver registry or runtime type-name contract.

## Installation and dependencies

| Item | Value |
| --- | --- |
| Package | `com.cyclone-games.persistence.vyaml` `1.0.0` |
| Unity | `2022.3` |
| Runtime dependency | Persistence `1.0.0` |
| External provider | VYaml Unity package `jp.hadashikick.vyaml` `1.4.0` (installed separately) |
| Assembly | `CycloneGames.Persistence.VYaml` |
| Capability symbol | `CYCLONEGAMES_HAS_VYAML` |

`jp.hadashikick.vyaml` is not a package dependency. Install it separately in `[1.4.0,2.0.0)` together with the matching NuGet assemblies and source generator; Unity then defines `CYCLONEGAMES_HAS_VYAML` through `versionDefines` and compiles the provider and tests. Without it the package resolves but its assemblies are excluded from compilation.

## Quick start

Runtime context:

```csharp
using VYaml.Annotations;

namespace MyGame.Contracts
{
    [YamlObject]
    public sealed partial class AudioSettings
    {
        public float MasterVolume { get; set; } = 1f;
        public bool Muted { get; set; }
    }
}

var codec = new VYamlPersistenceCodec<AudioSettings>(
    GeneratedResolver.Instance);
```

The DTO must be `partial` and carry `[YamlObject]`. Keep it in a namespace that does not shadow `VYaml`.

## Core concepts

The constructor verifies that the supplied resolver contains a formatter for `T`. The codec then resolves each type in this order:

1. the caller's generated resolver;
2. `StandardResolver`;
3. `UnityResolver`.

The public codec has no mutable configuration after construction.

## First workflow

Bind the codec to a store and save the current DTO:

```csharp
IPersistenceStorage storage =
    UnityPersistentStorage.Create("Settings/audio.cgp");

var store = new PersistenceStore<AudioSettings>(
    storage,
    new PersistenceProfile<AudioSettings>(
        codec,
        new PersistenceLimits(256 * 1024)));

var settings = new AudioSettings
{
    MasterVolume = 0.8f,
    Muted = false
};

PersistenceOperationResult saved =
    await store.SaveAsync(in settings, cancellationToken);
PersistenceLoadResult<AudioSettings> loaded =
    await store.LoadAsync(cancellationToken);
```

This example also requires `CycloneGames.Persistence.SystemIO`.

## DTO and AOT rules

- Mark persisted types with `[YamlObject]` and declare them `partial`.
- Rebuild after changing fields so the generated resolver is updated.
- Add the assembly-local `ModuleInitializerAttribute` shim required by this VYaml version.
- Provide a generated or registered formatter for every DTO used in IL2CPP.
- A missing field in YAML receives the type default. Preserve field names when existing records must remain readable.

## Validation

`CycloneGames.Persistence.Tests.VYaml` is an EditMode assembly.

```powershell
& '.scratch/cyclonegames-quality-review/scripts/run-unity-tests.ps1' -Platform EditMode -AssemblyName 'CycloneGames.Persistence.Tests.VYaml' -WaveDirectory '.scratch/cyclonegames-quality-review/validation/wave-02/persistence-vyaml-editmode'
```

## Deep references

- [Codec reference](Documentation~/CodecReference.md)
- [完整中文 Codec 参考](Documentation~/CodecReference.SCH.md)
