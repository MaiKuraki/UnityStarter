# CycloneGames.GameplayAbilities

[English](README.md) | 简体中文

`CycloneGames.GameplayAbilities` 是一套参考 Unreal Engine GAS 的 Unity Gameplay Ability System，覆盖属性驱动的
Ability 激活、Tag 状态拦截、GameplayEffect、Prediction、TargetData 与表现层 Cue。Core 状态模型不依赖
`UnityEngine`，可在 Headless 模拟与 Dedicated Server 构建中运行。

| 项目 | 值 |
| --- | --- |
| 包 | `com.cyclone-games.gameplay-abilities` |
| Unity | 2022.3 或更高 |
| Core 程序集 | `CycloneGames.GameplayAbilities.Core` |
| Runtime 程序集 | `CycloneGames.GameplayAbilities.Runtime` |
| 必需依赖 | DeterministicMath、Hash、GameplayTags、Logging、UniTask |
| 可选集成 | AssetManagement、DataTable、Networking、VContainer |

所有权、池化、预测、分配与线程的详细契约见
[Runtime contracts](Documentation~/RuntimeContracts.SCH.md)。

## 特性

| 领域 | 能力 |
| --- | --- |
| Ability | 可复用 Definition、Per-actor/Per-execution Instance、激活检查、取消、输入边沿与自动 Trigger |
| Attribute | 显式注册、等级缩放、钳制、后处理以及 Source/Target Capture |
| Effect | Instant、Duration、Infinite、Periodic、Modifier、Execution、Stacking、Overflow 与 Removal Tag |
| Tag | Ability 要求、阻塞、取消、免疫、授予状态、Cooldown 与 Cue Identity |
| Prediction | Local Prediction Window、Commit、Rollback、PredictionKey 与有界 Reconciliation Buffer |
| Task 与 Targeting | Delay、Repeat、Tag/Event Wait、TargetActor 与一次性 `TargetData` Lease |
| 表现层 | GameplayCue、可取消异步加载与有界 GameObject Pool |
| Runtime 安全 | Owner Thread 检查、硬容量上限、一次性 Lease 与分配诊断 |

## 安装

通过 Unity Package Manager 安装 `com.cyclone-games.gameplay-abilities`。Package Manager 会解析必需的
CycloneGames 包。可选 Integration 只在对应包已安装，并且应用程序集显式引用 Integration Assembly 时参与编译。

包内包含 `Samples/` 可运行示例。场景、操作方式和脚本阅读顺序见 [Samples](Samples/README.SCH.md)。

## 快速开始

以下示例创建 Health AttributeSet、可复用 Healing Effect、Ability 和单个 `AbilitySystemComponent`。

### 1. 创建 Runtime Context

每个模拟 World 创建一个 Context，并传给所有参与交互的 ASC：

```csharp
using CycloneGames.GameplayAbilities.Runtime;

var context = new GASRuntimeContext(
    authorityMode: GASRuntimeAuthorityMode.Authority,
    threadPolicy: GASRuntimeThreadPolicy.Throw);

var asc = new AbilitySystemComponent(context);
asc.InitAbilityActorInfo(owner: playerModel, avatar: playerGameObject);
```

隔离 Actor、离线玩法与测试仍可使用无参 `AbilitySystemComponent()`。会交换 Effect 的 Actor 应共享一个显式
Context。

### 2. 定义 AttributeSet

Attribute 采用显式注册，不通过 Reflection 扫描 Property：

```csharp
using CycloneGames.GameplayAbilities.Core;
using CycloneGames.GameplayAbilities.Runtime;

public sealed class CombatAttributes : AttributeSet
{
    public GameplayAttribute Health { get; } =
        new GameplayAttribute("Attribute.Vital.Health");

    public GameplayAttribute MaxHealth { get; } =
        new GameplayAttribute("Attribute.Vital.MaxHealth");

    protected override void RegisterAttributes()
    {
        RegisterAttribute(Health);
        RegisterAttribute(MaxHealth);
    }

    public override void PreAttributeChange(
        GameplayAttribute attribute,
        ref GASFixedValue newValue)
    {
        if (attribute == Health)
        {
            newValue = GASFixedValue.Clamp(
                newValue,
                GASFixedValue.Zero,
                MaxHealth.CurrentFixedValue);
        }
    }
}

var attributes = new CombatAttributes();
asc.AddAttributeSet(attributes);
attributes.MaxHealth.SetBaseValue(100f);
attributes.MaxHealth.SetCurrentValue(100f);
attributes.Health.SetBaseValue(50f);
attributes.Health.SetCurrentValue(50f);
```

