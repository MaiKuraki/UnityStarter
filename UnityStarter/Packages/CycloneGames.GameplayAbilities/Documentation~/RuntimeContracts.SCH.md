# Runtime contracts

[English](RuntimeContracts.md)

组合 `CycloneGames.GameplayAbilities` 时需要保持以下所有权、生命周期、失败处理、Prediction、分配与线程契约。

## 1. Context 与 ASC 所有权

`GASRuntimeContext` 是一个模拟 World 或 Partition 的 Composition Root，拥有：

- 不可变的 `Authority` 或 `Replica` Role；
- Entity ID 与 Process-local Reconciliation ID；
- Definition 与 Attribute Registry；
- Owner-thread Policy；
- Runtime Lease Accounting；
- 有界 `GameplayEffectSpec` Backing Storage；
- 注入的 Cue 与 Service Reference。

`AbilitySystemComponent` 是单个 Gameplay Entity 拥有的普通 C# Facade。会交换 Gameplay State 的 Component 与
Service 应共享一个显式 Context。跨 Context 应用 Effect 会被拒绝。

无参 `AbilitySystemComponent()` 持有私有 Authority Context，只用于隔离 Actor、离线玩法或测试。Replica 必须使用
`GASRuntimeAuthorityMode.Replica` 显式构造 Context。

### State Mode

| Mode | 行为 |
| --- | --- |
| `RuntimeOnly` | 默认模式。项目不消费 Core State 时省略 Core Mirror |
| `MirrorRuntime` | Runtime 保持权威，同时把本地 Ability、Attribute、Effect 与 Modifier Change 镜像到 `GASAbilitySystemState` |

State Mode 在组合阶段选择，Session 中不得改变所有权。当前覆盖不能证明每个 Process-local StateDelta Apply 都会
生成完整 Core Mirror。Reconciled Receiver 需要项目专用 Parity Test。

## 2. Logging

Runtime、Editor、Samples、AssetManagement Integration 与 Logging Test 使用
`CycloneGames.Logging.LogChannel`，Category 为 `CycloneGames.GameplayAbilities`。

| Assembly | Logging Facade |
| --- | --- |
| Runtime | `GameplayAbilitiesLog` |
| Editor | `GameplayAbilitiesEditorLog` |
| AssetManagement Integration | `GameplayAbilitiesAssetManagementLog` |
| Runtime Sample | `GameplayAbilitiesSampleLog` |
| Editor Sample | `GameplayAbilitiesSampleEditorLog` |

每个 Facade 提供 `Category`、`Channel` 与 `Create(ILogWriter)`。实现文件使用 `Log` 表示 ambient static channel，
使用 `_log` 表示显式注入的 instance channel。

`LogRuntime` 初始使用 `NullLogWriter.Instance`。未安装 Backend 时，Diagnostic Call 安全 no-op，也不需要
Scripting Define。产品可在 Composition Root 安装任意 `ILogWriter`。

可选标准 Backend 为独立 Package：

| Package | 职责 |
| --- | --- |
| `com.cyclone-games.logging.pipeline` | `LogPipeline` 处理 |
| `com.cyclone-games.logging.unity` | Unity Bootstrap、Settings 与 Console Integration |

GameplayAbilities 不引用这两个可选 Backend。

生产 Assembly 应持有自己的 Assembly-local Channel：

```csharp
private static readonly LogChannel Log = ProductAbilityLog.Channel;

Log.Warning("Ability activation was rejected.");
Log.Error(exception, "Ability activation failed.");
```

## 3. Ability Runtime Lease

`GameplayAbility.Initialize` 只发布一次配置，并校验：

- 非空且不超过 `256` 字符的 Name；
- 已知 Instancing 与 Execution Policy；
- Aggregate Tag 不超过 `MaxAggregateTagCount = 256`；
- Trigger 不超过 `MaxTriggerCount = 64`；
- 不存在相同 Tag 与 Source 的 Duplicate Trigger。

校验成功后，Tag Input 复制到不可变 `GameplayDefinitionTagSet`，Trigger 被 Snapshot。重复初始化会抛出异常；
`GrantAbility` 拒绝尚未初始化的 Definition。

### Instancing

