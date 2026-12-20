# CycloneGames.GameplayAbilities.Sample

[English](README.md) | 简体中文

`CycloneGames.GameplayAbilities` 示例包。包 ID：`com.cyclone-games.gameplay-abilities.sample`。

## 内容

- `Samples/SampleScene.unity` - 包含 Player、Enemy、输入、战斗日志与示例资产的可运行场景。
- `Samples/Scripts/CycloneGames.GameplayAbilities.Sample.asmdef` - 示例 runtime 程序集。
- `Samples/Editor/CycloneGames.GameplayAbilities.Samples.Editor.asmdef` - 包含 ASC Holder Inspector 与示例 Tag Bootstrap 的 Editor 示例程序集。
- `Samples/Scripts/Integrate/DI/VContainer/CycloneGames.GameplayAbilities.Sample.Integrations.VContainer.asmdef` - 可选 VContainer 组合程序集。
- `Samples/Prefabs/`、`Samples/Materials/`、`Samples/ScriptableObjects/` - 示例 Actor、Material 与 Ability、Effect、Cue、Execution、Level 资产。
- `Samples/README.SCH.md` - 场景配置、操作方式与脚本说明。

## 依赖

- `com.cyclone-games.gameplay-abilities`
- `com.cyclone-games.gameplay-tags`
- `com.cyclone-games.logging`
- `com.cysharp.unitask`

VContainer 示例需要 `jp.hadashikick.vcontainer`。

## 使用

显式引用 `CycloneGames.GameplayAbilities.Sample`，Editor 工具再引用 `CycloneGames.GameplayAbilities.Samples.Editor`。场景操作见 [Samples/README.SCH.md](Samples/README.SCH.md)，核心 API 见 [GameplayAbilities README](../CycloneGames.GameplayAbilities/README.SCH.md)。
