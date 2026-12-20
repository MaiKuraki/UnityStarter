# CycloneGames.DynamicAtlas.Sample

English | [简体中文](README.SCH.md)

Sample package for `CycloneGames.DynamicAtlas`. The package ID is
`com.cyclone-games.dynamic-atlas.sample`; its version matches the core package.

## Contents

- `Samples/CycloneGames.DynamicAtlas.Samples.asmdef` - sample assembly (`autoReferenced: false`).
- `Samples/DynamicAtlasLeaseSample.cs` - component that acquires and releases one runtime atlas lease.
- `Samples/Diagnostics/DynamicAtlasSampleLog.cs` - sample log channel using the `CycloneGames.DynamicAtlas` category.
- `Samples/README.md` - setup steps, workflow, and validation.

## Dependencies

- `com.cyclone-games.dynamic-atlas`
- `com.cyclone-games.logging`

The package declares no optional integration dependencies.

## Usage

The sample assembly keeps the name `CycloneGames.DynamicAtlas.Samples` and is not auto-referenced. Add an explicit
reference to it from the consuming assembly. See [Samples/README.md](Samples/README.md) for setup steps and the
[Dynamic Atlas Guide](../CycloneGames.DynamicAtlas/Documentation~/DynamicAtlas.md) for core API details.