| Policy | Runtime 行为 |
| --- | --- |
| `InstancedPerActor` | 一个 Instance 持有状态，直到 Grant 被清除 |
| `InstancedPerExecution` | 每次激活租用一个 Instance |
| `NonInstanced` | Core 无状态模拟；Unity Runtime Grant 会拒绝 |

`CreateRuntimeInstance()` 必须返回相同 Runtime Type 的独立 Object。Runtime 从 Definition 复制已封存的 Base
Configuration。Factory 不能捕获生命周期超过 ASC 的 Scene Ownership。

每个 Runtime Ability Instance 都是一次性 Lease。Release 会使 Object 失效并丢弃，不会复用于其他 Grant 或
Activation。

持有可变私有状态的 Derived Ability 应 Override `ResetRuntimeState()`：

```csharp
protected override void ResetRuntimeState()
{
    chargeSeconds = 0f;
    cachedTargetIds.Clear();
}
```

Base Release Path 清除 `Spec`、`AbilitySystemComponent`、`ActorInfo`、Activation Data 与 Task Tracking。
`ResetRuntimeState()` 不得释放共享 Definition Data。`InstancedPerActor` Ability 还必须在每次激活正常结束时
重置 Activation-specific State。

Reset Hook 抛出异常时，Lease 仍会失效，`ReleaseFailures` 记录 Cleanup Failure。该异常属于 Lifecycle Defect。

## 4. Effect 所有权

### 核心类型

| 类型 | 所有权 |
| --- | --- |
| `GameplayEffect` | 可复用不可变 Definition |
| `GameplayEffectSpec` | 单次应用；提交前由 Caller 持有 |
| `GameplayEffectContext` | 只 Attach 到一个 Spec |
| `ActiveGameplayEffect` | 由 Target ASC 持有 |

`GameplayEffectSpec.Create` 返回 Caller-owned Spec。SetByCaller、Dynamic Tag、Context Metadata 与 Reserved
Capacity 只能在提交前配置。

`ApplyGameplayEffectSpecToSelf` 会立即转移所有权。所有成功转移路径，包括拒绝结果，都会消费 Spec。提交后：

- 不得修改 Spec；
- 不得调用 `Discard()`；
- 不得再次提交。

Caller-owned Spec 不再提交时，必须恰好调用一次 `Discard()`。

### Definition 校验

`GameplayEffect` Constructor 在发布前校验完整 Definition：

- 非空 Name；
- 已知 Duration 与 Stacking Policy；
- 有限的 Duration、Period 与 Magnitude；
- 合法 Stack Limit；
- 合法 Modifier Operation、Capture Policy、Calculation 与 SetByCaller Key；
- 非空 Requirement 与 Overflow Entry；
- 兼容的 Granted Ability。

Instant Definition 不能 Periodic 或授予 Ability。Runtime-granted Ability 不能使用 `NonInstanced`。Definition
Collection、Modifier Record 与 Tag Container 会复制到 Runtime Storage。

### Level

Gameplay Level 范围为闭区间 `1..65535`，上限为 `GASRuntimeDataContract.MaxGameplayLevel`。Helper 参数 `-1`
表示“继承当前 Ability Level”，并在创建 Spec 前解析。

### Context 所有权

基础 `GameplayEffectContext` 携带 `Instigator`、`AbilityInstance` 与 `PredictionKey`。Targeting 保留在
`AbilityTask` 与 `TargetData`。

Context Attach 到 Spec 后，只有该 Spec 可以更新 Prediction State 或释放 Context。Caller Mutation、Reset 与
Dispose 会抛出异常。Derived Context 可 Override `ResetCustomState()`，但只能清理自身 Mutable Field。

多个 Spec 不得共享一个 Context。Cue Callback 不得保留 Context。

### 应用结果

| 分组 | Code |
| --- | --- |
| 成功 | `Applied`、`Executed`、`Stacked` |
| 非法输入或 Context | `InvalidSpec`、`InvalidDefinition`、`RuntimeContextMismatch` |
| State 或重入拒绝 | `StateResyncRequired`、`ReentrantMutationRejected` |
| Rule 拒绝 | `BlockedByImmunity`、`MissingRequiredTags`、`BlockedByForbiddenTags`、`BlockedByCustomRequirement` |
| 容量或 Prediction 拒绝 | `ActiveEffectLimitReached`、`PredictionLimitReached`、`PredictionUnsupported`、`GrantedAbilityLimitReached` |
| Execution 或 Commit Failure | `ExecutionFailed`、`DurationCommitFailed` |

