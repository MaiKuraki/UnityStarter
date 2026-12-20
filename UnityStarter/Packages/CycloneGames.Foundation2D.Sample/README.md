# CycloneGames.Foundation2D.Sample

English | [简体中文](README.SCH.md)

Sample package for `CycloneGames.Foundation2D`. Package ID: `com.cyclone-games.foundation2d.sample`.

## Contents

- `Samples/Benchmark/Runtime/CycloneGames.Foundation2D.Sample.Runtime.asmdef` - sample runtime assembly (`autoReferenced: false`, gated by `CYCLONEGAMES_FOUNDATION2D_HAS_BURST` and `CYCLONEGAMES_FOUNDATION2D_HAS_COLLECTIONS`).
- `Samples/Benchmark/Runtime/SpriteSequencePerformanceBenchmark.cs` - benchmark harness for baseline, MonoUpdate, and Burst-managed playback.
- `Samples/Benchmark/Runtime/UnityEngineIdentityShim.cs` - Unity object identity adapter.
- `Samples/Benchmark/Runtime/Diagnostics/Foundation2DBenchmarkLog.cs` - benchmark log channel (`CycloneGames.Foundation2D.Benchmark` category).
- `Samples/Benchmark/Editor/CycloneGames.Foundation2D.Sample.Editor.asmdef` - sample editor assembly (`autoReferenced: false`, gated by `CYCLONEGAMES_FOUNDATION2D_HAS_BURST` and `CYCLONEGAMES_FOUNDATION2D_HAS_COLLECTIONS`).
- `Samples/Benchmark/Editor/SpriteSequencePerformanceBenchmarkEditor.cs` - Inspector validation hints.
- `Samples/Benchmark/Editor/UnityEngineIdentityShim.cs` - Unity object identity adapter.

## Dependencies

- `com.cyclone-games.foundation2d`
- `com.cyclone-games.factory`
- `com.cyclone-games.logging`

The sample assemblies compile only when `Unity.Burst` and `Unity.Collections` are installed.

## Usage

Add explicit references to `CycloneGames.Foundation2D.Sample.Runtime` and `CycloneGames.Foundation2D.Sample.Editor`, then add `SpriteSequencePerformanceBenchmark` to a GameObject. Measurement details are in the [Foundation2D README](../CycloneGames.Foundation2D/README.md#benchmarking).
