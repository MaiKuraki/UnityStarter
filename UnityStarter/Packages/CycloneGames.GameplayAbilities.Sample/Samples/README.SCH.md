# GameplayAbilities 示例

[English](README.md) | 简体中文

`CycloneGames.GameplayAbilities` 的可运行示例场景与资产：AbilitySystemComponent、Attribute、Tag、Effect、Ability、Cue、Target Actor、Cue Pool 与启动组合。

## 内容

| 内容 | 路径 | 用途 |
| --- | --- | --- |
| 场景 | `SampleScene.unity` | 包含 Player、Enemy、输入、战斗日志与示例资产的场景。 |
| Prefab | `Prefabs/Player.prefab`、`Prefabs/Enemy.prefab` | 带角色与 ASC 组件的示例 Actor。 |
| 材质 | `Materials/` | 示例 Actor 材质。 |
| Ability 与 Effect 资产 | `ScriptableObjects/` | 示例 Ability、Effect、Cue、Execution、DoT、Poison、Purify、Passive、Bounty 与 Level 数据。 |
| Runtime 脚本 | `Scripts/` | Ability、Attribute、Target Actor、Setup、Cue Pool 与 UI Logger 示例。 |
| Editor 脚本 | `Editor/` | 示例 Inspector 支持与 Play Mode 诊断控制。 |
| 预览 | `../Documents~/DemoPreview_1.gif`、`../Documents~/DemoPreview_2.gif` | README 预览图。 |

场景创建一个 `GASRuntimeContext` 并传给每个示例 `AbilitySystemComponent`。示例 `MonoBehaviour` 持有纯 C# ASC。`SampleCombatManager` 负责 context 与 ASC 的销毁、临时 UI log writer 的安装以及逆序 shutdown。

## 快速开始

1. 打开 `UnityStarter/Packages/CycloneGames.GameplayAbilities.Sample/Samples/SampleScene.unity`。
2. 进入 Play Mode。
3. 使用以下操作。

| 输入 | 操作 |
| --- | --- |
| `1` | Player 施放 Fireball。 |
| `2` | Player 施放 Purify，移除有效目标身上的 poison debuff。 |
| `E` | Enemy 施放 Poison Blade。 |
| `F` | 切换 Player 与 Enemy 的运行时诊断面板。 |
| `Space` | 发放 debug experience，触发 attribute 与 level-up 钩子。 |

UI 日志会报告 ability 激活、effect 施加、伤害、debuff 移除与升级事件。按 `F` 显示 `Player [ASC]` 与 `Enemy [ASC]` 面板。

## 运行时诊断浮层

按 `F` 或打开诊断面板时，`SampleCombatManager` 注册 Player 与 Enemy 的 ASC。在 Play Mode 中选择 Actor 的 `AbilitySystemComponentHolder` 会显示 **GAS Runtime Overlay** Inspector 区域。多选两个 Actor 可同时添加、更新或移除它们的 ASC。

自定义浮层配置时，创建 `GASOverlayConfig` 资产（`Create > CycloneGames > GameplayAbilities > Diagnostics > GAS Overlay Config`），在初始化前赋给 `GASDebugOverlay.ActiveConfiguration`，或作为 `configuration` 参数传给 `GASDebugOverlay.Initialize`。`MaxPanels` 默认为 8，范围为 1 到 32。浮层会复制传入的资产。运行时 IMGUI 诊断在 Unity 主线程执行。

## 示例脚本

| 脚本 | 用途 |
| --- | --- |
| `Scripts/AbilitySystemComponentHolder.cs` | 在 `MonoBehaviour` 中持有 C# `AbilitySystemComponent`。 |
| `Editor/AbilitySystemComponentHolderEditor.cs` | 多对象 Play Mode 诊断命令。 |
| `Scripts/Character.cs` | Actor 初始化、Attribute、Passive、Ability、Bounty Effect 与 ASC tick。 |
| `Scripts/CharacterAttributeSet.cs` | Primary、Secondary、Meta Attribute，Clamp、伤害转换、死亡与 Bounty 钩子。 |
| `Scripts/GASSampleTags.cs` | 示例 Tag 常量与运行时 Tag 注册。 |
| `Scripts/SampleCombatManager.cs` | 场景持有的 `GASRuntimeContext`、ASC 初始化、UI log writer 安装与 shutdown。 |
| `Scripts/UILogWriter.cs` | 将有界消息复制到 UI 的示例 `ILogWriter` 装饰器。 |
| `Scripts/Diagnostics/GameplayAbilitiesSampleLog.cs` | Runtime 示例日志通道。 |
| `Editor/Diagnostics/GameplayAbilitiesSampleEditorLog.cs` | Editor 示例日志通道。 |
| `Scripts/Integrate/Setup/GASManualSetup.cs` | 使用宿主提供 `IResourceLocator` 的手动 Cue Manager 启动。 |
| `Scripts/Integrate/Setup/ResourcesResourceLocator.cs` | 基于 `Resources` 的示例 Locator。 |
| `Scripts/Integrate/Setup/GASServerSetup.cs` | 使用 `NullGameplayCueManager` 的 Server/Headless 启动。 |
| `Scripts/Integrate/DI/VContainer/GASLifetimeScope.cs` | 可选 VContainer 组合（需要 `jp.hadashikick.vcontainer`）。 |

