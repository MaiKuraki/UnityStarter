# CycloneGames.DeviceFeedback.Sample

[English](README.md) | 简体中文

`CycloneGames.DeviceFeedback` 的示例包。包 ID 为
`com.cyclone-games.device-feedback.sample`，版本与核心包一致。

## 内容

- `Samples/CycloneGames.DeviceFeedback.Sample.asmdef`：示例程序集（`autoReferenced: false`）。
- `Samples/MobileVibrationExample/MobileVibrationExample.cs`：驱动预设、自定义振动、模式序列、曲线播放、HapticClip、连续调制与总开关的 UI 示例。
- `Samples/MobileVibrationExample/VibrationExample.unity`：可运行的手机振动示例场景。

## 依赖

- `com.cyclone-games.device-feedback`

本包不声明可选集成依赖。

## 使用

示例程序集保留名称 `CycloneGames.DeviceFeedback.Sample`，且不自动引用。消费程序集需要显式引用它，并在 Play 模式下打开 `Samples/MobileVibrationExample/VibrationExample.unity`。核心 API 说明见 [DeviceFeedback 文档](../CycloneGames.DeviceFeedback/README.SCH.md)。