`CanApplyGameplayEffectSpec` 用于 Preflight，但不能证明项目 Callback 不会抛出异常。Preflight 中调用的 Custom
Application Requirement 必须为 Pure Function，因为它可能执行多次。

### Failure Atomicity

Effect Application 对 Framework-owned ASC State 提供失败原子性：

- Validation 与 Capacity Failure 在 Mutation 前发生；
- Instant Execution 会 Snapshot 涉及的 Attribute，Execution 或 Attribute Hook 抛出异常时恢复；
- 首次插入 Duration Effect 失败时，先移除 Index、Core State、Granted Ability、Tag 与 Modifier Link，再使 Lease
  失效；
- Removal-tag 处理与 Cue Dispatch 只在对应 Operation 提交后执行。

Stacking 与 Overflow 按顺序应用 Child Operation。已经提交的 Child 不会因后续 Stacking 工作失败而撤销。项目
Callback、Calculation、Observer、Log、Network Send 与外部 Service 不在事务边界内。

### Non-reentrant Phase

Effect Mutation Transaction 与 Active-effect Iteration 不可重入。嵌套 Apply、Remove、Update、Reconciliation
Apply、`Tick`、ASC Dispose 或 Ability End 会按照 API 的 Result、`false` 或 `InvalidOperationException` 拒绝。

重入 `ApplyGameplayEffectSpecToSelf` 在 Ownership Transfer 成功后会消费 Caller-owned Spec，然后返回
`ReentrantMutationRejected`。无关工作应排入后续 Owner-thread Phase。

## 5. GameplayEffectSpec View

`DynamicGrantedTags` 与 `DynamicAssetTags` 返回 `GameplayEffectSpecTagView`。每次访问都会校验来源 Lease
Generation；Mutation 还要求 Caller Ownership。

Spec 被消费或 Discard 后，已捕获 View 会抛出异常。View 不拥有或延长 Backing Storage。

`ModifierMagnitudes`、`ModifierMagnitudeRawValues` 与 `TargetAttributes` 是 Borrowed `ReadOnlySpan<T>` View。
提交或 Discard Spec 前应复制所需值。

## 6. AbilityTask 与 TargetData Lease

每个 AbilityTask 只对应一个 Lease。Terminal Cleanup 在结束或登记 Task 前比较捕获的内部 Generation。Released
Task 会被丢弃，不会用于后续 Operation。

One-shot、Cancellation、Delay、Repeat、Tag、Attribute、Event、Effect、Ability-wait 与 Target-data Task 会在
调用项目代码前记录 Terminal Ownership。`AbilityTask_WaitTargetData` 嵌套 TargetData Release 与 Task Teardown，
确保任一步抛出异常时仍尝试 `EndTask`。

### TargetData 边界

`ITargetActor.Configure(ability, onTargetDataReady, onCancelled)` 是单次 Operation 的 Request/Response 边界。
每次已配置 Operation 必须恰好调用一次 Completion 或 Cancellation。

Completion 会把一个 `TargetData` Lease 恰好转移一次给 Task。TargetActor 转移后不得保留、Release、复用或再次
发布 Lease。Cancellation 不转移 Lease。

`AbilityTask_WaitTargetData` 持有转移后的 Lease，并在 `OnValidData` 返回后调用 `TargetData.Release()`。Callback
内复制需要持久化的数据：

```csharp
task.OnValidData = data =>
{
    var actors = (GameplayAbilityTargetData_ActorArray)data;
    for (int i = 0; i < actors.ActorCount; i++)
    {
        stableTargetIds.Add(targetIdResolver(actors.GetActor(i)));
    }
};
```

每个 `TargetData` 都是 One-shot。Stale Reference 不会在后续 Operation 中重新有效。Target Array 受
`MaxTargetsPerTargetData` 限制。

