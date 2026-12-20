# CycloneGames.Foundation2D.Sample

[English](README.md) | 简体中文

`CycloneGames.Foundation2D` 示例包。包 ID：`com.cyclone-games.foundation2d.sample`。

## 内容

- `Samples/Benchmark/Runtime/CycloneGames.Foundation2D.Sample.Runtime.asmdef` - 示例 runtime 程序集（`autoReferenced: false`，由 `CYCLONEGAMES_FOUNDATION2D_HAS_BURST` 与 `CYCLONEGAMES_FOUNDATION2D_HAS_COLLECTIONS` 门控）。
- `Samples/Benchmark/Runtime/SpriteSequencePerformanceBenchmark.cs` - 比较 baseline、MonoUpdate 与 Burst-managed 播放的 benchmark harness。
- `Samples/Benchmark/Runtime/UnityEngineIdentityShim.cs` - Unity object identity adapter。
- `Samples/Benchmark/Runtime/Diagnostics/Foundation2DBenchmarkLog.cs` - benchmark 日志通道（category `CycloneGames.Foundation2D.Benchmark`）。
- `Samples/Benchmark/Editor/CycloneGames.Foundation2D.Sample.Editor.asmdef` - 示例 Editor 程序集（`autoReferenced: false`，由 `CYCLONEGAMES_FOUNDATION2D_HAS_BURST` 与 `CYCLONEGAMES_FOUNDATION2D_HAS_COLLECTIONS` 门控）。
- `Samples/Benchmark/Editor/SpriteSequencePerformanceBenchmarkEditor.cs` - Inspector 校验提示。
- `Samples/Benchmark/Editor/UnityEngineIdentityShim.cs` - Unity object identity adapter。

## 依赖

- `com.cyclone-games.foundation2d`
- `com.cyclone-games.factory`
- `com.cyclone-games.logging`

示例程序集仅在安装 `Unity.Burst` 与 `Unity.Collections` 时参与编译。

## 使用

显式引用 `CycloneGames.Foundation2D.Sample.Runtime` 与 `CycloneGames.Foundation2D.Sample.Editor`，再将 `SpriteSequencePerformanceBenchmark` 添加到 GameObject。测量说明见 [Foundation2D README](../CycloneGames.Foundation2D/README.SCH.md#benchmark-方法)。
