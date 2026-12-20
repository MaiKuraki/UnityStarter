# CycloneGames.Factory.Sample

English | [简体中文](README.SCH.md)

Sample package for `CycloneGames.Factory`. Package ID: `com.cyclone-games.factory.sample`.

## Contents

- `Samples/CycloneGames.Factory.Samples.asmdef` - base sample assembly (`autoReferenced: false`) for Diagnostics, PureCSharp, PureUnity, and OOPBullet.
- `Samples/Diagnostics/FactorySamplesLog.cs` - sample log channel (`CycloneGames.Factory.Samples` category).
- `Samples/PureCSharp/` - console particle simulation using `ObjectPool`, `IFactory<T>`, and manual frame ticks.
- `Samples/PureUnity/` - `MonoObjectPool`, `MonoFastPool`, and prefab factory examples.
- `Samples/OOPBullet/` - pooled Bullet and BulletSpawner example.
- `Samples/DODBullet/CycloneGames.Factory.Samples.DODBullet.asmdef` - DOD sample assembly (`autoReferenced: false`, gated by `PRESENT_BURST`, `PRESENT_COLLECTIONS`, and `PRESENT_MATHEMATICS`).
- `Samples/DODBullet/` - Simple, Jobs, and NativePool bullet managers with `SampleScene.unity`, `InstancedLit.shader`, and `Mat_IndtancedLit.mat`.

## Dependencies

- `com.cyclone-games.factory`
- `com.cyclone-games.logging`

`Samples/DODBullet` compiles only when `com.unity.burst`, `com.unity.collections`, and `com.unity.mathematics` are installed.

## Usage

Add an explicit reference to `CycloneGames.Factory.Samples` for the base examples, or to `CycloneGames.Factory.Samples.DODBullet` for the DOD examples. `PureCSharp` is a console entry point (`Program.Main`); `PureUnity`, `OOPBullet`, and `DODBullet` provide MonoBehaviour components, with `Samples/DODBullet/SampleScene.unity` wiring the DOD bullet managers. VContainer samples live in [CycloneGames.Factory.Sample.VContainer](../CycloneGames.Factory.Sample.VContainer/README.md). See the [Factory README](../CycloneGames.Factory/README.md) for core API details.
