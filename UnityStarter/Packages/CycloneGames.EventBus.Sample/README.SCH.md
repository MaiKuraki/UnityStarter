# CycloneGames.EventBus.Sample

[English](README.md) | 简体中文

`CycloneGames.EventBus` 示例包。包 ID：`com.cyclone-games.event-bus.sample`。

## 内容

- `Samples/CycloneGames.EventBus.Sample.asmdef` - 运行时示例程序集（`autoReferenced: false`）。
- `Samples/EventBusSampleBootstrap.cs` - 构建 `EventBusContext`、注册容器并发布示例流量的演示组件。
- `Samples/EventBusSampleEvents.cs` - 示例事件类型。
- `Samples/Editor/CycloneGames.EventBus.Sample.Editor.asmdef` - Editor 示例程序集（`autoReferenced: false`）。
- `Samples/Editor/EventBusSampleEditorBridge.cs` - 将活动示例 context 注册到 `EventBusEditorDiagnostics`。

## 依赖

- `com.cyclone-games.event-bus`

## 使用

显式引用 `CycloneGames.EventBus.Sample`。将 `EventBusSampleBootstrap` 挂到场景中的 GameObject，打开 `Tools/CycloneGames/EventBus/Debugger` 并进入 Play 模式。核心 API 见 [EventBus README](../CycloneGames.EventBus/README.SCH.md)。