每个 Attribute Name 必须非空，并在 Set 内唯一。Effect 或 Ability 解析 Attribute 之前，必须先加入对应的 Set。

### 3. 定义 Effect

`GameplayEffect` 是不可变的可复用 Definition：

```csharp
using System.Collections.Generic;

var healEffect = new GameplayEffect(
    name: "GE_Heal",
    durationPolicy: EDurationPolicy.Instant,
    modifiers: new List<ModifierInfo>
    {
        new ModifierInfo(
            "Attribute.Vital.Health",
            EAttributeModifierOperation.Add,
            new ScalableFloat(baseValue: 25f, scalingFactorPerLevel: 5f))
    });
```

| Duration Policy | 行为 |
| --- | --- |
| `Instant` | 立即执行并消费 |
| `HasDuration` | 在正数 Duration 内保持 Active |
| `Infinite` | 持续到显式移除 |

Instant Effect 不能是 Periodic，也不能授予 Ability。

### 4. 实现 Ability

执行 Gameplay 逻辑前调用 `CommitAbility`。每条终止路径都必须调用 `EndAbility` 或 `CancelAbility`：

```csharp
using CycloneGames.GameplayTags.Core;

public sealed class HealAbility : GameplayAbility
{
    private readonly GameplayEffect healEffect;

    public HealAbility(GameplayEffect healEffect)
    {
        this.healEffect = healEffect;

        Initialize(
            name: "GA_Heal",
            instancingPolicy: EGameplayAbilityInstancingPolicy.InstancedPerExecution,
            executionPolicy: EAbilityExecutionPolicy.LocalOnly,
            cost: null,
            cooldown: null,
            abilityTags: new GameplayTagContainer(),
            activationBlockedTags: new GameplayTagContainer(),
            activationRequiredTags: new GameplayTagContainer(),
            cancelAbilitiesWithTag: new GameplayTagContainer(),
            blockAbilitiesWithTag: new GameplayTagContainer());
    }

    public override void ActivateAbility(
        GameplayAbilityActorInfo actorInfo,
        GameplayAbilitySpec spec,
        GameplayAbilityActivationInfo activationInfo)
    {
        if (!CommitAbility(actorInfo, spec).Succeeded)
        {
            EndAbility();
            return;
        }

        ApplyGameplayEffectToOwner(healEffect, spec.Level);
        EndAbility();
    }

    public override GameplayAbility CreateRuntimeInstance()
    {
        return new HealAbility(healEffect);
    }
}
```

### 5. 授予并激活

```csharp
GameplayAbilitySpec spec = asc.GrantAbility(
    new HealAbility(healEffect),
    level: 1);

bool activationStarted = asc.TryActivateAbility(spec);
```

ASC 拥有已授予的 Spec。调用 `ClearAbility(spec)` 撤销授予。Spec 被清除或 ASC 被释放后，不得继续持有。

### 6. 释放

先释放 ASC，再释放共享 Context：

```csharp
asc.Dispose();
context.Dispose();
```

Cue Service 与自定义 Composition Root 的完整释放顺序见
[Runtime contracts](Documentation~/RuntimeContracts.SCH.md)。

## 核心概念

| 类型 | 职责 |
| --- | --- |
| `GASRuntimeContext` | World 级 Composition Root：Authority Role、Service、Registry、Thread Policy 与 Runtime Lease Accounting |
| `AbilitySystemComponent` | 单个 Gameplay Entity 的 Facade：Attribute、Ability、Effect、Tag、Prediction 与 Event |
| `AttributeSet` | 显式注册的数值 Attribute 与 Attribute 级处理 |
| `GameplayAbility` | 不可变 Base Definition 与 Instance 执行状态 |
| `GameplayAbilitySpec` | ASC-local Grant：Handle、Level、激活状态、Definition、Instance 与 Granting Effect |
| `GameplayEffect` | 不可变的可复用 Effect Definition |
| `GameplayEffectSpec` | 单次应用租用的 Effect 数据 |
| `ActiveGameplayEffect` | Target 持有的 Duration 或 Infinite Effect |
| `AbilityTask` | Ability-owned 异步或跨帧工作 |
| `TargetData` | 一次性 Targeting Payload |
| `IGameplayCueManager` | 仅负责表现层的 Cue 边界 |

