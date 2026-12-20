# CycloneGames.InputSystem.Sample

[English](README.md) | 简体中文

`CycloneGames.InputSystem` 的示例包。Package ID 为 `com.cyclone-games.inputsystem.sample`，版本与核心包保持一致。

## 内容

- `Samples/CycloneGames.InputSystem.Sample.asmdef` - 示例 assembly（`autoReferenced: false`）。
- `Samples/SampleScene.unity` - 承载示例组件的可运行 scene。
- `Samples/GameInitializer_Sample.cs` - 初始化、join policy、subscription、spawned player 与 shutdown。
- `Samples/SimplePlayerController.cs` - 接收 command，并持有 player material。
- `Samples/TextAssetInputConfigurationSource.cs` - 基于 `TextAsset` 的有界 `IInputConfigurationSource`。
- `Samples/Generated/InputActions.cs` - 示例配置的 generated constant。
- `Samples/Fixtures/input_config.txt` - 标准 authoring fixture。
- `Samples/Fixtures/input_config_mixed.txt` - 键盘、鼠标与 gamepad 混合 fixture。
- `Samples/Diagnostics/InputSystemSampleLog.cs` - 示例日志 channel 工厂。
- `Samples/README.md` - 安装步骤、工作流、所有权与验证说明。
- `Tests/Editor/` - 使用核心包验证示例 fixture 与 generated constant 的 EditMode 测试。

## 依赖

- `com.cyclone-games.inputsystem`
- `com.cyclone-games.logging`
- `com.cysharp.unitask`
- `com.cysharp.r3`
- `com.unity.inputsystem`

本包不声明可选集成依赖。

## 使用

示例 assembly 名称为 `CycloneGames.InputSystem.Sample`，不自动引用。在消费方 assembly 中显式引用该 assembly，并在 Play Mode 下打开 `Samples/SampleScene.unity`。安装步骤见
[Samples/README.SCH.md](Samples/README.SCH.md)，核心 API 说明见
[InputSystem README](../CycloneGames.InputSystem/README.SCH.md)。