`TryValidateTargetData` 校验 Owning ASC、Spec 与 Prediction 关系、Target Count、Object Lifetime、有限坐标与
Caller Range。Local TargetData 不参与序列化。

## 7. GameplayCue 与 Pool 契约

### Committed Observation

Effect Mutation 提交后，`AbilitySystemComponent.OnGameplayCueCommitted` 发布 readonly
`GameplayCueCommitted` Value。

Instant Cue 的 Reconciliation ID 为 `0`。`OnActive`、`Removed` 与 Periodic `Executed` 使用 Active Effect 的正数
Process-local Reconciliation ID。

每个 Observer 有独立 Exception Boundary。单个失败会记录日志，不能撤销 Effect，也不能阻止后续 Observer。该
Callback 不是 Transport 或 Global Event Bus。

### Cue Manager

`GameplayCueManager` 支持：

- 静态 Cue Address 与 Runtime Handler；
- Persistent Instance Tracking；
- Prediction Commit 与 Rollback；
- 多 Caller 共享的异步加载；
- 有界 GameObject Pool。

每次 Await 后，Manager 都重新校验 Registration、Target Lifetime、Cue State、Cancellation 与 Lease Ownership。
过期或非法结果不会发布。

### Pool 边界

`GameObjectPoolManager.PoolConfig` 限制：

- Asset Pool；
- 全局 Active Lease；
- 单 Pool Active Lease；
- 单 Pool Retained Instance；
- 全局 Retained Instance；
- Minimum Retention 与 Idle Expiration。

不同 Asset Key 可以并发 Prewarm。每个 Asset Pool 只允许一个 In-flight Prewarm。Await 前会预留全局 Retained
Budget，防止并发 Prewarm 共同超额。

`GetAsync`、`PrewarmPoolAsync` 与 Shared Handle Load 从 Unity Main Thread 进入。Cancellation Cleanup 会在修改
Pool Accounting 前，使用未取消 Token 切回 Main Thread。

### GameObjectLease

`GameObjectLease` 记录 Owner、Instance ID、Raw Instance 与 Generation。Release 只接受完全匹配的 Outstanding
Tuple，拒绝 Foreign-manager、Duplicate 与 Stale-generation Return。

`IsValid` 只表示结构上已签发。每次 `Instance` 访问执行平均 `O(1)` Manager Lookup，并校验：

- Unity Main-thread Affinity；
- Shutdown State；
- Owner Identity；
- 非零 Instance 与 Generation；
- 精确 Active Lease Tuple；
- Unity Object Liveness。

返回的 `GameObject` 只在 Lease Outstanding 时属于 Borrowed Reference。单独缓存的 Raw Reference 无法被 Lease
撤销，Consumer 必须在 Lease Boundary 丢弃。

### Persistent Cue Occurrence

Persistent Occurrence 按 Target 与 Cue Tag 引用计数。首个 Occurrence 创建一个 Tracked Instance，后续 Occurrence
共享该 Instance。最后一个 Occurrence 移除后才释放表现。

Prediction Commit 会把匹配 Occurrence 标记为 Committed。Rollback 只移除携带相同 PredictionKey 的 Provisional
Occurrence。

## 8. Prediction 与 Reconciliation

### Local Prediction

Prediction Record、Key、Rollback Snapshot 与 Closure Ordering 是 Local Runtime Mechanism，使用 Simulation
Frame，而不是 Unity Render-frame Identity。Capacity Limit 显式配置。

Mutation 前，Predicted Effect 会拒绝：

- Ambiguous Stacking；
- 重叠 Attribute Ownership；
- 不支持的 Custom Execution；
- 耗尽的 Prediction Budget。

Prediction Window 通过 `CommitPredictionWindow` 或 `RollbackPredictionWindow` 结束。

### Authority Boundary

`TryExecuteAuthorityAbility` 要求：

- Authoritative Context；
- 该 ASC 拥有并注册的准确 Live Spec；
- `AuthorityOnly` 或 `LocalPredicted` Execution Policy。

Boundary 会拒绝 Active 或不可用 Ability，遵守 Mutation/Resync Guard，返回 Authoritative State Version，不分配
Operation Object，也不发送 Packet。