ASC 是普通 C# 对象，不是 `MonoBehaviour`。Unity Component 可以持有 ASC 并转发生命周期：

```csharp
public sealed class AbilitySystemHost : MonoBehaviour
{
    public AbilitySystemComponent ASC { get; private set; }

    private void Awake()
    {
        ASC = new AbilitySystemComponent();
        ASC.InitAbilityActorInfo(this, gameObject);
    }

    private void Update()
    {
        ASC.Tick(Time.deltaTime, isServer: true);
    }

    private void OnDestroy()
    {
        ASC?.Dispose();
    }
}
```

## Ability 工作流

### 实例化

| Policy | 用途 |
| --- | --- |
| `InstancedPerActor` | 一个 Grant 生命周期内使用一个 Runtime Instance |
| `InstancedPerExecution` | 每次激活创建一个 Runtime Instance |
| `NonInstanced` | 仅用于 Unity-free 的无状态 Core 模拟；Unity Runtime 会拒绝 |

`Initialize` 只校验并发布一次 Ability 配置。Name 上限为 `256`，Aggregate Tag 上限为 `256`，Trigger 上限为
`64`。重复初始化会抛出异常。Runtime 激活状态属于 Instance，不属于共享 Definition。

### 激活检查

`TryActivateAbility` 检查：

- ASC 释放状态、Spec 有效性与 Active State；
- Execution Policy 与 Local Ownership；
- Required/Blocked Ability Tag；
- Source/Target Tag Requirement；
- Blocking 与 Cancellation 关系；
- Cooldown Tag 与 Cost 可支付性；
- 可选 `CanActivate` Override。

`CanActivate` 必须确定性执行，且不能产生外部可见 Side Effect。

### Commit 顺序

`CommitAbility` 执行一次 Preflight，并可能进入补偿路径：

1. 创建 Cost 与 Cooldown Spec。
2. 校验 Definition、Requirement、Cooldown 与可支付性。
3. 应用 Cooldown。
4. 应用 Instant Cost。
5. Cost 被拒绝时移除 Cooldown。
6. 成功后发布 `OnAbilityCommitted`。

Cost Definition 必须是 `Instant`。Cooldown Definition 必须是 `HasDuration` 或 `Infinite`。

### 输入与 Event

把项目输入映射到已授予 Spec，并在模拟 Owner Thread 调用 `TryActivateAbility`、`InputPressed` 或
`InputReleased`。Gameplay Event 使用 `GameplayEventData` 和 Tag Callback。Payload 表达 Gameplay 意图，不携带
Transport 特定对象。

## GameplayEffect 工作流

### Definition、Spec 与 Active Effect

| 类型 | 生命周期 |
| --- | --- |
| `GameplayEffect` | 可复用不可变 Definition |
| `GameplayEffectSpec` | 单次应用；提交前由 Caller 持有 |
| `ActiveGameplayEffect` | Duration 与 Infinite Effect 的 Target-owned State |

创建 Spec，配置 Caller-owned Value，再转移给 Target ASC：

```csharp
GameplayEffectSpec spec =
    GameplayEffectSpec.Create(damageEffect, sourceASC, level: 3);

spec.SetSetByCallerMagnitude(damageTag, 85f);

GameplayEffectApplicationResult result =
    targetASC.ApplyGameplayEffectSpecToSelf(spec);
```

调用 `ApplyGameplayEffectSpecToSelf` 后，Spec 已被消费。不得再次修改、Discard 或提交。Caller-owned Spec 不再
提交时，必须恰好调用一次 `Discard()`。

### Duration

Duration 来源包括：

- Definition 的静态 `Duration`；
- 等级缩放的 `DurationMagnitude`；
- Source 或 Target Attribute Capture；
- SetByCaller Key；
- Caller-owned `GameplayEffectSpec.SetDuration` Override。

`SetDuration` 要求正有限值。`SetDurationRaw` 额外允许 0，并在首个 Tick 到期。显式 Duration Override 优先于
后续 SetByCaller 重算。

