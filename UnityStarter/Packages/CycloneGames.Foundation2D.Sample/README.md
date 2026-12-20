# CycloneGames.Foundation2D.Sample

English | [简体中文](README.SCH.md)

Sample package for `CycloneGames.Foundation2D`. The package ID is
`com.cyclone-games.foundation2d.sample`; its version matches the core package.

## Contents

- `Samples/Benchmark/Runtime/CycloneGames.Foundation2D.Sample.Runtime.asmdef` - sample runtime assembly (`autoReferenced: false`, gated by `CYCLONEGAMES_FOUNDATION2D_HAS_BURST` and `CYCLONEGAMES_FOUNDATION2D_HAS_COLLECTIONS`).
- `Samples/Benchmark/Runtime/SpriteSequencePerformanceBenchmark.cs` - end-to-end baseline, MonoUpdate, and Burst-managed benchmark harness.
- `Samples/Benchmark/Runtime/UnityEngineIdentityShim.cs` - package-local Unity object identity adapter.
- `Samples/Benchmark/Runtime/Diagnostics/Foundation2DBenchmarkLog.cs` - benchmark log channel facade for the `CycloneGames.Foundation2D.Benchmark` category.
- `Samples/Benchmark/Editor/CycloneGames.Foundation2D.Sample.Editor.asmdef` - sample editor assembly (`autoReferenced: false`, gated by `CYCLONEGAMES_FOUNDATION2D_HAS_BURST` and `CYCLONEGAMES_FOUNDATION2D_HAS_COLLECTIONS`).
- `Samples/Benchmark/Editor/SpriteSequencePerformanceBenchmarkEditor.cs` - Inspector validation hints for the benchmark component.
- `Samples/Benchmark/Editor/UnityEngineIdentityShim.cs` - package-local Unity object identity adapter.

## Dependencies

- `com.cyclone-games.foundation2d`
- `com.cyclone-games.factory`
- `com.cyclone-games.logging`

The sample assemblies compile only when `Unity.Burst` and `Unity.Collections` are installed; the
core package provides the optional Burst integration. The sample package declares no optional
integration dependencies.

## Usage

Add explicit references to `CycloneGames.Foundation2D.Sample.Runtime` and
`CycloneGames.Foundation2D.Sample.Editor`, then add `SpriteSequencePerformanceBenchmark` to a
GameObject. The component inspector shows the available validation hints and the Burst manager
assignment. Measurement guidance is documented in the
[Foundation2D README](../CycloneGames.Foundation2D/README.md#benchmarking).
