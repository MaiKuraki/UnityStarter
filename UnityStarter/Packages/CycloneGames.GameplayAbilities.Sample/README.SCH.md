# CycloneGames.GameplayAbilities.Sample

[English](README.md) | 简体中文

`CycloneGames.GameplayAbilities` 的示例包。Package ID 为 `com.cyclone-games.gameplay-abilities.sample`，版本与核心包
保持一致。

## 内容

- `Samples/SampleScene.unity` - 包含 Player、Enemy、输入、战斗日志和已配置示例资产的可运行场景。
- `Samples/Scripts/CycloneGames.GameplayAbilities.Sample.asmdef` - 示例 Runtime assembly，覆盖 Character、Attribute、Ability、Effect、Targeting、Setup Helper 与示例 UI Log Writer。
- `Samples/Editor/CycloneGames.GameplayAbilities.Samples.Editor.asmdef` - 示例 Editor assembly，包含 ASC Holder Inspector 与示例 Tag Bootstrap。
- `Samples/Scripts/Integrate/DI/VContainer/CycloneGames.GameplayAbilities.Sample.Integrations.VContainer.asmdef` - 可选 VContainer 组合 assembly。
- `Samples/Prefabs/`、`Samples/Materials/`、`Samples/ScriptableObjects/` - 示例 Actor、Material，以及 Ability、Effect、Cue、Execution 与 Level Data 资产。
- `Samples/README.md` - 配置步骤、操作方式与脚本阅读顺序。

## 依赖

- `com.cyclone-games.gameplay-abilities`
- `com.cyclone-games.gameplay-tags`
- `com.cyclone-games.logging`
- `com.cysharp.unitask`

VContainer 示例需要 `jp.hadashikick.vcontainer`。

## 使用

在宿主 assembly 中显式引用 `CycloneGames.GameplayAbilities.Sample`，Editor 工具再引用
`CycloneGames.GameplayAbilities.Samples.Editor`。场景操作与脚本阅读顺序见
[Samples/README.SCH.md](Samples/README.SCH.md)，核心 API 见
[GameplayAbilities README](../CycloneGames.GameplayAbilities/README.SCH.md)。