### Magnitude

| 来源 | 用途 |
| --- | --- |
| `ScalableFloat` | 基于 Level 的固定输入 |
| `AttributeBased` | 按 Snapshot Policy 捕获 Source 或 Target |
| `SetByCaller` | Caller 为单次应用提供值 |
| `CustomCalculation` | 有界项目计算 |

Modifier Operation 包括 `Add`、`Multiply`、`Division` 与 `Override`。Evaluation Channel 用于相互独立 Modifier
通道的有序聚合。

### Capture 时机

| Policy | Source Capture | Target Capture |
| --- | --- | --- |
| `Snapshot` | Spec 创建时 | Effect 应用时 |
| `NotSnapshot` | 每次求值 | 每次求值 |

Live Capture 读取前会结算 Dirty Attribute。同一帧内先写入的 BaseValue 可被下一次 Tick 前的 Effect 读取。

### Stacking

Effect 可以按 Source 或 Target 聚合，Stack Count 可以 Limited 或 Unlimited。Duration Refresh 可 Reset、
Preserve 或 Extend。Overflow Effect 与 Deny Policy 处理达到 Stack Limit 后的应用。

| Magnitude Policy | 公式 |
| --- | --- |
| `LinearBias` | `(magnitude - 1) * stackCount + 1` |
| `Exponential` | `magnitude ^ stackCount` |

只有需要逐层复合时才使用 `Exponential`。Definition Validator 会拒绝在配置 Stack Limit 前超出 Q32.32 范围的
参数。

## GameplayTags

GameplayTag 为 Activation、Blocking、Cancellation、Immunity、Effect、Cooldown、Event、Cue 与 SetByCaller
提供共享词汇。

```text
Ability.Attack.Primary
Ability.Movement.Dash
Cooldown.Ability.Dash
State.CrowdControl.Stunned
State.Immune.Fire
Effect.Damage.Fire
GameplayCue.Fire.Impact
Data.Damage
Attribute.Vital.Health
```

`CombinedTags` 聚合 Loose Tag 与 Active Effect 授予的 Tag。`CombinedTags` 与 `ImmunityTags` 都是只读 Live View。
Loose Tag 由项目代码持有，每个 `AddLooseGameplayTag` 都需要对应移除路径。Effect-granted Tag 随 Effect 移除。

## AbilityTask 与 Targeting

AbilityTask 覆盖 Delay、Repeat、Tag Wait、Attribute Wait、Gameplay Event Wait、Effect Wait、Confirm/Cancel 与
Targeting。通过 Ability 创建 Task，订阅后激活。

Ability 持有取消与最终释放。Terminal Callback 不持有 Task Teardown。One-shot、Cancellation、Targeting 与 Wait
Task 在项目 Callback 抛出异常时仍通过 Guarded Cleanup 关闭。

```csharp
AbilityTask_WaitDelay task =
    AbilityTask_WaitDelay.WaitDelay(this, 0.5f);

task.OnFinishDelay += HandleFinished;
task.Activate();
```

`ITargetActor.Configure` 是单次 Operation 的 Request/Response 边界，只能调用一次 Completion 或 Cancellation。
`AbilityTask_WaitTargetData` 持有返回的 `TargetData` Lease，并在 `OnValidData` 返回后立即释放。Callback 内复制
需要持久化的数据，不得保留 `TargetData`、Actor Reference 或 Mutable Payload State。

Lease 顺序、失败路径、Target Validation 与 Prediction Metadata 见
[Runtime contracts](Documentation~/RuntimeContracts.SCH.md)。

## GameplayCue

GameplayCue 是表现层 Event，不能决定 Damage、Cost、Cooldown 或 Authority。

| Event | 含义 |
| --- | --- |
| `OnActive` | Persistent Effect 进入 Active |
| `WhileActive` | Persistent 表现处于 Active |
| `Executed` | Instant 或 Periodic Execution 发生 |
| `Removed` | Persistent 表现结束 |

`GameplayCueManager` 支持静态 Cue Address、Runtime Handler、Prediction Rollback、异步加载与有界 GameObject Pool：

```csharp
var cueManager = new GameplayCueManager(poolConfig);
cueManager.Initialize(hostProvidedResourceLocator);

var context = new GASRuntimeContext(cueManager: cueManager);
```

