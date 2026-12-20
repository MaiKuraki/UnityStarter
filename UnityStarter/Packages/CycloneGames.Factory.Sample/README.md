# CycloneGames.Factory.Sample

English | [简体中文](README.SCH.md)

Sample package for `CycloneGames.Factory`. The package ID is
`com.cyclone-games.factory.sample`; its version matches the core package.

## Contents

- `Samples/CycloneGames.Factory.Samples.asmdef` - base sample assembly (`autoReferenced: false`) covering Diagnostics, PureCSharp, PureUnity, and OOPBullet.
- `Samples/Diagnostics/FactorySamplesLog.cs` - sample log channel facade for the `CycloneGames.Factory.Samples` category.
- `Samples/PureCSharp/` - console particle simulation using `ObjectPool`, `IFactory<T>`, and manual frame ticks.
- `Samples/PureUnity/` - `MonoObjectPool`, `MonoFastPool`, and prefab factory examples driven by MonoBehaviours.
- `Samples/OOPBullet/` - pooled Bullet and BulletSpawner MonoBehaviour example.
- `Samples/DODBullet/CycloneGames.Factory.Samples.DODBullet.asmdef` - optional DOD sample assembly (`autoReferenced: false`, gated by `PRESENT_BURST`, `PRESENT_COLLECTIONS`, and `PRESENT_MATHEMATICS`).
- `Samples/DODBullet/` - Simple, Jobs, and NativePool bullet managers with `SampleScene.unity`, `InstancedLit.shader`, and `Mat_IndtancedLit.mat`.

## Dependencies

- `com.cyclone-games.factory`
- `com.cyclone-games.logging`

The base sample assembly needs only the core Factory package and Logging. `Samples/DODBullet` compiles only when `com.unity.burst`, `com.unity.collections`, and `com.unity.mathematics` are installed; the sample package declares no optional integration dependencies.

## Usage

Add explicit references to `CycloneGames.Factory.Samples` for the base examples, or to `CycloneGames.Factory.Samples.DODBullet` when Burst, Collections, and Mathematics are installed. `PureCSharp` is a console entry point (`Program.Main`); `PureUnity`, `OOPBullet`, and `DODBullet` provide MonoBehaviour sample components, with `Samples/DODBullet/SampleScene.unity` wiring the DOD bullet managers. Core API documentation is in the [Factory README](../CycloneGames.Factory/README.md).