Authentication、Permission、Replay/Rate Check、Connection Ownership 与 Owner-thread Marshaling 属于 Endpoint
职责。

### Process-local State Buffer

`GASAbilitySystemStateDeltaBuffer` 与 `GASAbilitySystemFullStateBuffer` 包含 Counted Array、Local Identity 与
Runtime Reference。它们是 Process-local Bridge Structure，禁止直接序列化。

`PreparePendingStateDeltaNonAlloc` 与 `CommitPreparedStateDelta` 对 Pending-change Tracker 执行 Prepare、
Copy-or-encode 与 Commit：

```csharp
authorityASC.PreparePendingStateDeltaNonAlloc(delta);

bool encoded = EncodeIntoProductOwnedWireBuffer(delta);
if (encoded && !authorityASC.CommitPreparedStateDelta(delta))
{
    // Source state changed; pending changes remain dirty.
}
```

Encode 被拒绝或抛出异常时，Pending Change 保留给后续 Capture。Application 或 Checksum Failure 会进入
Resync-required Mode。

不得在同一个 Reconciled ASC 中混入会改变 Replicated State 的 `LocalOnly` Mutation。Checksum Conflict 需要显式
Baseline Resync。

## 9. Runtime Memory

每个 `GASRuntimeContext` 统计七组 Public Runtime Object：

- `GameplayEffectSpec`；
- `ActiveGameplayEffect`；
- `GameplayEffectContext`；
- `GameplayAbilitySpec`；
- Runtime `GameplayAbility`；
- `AbilityTask`；
- `TargetData`。

每次 Acquisition 都创建新的 Public Object。Release 使其永久失效并丢弃。任何 Public Type 都不会重新签发。

只有 `GameplayEffectSpec` 使用可复用 Internal Storage。Release 清理敏感字段与 Mutable Field 后，Backing
Record 才能进入 Context 有界 Cache。

```csharp
var cacheProfile = new GASRuntimeCacheProfile(
    effectSpecBackingCapacity: 128); // 0..4096；默认 64

using var context = new GASRuntimeContext(
    cacheProfile: cacheProfile);

GASRuntimeCacheStatistics cache = context.GetCacheStatistics();
context.TrimCaches();
```

| API | 数据 |
| --- | --- |
| `GetCacheStatistics()` | `Retained`、`Capacity`、`Hits`、`Misses`、`Discards` |
| `GetMemoryStatistics()` | 七组 Lease 与 `OutstandingLeases` |
| `GASRuntimeLeaseStatistics` | `Active`、`PeakActive`、`Acquisitions`、`InvalidReleases`、`ReleaseFailures` |

`TrimCaches()` 只清理 Inactive Backing Record，不会使 Active Spec 失效。

### Stable View

ASC Collection 与 Tag Query 返回稳定 Live View：

| ASC Surface | Type |
| --- | --- |
| `AttributeSets`、`ActiveEffects`、`GetActivatableAbilities()` | `GASReadOnlyListView<T>` |
| `DirtyAttributeNames`、`PendingAddedTags`、`PendingRemovedTags` | `GASReadOnlySetView<T>` |
| `DirtyAttributeValueSnapshots` | `GASReadOnlyListView<GameplayAttribute>` |
| `CombinedTags`、`ImmunityTags` | `GASReadOnlyTagView` |

View 不暴露 Mutable Backing Collection。Count、Index、Query 与 Enumeration 会校验 Owner-thread Affinity 与
Dispose State。需要 Snapshot 时复制 Stable ID 或 Immutable Value。

### Consumed 与 Borrowed Reference

| Reference | Owner | 失效 Operation |
| --- | --- | --- |
| `GameplayEffectSpec` | Caller、ASC、Active Effect | Discard、Submission 或 Effect Removal |
| `GameplayEffectContext` | 独立 Caller、唯一 Owning Spec | Attach 前 Dispose 或 Owning-spec Consumption |
| `ActiveGameplayEffect` | Target ASC | Remove、Expiry 或 ASC Dispose |
| `GameplayAbilitySpec` | Owning ASC | Clear、Grant Removal、Reconciliation Replacement 或 Dispose |
| Runtime `GameplayAbility` | Grant 或 Activation | Ability End、Clear 或 Dispose |
| `AbilityTask` | Active Ability | End、Cancel 或 Dispose |
| `TargetData` | Renter、Receiver 或 Waiting Task | Release 或 Callback Completion |