Dedicated Server 与 Headless Test 使用 `NullGameplayCueManager.Instance`。先释放所有 ASC，再释放 Context，最后
释放 Cue Manager。

## Prediction 与 Networking

Execution Policy 决定 Ability 在哪里执行：

| Policy | Runtime |
| --- | --- |
| `LocalOnly` | 只在当前 Runtime 执行 |
| `AuthorityOnly` | 在 Authority Context 执行 |
| `LocalPredicted` | Replica 先执行乐观工作，再由 Authority 执行 |

Prediction Window 通过 `CommitPredictionWindow` 或 `RollbackPredictionWindow` 结束。Commit 保留已接受的本地
工作并清理 Prediction Bookkeeping。Rollback 撤销被追踪的 Effect、Attribute、Task、Cue 与 Ability Activity。

Authority Boundary 必须显式调用：

```csharp
GASAuthorityActivationResult result =
    authorityASC.TryExecuteAuthorityAbility(resolvedLocalSpec);
```

Authentication、Target Ownership、Replay/Rate Limit、Reconnect Policy 与 Transport 属于产品职责。可选
`CycloneGames.GameplayAbilities.Networking` 包提供有界 Wire Contract、Identity Map、State Adapter、
Reconciliation 与 Handshake Validation。

## 组合与生命周期

每个模拟 World 或 Partition 使用一个 `GASRuntimeContext`。Authority 与 Replica Role 在 Context 生命周期内不可变。

| State Mode | 用途 |
| --- | --- |
| `RuntimeOnly` | 默认模式；项目不消费 Core State 时省略 Mirror |
| `MirrorRuntime` | 显式把 Runtime Change 镜像到 `GASAbilitySystemState`，用于诊断和 Checksum |

State Mode 在组合阶段选择，Session 中不得改变所有权。Reconciled Receiver 必须通过项目专用 Parity Test 验证，
才能把 `MirrorRuntime` 视为完整 Core State。

按所有权顺序释放：

1. 停止 Input 与 Inbound Transport Delivery。
2. 结束 Ability 与 Task。
3. Release Caller-owned TargetData 与 Spec。
4. 释放所有 ASC。
5. 释放 Context。
6. 释放 Composition 持有的 Cue 与 Transport Service。

仍有 ASC 注册时，`GASRuntimeContext.Dispose()` 会拒绝执行。

## 性能与内存

稳态路径围绕固定容量、Index Lookup 与可复用 Storage 设计：

- Attribute、Handle 与 Stacking Lookup 使用维护好的 Index；
- ASC 通过可复用 Snapshot 只 Tick 存活的 Spec；
- AbilityTask Iteration 原位压缩 Removed Entry；
- 只有 `GameplayEffectSpec` 复用 Internal Backing Storage；
- Public Runtime Object 是一次性 Lease，不会重新签发；
- `GASTrace` 使用有界 Ring 记录热路径成功 Event，不逐次输出日志。

`GASRuntimeCacheProfile` 控制 `GameplayEffectSpec` Backing Cache：

```csharp
var cacheProfile = new GASRuntimeCacheProfile(
    effectSpecBackingCapacity: 128); // 0..4096；默认 64
```

`GASRuntimeLimits` 控制 Active Effect、Prediction Window、Target、Modifier 与单 Tick Catch-up 等容量。
`MaxPeriodicEffectExecutionsPerTick` 与 `MaxAbilityTaskRepeatExecutionsPerTick` 默认值为 `8`。超出预算的已流逝
工作作为确定性 Backlog 保留。

分配边界、Live View 保证、Hard Limit 与复杂度细节见
[Runtime contracts](Documentation~/RuntimeContracts.SCH.md)。

## 线程

`GASRuntimeContext` 捕获 Owner Managed Thread ID。ASC Mutation、Stable View、Callback、Capacity Reservation 与
Memory Control 使用 Owner-thread Confinement，不使用宽范围 Lock。

| Thread Policy | 行为 |
| --- | --- |
| `Throw` | 立即拒绝跨线程访问 |
| `LogWarning` | 记录日志，并在 Mutation 前拒绝 |
| `Disabled` | 只跳过 ASC Thread-ID Check，不增加 Synchronization |

