# CycloneGames.Persistence.SystemIO

[English | 简体中文](README.SCH.md)

`CycloneGames.Persistence.SystemIO` implements one-file-per-record persistence storage with System.IO and a Unity persistent-data-path adapter. Bounded reads and atomic replacement are delegated to `CycloneGames.IO`.

## Features

- Fully qualified paths for pure C# hosts.
- Portable relative paths below a trusted root through `CreateSandboxed`.
- Unity `Application.persistentDataPath` binding through `UnityPersistentStorage`.
- Bounded reads, atomic replacement, idempotent deletion, and cancellation.
- Explicit separation between the Unity-free SystemIO assembly and the Unity host assembly.
- No serializer, save-slot, encryption, or retry policy.

## Installation and dependencies

| Item | Value |
| --- | --- |
| Package | `com.cyclone-games.persistence.systemio` `1.0.0` |
| Unity | `2022.3` |
| Runtime dependencies | Persistence `1.0.0`, IO `1.0.0` |
| SystemIO assembly | `CycloneGames.Persistence.SystemIO` |
| Unity assembly | `CycloneGames.Persistence.Unity` |

The SystemIO assembly has `noEngineReferences: true`. The separate Unity assembly resolves `Application.persistentDataPath`.

## Quick start

Runtime context in a Unity host:

```csharp
using CycloneGames.Persistence;
using CycloneGames.Persistence.Unity;

IPersistenceStorage storage =
    UnityPersistentStorage.Create("Settings/audio.cgp");
```

Call `Create` on the Unity main thread. The returned storage holds the resolved path and does not call Unity APIs afterward.

For a pure C# host:

```csharp
using System.IO;
using CycloneGames.Persistence.SystemIO;

var storage = new SystemFilePersistenceStorage(
    Path.GetFullPath("./Data/player.cgp"));
```

The direct constructor accepts only a fully qualified path.

## Core concepts

`SystemFilePersistenceStorage` binds one normalized path to `IPersistenceStorage`. It delegates reads and atomic writes to `SystemFileStore`, converts missing files to `PersistenceStorageReadResult.Missing()`, and treats deletion of an absent entry as success.

`CreateSandboxed` rejects rooted paths, `..` traversal, empty segments, and reserved Windows device names. The check is lexical and does not replace platform-specific protection against symlink or reparse-point replacement.

## First workflow

Bind a portable path and round trip raw bytes:

```csharp
SystemFilePersistenceStorage storage =
    SystemFilePersistenceStorage.CreateSandboxed(
        trustedRootPath,
        "profiles/slot-001.cgp");

await storage.WriteAtomicallyAsync(recordBytes, cancellationToken);

PersistenceStorageReadResult result =
    await storage.ReadAsync(maxByteCount: 256 * 1024, cancellationToken);
```

Create the parent directory before the first write. The provider does not create directories or scan temporary files at startup.

## Lifecycle and limits

- The caller owns the storage and its parent-path policy.
- A successful atomic write is a commit point even if cancellation occurs afterward.
- A failed replacement must leave the previous complete record when the platform supports atomic replacement.
- Temporary `.cyclone-*.tmp` files can remain after abrupt process termination.
- WebGL and unsupported console players must inject a platform save-data adapter.

## Validation

- `CycloneGames.Persistence.Tests.SystemIO`
- `CycloneGames.Persistence.Tests.Unity`

```powershell
& '.scratch/cyclonegames-quality-review/scripts/run-unity-tests.ps1' -Platform EditMode -AssemblyName 'CycloneGames.Persistence.Tests.SystemIO;CycloneGames.Persistence.Tests.Unity' -WaveDirectory '.scratch/cyclonegames-quality-review/validation/wave-02/persistence-systemio-editmode'
```

## Deep references

- [Storage reference](Documentation~/StorageReference.md)
- [完整中文 Storage 参考](Documentation~/StorageReference.SCH.md)
