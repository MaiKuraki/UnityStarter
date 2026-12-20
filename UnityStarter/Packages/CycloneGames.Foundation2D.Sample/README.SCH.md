# CycloneGames.Foundation2D.Sample

[English](README.md) | 简体中文

`CycloneGames.Foundation2D` 的示例包。Package ID 为 `com.cyclone-games.foundation2d.sample`，版本与核心包保持一致。

## 内容

- `Samples/Benchmark/Runtime/CycloneGames.Foundation2D.Sample.Runtime.asmdef` - 示例 runtime assembly（`autoReferenced: false`，由 `CYCLONEGAMES_FOUNDATION2D_HAS_BURST` 与 `CYCLONEGAMES_FOUNDATION2D_HAS_COLLECTIONS` 门控）。
- `Samples/Benchmark/Runtime/SpriteSequencePerformanceBenchmark.cs` - baseline、MonoUpdate 与 Burst-managed 端到端 benchmark harness。
- `Samples/Benchmark/Runtime/UnityEngineIdentityShim.cs` - 包内 Unity object identity adapter。
- `Samples/Benchmark/Runtime/Diagnostics/Foundation2DBenchmarkLog.cs` - `CycloneGames.Foundation2D.Benchmark` category 的 benchmark log channel facade。
- `Samples/Benchmark/Editor/CycloneGames.Foundation2D.Sample.Editor.asmdef` - 示例 editor assembly（`autoReferenced: false`，由 `CYCLONEGAMES_FOUNDATION2D_HAS_BURST` 与 `CYCLONEGAMES_FOUNDATION2D_HAS_COLLECTIONS` 门控）。
- `Samples/Benchmark/Editor/SpriteSequencePerformanceBenchmarkEditor.cs` - benchmark 组件的 Inspector 校验提示。
- `Samples/Benchmark/Editor/UnityEngineIdentityShim.cs` - 包内 Unity object identity adapter。

## 依赖

- `com.cyclone-games.foundation2d`
- `com.cyclone-games.factory`
- `com.cyclone-games.logging`

示例 assembly 仅在安装 `Unity.Burst` 与 `Unity.Collections` 时参与编译；可选 Burst integration 由核心包提供。示例包不声明可选集成依赖。

## 使用

显式引用 `CycloneGames.Foundation2D.Sample.Runtime` 与 `CycloneGames.Foundation2D.Sample.Editor`，再把 `SpriteSequencePerformanceBenchmark` 添加到 GameObject。组件 Inspector 会显示可用校验提示和 Burst manager 赋值。测量说明见
[Foundation2D README](../CycloneGames.Foundation2D/README.SCH.md#benchmark-方法)。