### Effect 资产

| 资产 | 用途 |
| --- | --- |
| `ScriptableObjects/GE_BaseAttributes_Hero.asset`、`GE_BaseAttributes_Enemy.asset` | Player 与 Enemy 的初始 Attribute。 |
| `ScriptableObjects/Fireball/GE_Fireball_Impact.asset` | Fireball 的即时伤害。 |
| `ScriptableObjects/DoT/GE_DoT_Burn.asset`、`GE_DoT_Poison.asset` | 周期伤害 Effect。 |
| `ScriptableObjects/GE_Passive_IncreaseDamage_10Percent.asset` | Passive Attribute 修改。 |

### Ability 脚本

示例 Ability 使用 `InstancedPerActor`；示例运行时资产不得使用 `NonInstanced`。`CreateRuntimeInstance()` 基于不可变输入重建每个运行时实例，每个实例调用一次 `InitializeAbility(ability)`。

| 脚本 | 用途 |
| --- | --- |
| `Scripts/GA_Fireball_SO.cs` | Cost、Cooldown、即时伤害、Burn、SetByCaller Magnitude 与目标查找。 |
| `Scripts/GA_PoisonBlade_SO.cs` | 由 Ability 施加 Debuff。 |
| `Scripts/GA_Purify_SO.cs` | 按 Tag 移除有效 Effect，并过滤目标。 |
| `Scripts/GA_ArmorStack_SO.cs` | Stack 行为。 |
| `Scripts/GA_Berserk_SO.cs`、`Scripts/GA_Execute_SO.cs` | Granted Ability 示例。 |
| `Scripts/GA_ShieldOfLight_SO.cs` | 带 Ongoing Requirement 的防御 Buff。 |
| `Scripts/GA_ChainLightning_SO.cs` | 带衰减的多目标 Ability。 |
| `Scripts/GA_Meteor_SO.cs` | Target Actor 与地面选择。 |
| `Scripts/GA_Shockwave_SO.cs` | 带 Faction Tag 过滤的范围伤害。 |

### Targeting 脚本

| 脚本 | 用途 |
| --- | --- |
| `Scripts/AbilityTask_WaitTargetData_SpawnedActor.cs` | 由 AbilityTask 生成并绑定 Target Actor。 |
| `Scripts/GameplayAbilityTargetActor_GroundSelect.cs` | 交互式地面选择。 |
| `Scripts/TargetActor/GameplayAbilityTargetActor_SingleLineTrace.cs` | 单线检测 Targeting。 |
| `Scripts/TargetActor/GameplayAbilityTargetActor_SphereOverlap.cs` | 球体范围 Targeting。 |
| `Scripts/TargetActor/GameplayAbilityTargetActor_ConeTrace.cs` | 锥形检测 Targeting。 |

两个 Setup Helper 的有界 EffectSpec backing-cache 配置：

```csharp
var cacheProfile = new GASRuntimeCacheProfile(
    effectSpecBackingCapacity: 32);

GASRuntimeContext clientContext = GASManualSetup.CreateContext(
    new ResourcesResourceLocator(),
    cuePoolConfig,
    out GameplayCueManager cueManager,
    cacheProfile: cacheProfile);

GASRuntimeContext serverContext = GASServerSetup.CreateContext(
    cacheProfile: cacheProfile);
```

## GameplayTag 布局

示例 Tag 定义在 `Scripts/GASSampleTags.cs`，通过 `[RegisterGameplayTagsFrom]` 注册。

```csharp
"Attribute.Primary.Attack"
"Attribute.Secondary.Health"
"State.Burning"
"Buff.ArmorStack"
"Debuff.Poison"
"Cooldown.Skill.Fireball"
"Ability.Fireball"
"GameplayCue.Fireball.Impact"
"Faction.Player"
"Faction.NPC.Enemy"
```
