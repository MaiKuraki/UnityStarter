# CycloneGames.InputSystem.Sample

[English](README.md) | 简体中文

`CycloneGames.InputSystem` 示例包。包 ID：`com.cyclone-games.inputsystem.sample`。

## 内容

- `Samples/CycloneGames.InputSystem.Sample.asmdef` - 示例程序集（`autoReferenced: false`）。
- `Samples/SampleScene.unity` - 示例场景。
- `Samples/GameInitializer_Sample.cs` - 初始化、join policy、订阅、玩家生成与 shutdown。
- `Samples/SimplePlayerController.cs` - 命令接收与玩家材质持有。
- `Samples/TextAssetInputConfigurationSource.cs` - 基于 `TextAsset` 的 `IInputConfigurationSource`。
- `Samples/Generated/InputActions.cs` - 示例配置的生成常量。
- `Samples/Fixtures/input_config.txt` - 标准 authoring fixture。
- `Samples/Fixtures/input_config_mixed.txt` - 键盘、鼠标与 gamepad fixture。
- `Samples/Diagnostics/InputSystemSampleLog.cs` - 示例日志通道工厂。
- `Samples/README.SCH.md` - 设置与使用说明。
- `Tests/Editor/` - 验证示例 fixture 与生成常量的 EditMode 测试。

## 依赖

- `com.cyclone-games.inputsystem`
- `com.cyclone-games.logging`
- `com.cysharp.unitask`
- `com.cysharp.r3`
- `com.unity.inputsystem`
- `jp.hadashikick.vyaml`

## 使用

显式引用 `CycloneGames.InputSystem.Sample`，并在 Play 模式下打开 `Samples/SampleScene.unity`。设置步骤见 [Samples/README.SCH.md](Samples/README.SCH.md)，核心 API 见 [InputSystem README](../CycloneGames.InputSystem/README.SCH.md)。
