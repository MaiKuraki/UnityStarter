# CycloneGames.DynamicAtlas.Sample

[English](README.md) | 简体中文

`CycloneGames.DynamicAtlas` 的示例包。包 ID 为
`com.cyclone-games.dynamic-atlas.sample`，版本与核心包一致。

## 内容

- `Samples/CycloneGames.DynamicAtlas.Samples.asmdef`：示例程序集（`autoReferenced: false`）。
- `Samples/DynamicAtlasLeaseSample.cs`：获取并释放一个运行时图集 lease 的组件。
- `Samples/Diagnostics/DynamicAtlasSampleLog.cs`：使用 `CycloneGames.DynamicAtlas` 日志分类的示例日志通道。
- `Samples/README.SCH.md`：设置步骤、工作流与验证。

## 依赖

- `com.cyclone-games.dynamic-atlas`
- `com.cyclone-games.logging`

本包不声明可选集成依赖。

## 使用

示例程序集保留名称 `CycloneGames.DynamicAtlas.Samples`，且不自动引用。消费程序集需要显式引用它。
设置步骤见 [Samples/README.SCH.md](Samples/README.SCH.md)，核心 API 说明见
[动态图集指南](../CycloneGames.DynamicAtlas/Documentation~/DynamicAtlas.SCH.md)。