Unity Object、GameObject Targeting、ScriptableObject Authoring、Cue 与 Pool 只能在 Unity Main Thread 使用。
Network 与 File Callback 必须先转换并验证数据，再进入 Runtime API。

## ScriptableObject 创作

`GameplayAbilitySO`、`GameplayEffectSO`、Execution Calculation Asset、Cue Asset 与 `GASOverlayConfig` 是 Unity
Authoring Bridge。Runtime Rule 仍由 C# Definition 承载。

通过以下菜单创建 Effect：

```text
Assets > Create > CycloneGames > GameplayAbilities > Definitions > Gameplay Effect
```

Effect Inspector 按 Duration、Modifier、Stacking、Tag、Granted Ability、Cue 与 Advanced Policy 分组。
`GameplayEffectSO` 在 Unity Main Thread 创建可复用 Runtime Definition，并在 Validation 或 Deserialization 后清理
缓存。

自定义 `GameplayAbilitySO` 实现 `CreateGameplayAbility()`，使用不可变 Input 构造 Derived Ability，并调用一次
`InitializeAbility`。`CreateRuntimeInstance()` 只重建 Activation State Input。

## Editor 工具

| 菜单 | 用途 |
| --- | --- |
| `Tools/CycloneGames/GameplayAbilities/Debugger` | 检查单个选中 ASC |
| `Tools/CycloneGames/GameplayAbilities/Debugger (Multi-Target)` | 对比多个选中 ASC |
| `Tools/CycloneGames/GameplayAbilities/Trace` | 检查有界 GAS Trace Event |
| `Tools/CycloneGames/GameplayAbilities/Overlay/Select Or Create Config` | 选择或创建 Overlay 配置 |
| `Tools/CycloneGames/GameplayAbilities/Overlay/Toggle In Play Mode` | 为选中 ASC 切换 Diagnostics |

Debugger 使用 Selection 或显式 Refresh，不扫描完整 Scene。可选 Runtime Overlay 只接受显式注册且有界的 ASC
集合，不会自动创建。

## 可选集成

| Package | 用途 |
| --- | --- |
| `CycloneGames.GameplayAbilities.Networking` | 稳定网络协议、Replication、Prediction Control 与 Reconciliation |
| `CycloneGames.GameplayAbilities.Runtime.Integrations.AssetManagement` | 把 AssetManagement Handle 适配为 `IResourceLocator` |
| `CycloneGames.GameplayAbilities.Runtime.Integrations.DataTable` | Attribute Initialization、Level Value、Modifier Factory 与 Magnitude Calculation |
| `CycloneGames.GameplayAbilities.Sample.Integrations.VContainer` | 可选 VContainer Composition Sample |

Runtime 与 Core 不依赖可选 Integration Package。Integration asmdef 使用条件编译，并需要 Application
Composition Assembly 显式引用。

## 平台说明

| 平台 | 包行为 | 项目验证 |
| --- | --- | --- |
| Windows、Linux、macOS | Core 不依赖 Unity；Runtime 使用 Managed Unity API 与 UniTask | Mono/IL2CPP、Profiler 与长 Session 测试 |
| iOS | 显式注册与 ID，不要求 Runtime Code Generation | IL2CPP、Stripping、Memory Warning 与 Suspend/Resume |
| Android | Cache 与 Cue Retention 由 Composition Profile 控制 | Low-memory Tier、Lifecycle 与 Thermal 行为 |
| WebGL | Owner-thread Confinement 适合单线程 Runtime | Transport Adapter、Browser Memory 与 Tab Suspend |
| Dedicated Server | Core 可 Headless 运行；Cue 可使用 Null Manager | Headless Build、Transport、Tick 与 Recovery |
| 未来主机平台 | Core/Runtime 不要求 Unsafe Code 或 Runtime Code Generation | SDK、AOT、Stripping、认证与内存限制 |

## Samples 与验证

从可运行 [Samples](Samples/README.SCH.md) 场景开始，覆盖 Player、Enemy、Fireball、Poison Blade、Purify、
Targeting、Cue Pool 与 Runtime Diagnostics。

包内测试程序集：

```text
CycloneGames.GameplayAbilities.Tests.Editor
CycloneGames.GameplayAbilities.Tests.PlayMode
```

可选 Integration Package 各自包含 EditMode 与 PlayMode Assembly。平台专用 Player Test 仍由项目负责。
