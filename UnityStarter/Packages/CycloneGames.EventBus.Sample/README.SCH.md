# CycloneGames.EventBus.Sample

[English](README.md) | 简体中文

`CycloneGames.EventBus` 的示例包。包 ID 为
`com.cyclone-games.event-bus.sample`，版本与核心包一致。

## 内容

- `Samples/CycloneGames.EventBus.Sample.asmdef`：运行时示例程序集（`autoReferenced: false`）。
- `Samples/EventBusSampleBootstrap.cs`：构建 `EventBusContext`、连接每种容器并驱动实时流量与可选故障注入的 Playground 组件。
- `Samples/EventBusSampleEvents.cs`：Playground 使用的示例事件 struct。
- `Samples/Editor/CycloneGames.EventBus.Sample.Editor.asmdef`：Editor 桥接程序集（`autoReferenced: false`）。
- `Samples/Editor/EventBusSampleEditorBridge.cs`：将活动的示例 context 注册到 `EventBusEditorDiagnostics`。

## 依赖

- `com.cyclone-games.event-bus`

本包不声明可选集成依赖。

## 使用

示例程序集保留名称 `CycloneGames.EventBus.Sample` 与 `CycloneGames.EventBus.Sample.Editor`，且不自动引用。消费程序集需要显式引用 `CycloneGames.EventBus.Sample`。把 `EventBusSampleBootstrap` 挂到场景中任意 GameObject，打开 `Tools/CycloneGames/EventBus/Debugger` 并进入 Play 模式。核心 API 说明见 [EventBus 文档](../CycloneGames.EventBus/README.SCH.md)。