Consumed Reference 不能读取、作为 Live Identity 比较、修改或保存。Borrowed Reference 不能超过 Owner Lifetime。

### Hard Limit

`GASRuntimeLimits` 限制：

- AttributeSet 与 Attribute；
- Granted Ability 与 Active Effect；
- Prediction Window 与单个 TargetData Target；
- SetByCaller Entry 与单 Effect Modifier；
- Core Modifier 与 Predicted Attribute Snapshot；
- 单 Delta Tag Change 与单 Tick Catch-up Work。

`MaxPeriodicEffectExecutionsPerTick` 与 `MaxAbilityTaskRepeatExecutionsPerTick` 默认值为 `8`。超出预算的已流逝
工作保留为确定性 Backlog。

### 分配边界

在 Capacity 已建立，且 Callback、Diagnostics、Warning 与项目代码不分配时，稳态 Operation 可以避免 Managed
Allocation。首次使用、Collection Growth、Subscription、Warning、Authoring 与外部 Adapter 可能分配。

`GASTrace` 使用有界 Ring 记录热路径成功 Event。Trace Capacity 默认 `4096`；`SetCapacity` 接受 `1..65536`。

## 10. 线程与关闭

`GASRuntimeContext` 捕获 Owner Managed Thread ID。

| Policy | 行为 |
| --- | --- |
| `Throw` | 立即拒绝跨线程访问 |
| `LogWarning` | 记录日志，并在 Mutation 前拒绝 |
| `Disabled` | 只跳过 ASC Thread-ID Check，不会让状态变为 Thread-safe |

Mutable Context、ASC、StateDelta Apply 与 Runtime Memory 使用 Owner-thread Confinement，而不是宽范围 Lock。
Definition 与 Attribute Registry 只保护自身 Map。

Unity Runtime Object、GameObject Targeting、ScriptableObject Authoring、Cue Loading、Cue Handler 与 Pool 具有
Unity Main-thread Affinity。Network 与 File Callback 必须先转换并验证数据，再进入 Runtime API。

Runtime Mutation、State Transmission、Tick 或 Typed-observer Dispatch 活跃时，ASC Dispose 会 Fail Fast。接受
Shutdown 后，会跨越单个 Cleanup Failure 继续关闭，并聚合 Diagnostics。

释放顺序：

1. 停止 Input 与 Inbound Transport Delivery。
2. 取消或结束 Ability 与 Task。
3. 释放 TargetData 与未提交的 Caller-owned Spec。
4. 释放所有 ASC。
5. 检查 Memory Statistics 中的异常 Lease。
6. 释放 Context。
7. 释放 Composition 持有的 Cue 与 Transport Service。

## 11. 平台验证

| 平台 | 包行为 | 项目验证 |
| --- | --- | --- |
| Windows、Linux、macOS | Core 不依赖 Unity；Runtime 使用 Managed Unity API 与 UniTask | Mono/IL2CPP、Profiler 与长 Session |
| iOS | 不要求 Runtime Code Generation | IL2CPP、Stripping、Memory Warning 与 Suspend/Resume |
| Android | Cache 与 Cue Retention 由 Composition Profile 控制 | Low-memory Tier、Lifecycle 与 Thermal |
| WebGL | Runtime 适合单线程 Owner Model | Transport、Browser Memory 与 Tab Suspend |
| Dedicated Server | Core 可 Headless；Cue 使用 Null Manager | Transport、Tick Scheduling 与 Recovery |
| 未来主机平台 | Core/Runtime 不使用 Unsafe Code 或 Native Plugin | SDK、AOT、Stripping 与认证 |

## 验证

主要测试程序集：

```text
CycloneGames.GameplayAbilities.Tests.Editor
CycloneGames.GameplayAbilities.Tests.PlayMode
```

可选 Integration Package 提供各自的聚焦测试 Assembly。平台 Player Test 与 Transport-specific Soak Test 仍由项目
负责。
