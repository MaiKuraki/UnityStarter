# GameplayFramework 架构与 Runtime 生命周期

[English](ArchitectureAndRuntimeLifecycle.md) | [简体中文 README](../README.SCH.md)

## 架构

## 生命周期与关系图

~~~mermaid
flowchart TD
    H["GameplayWorldHost<br/>Unity composition root"] --> GI
    H --> ED["GameplayWorldTickDriver<br/>较早执行 Update / FixedUpdate"]
    H --> LD["GameplayWorldLateTickDriver<br/>较晚执行 LateUpdate"]
    ED --> GI
    LD --> GI
    GI["GameInstance<br/>application scope"] --> LP["LocalPlayer 槽位<br/>0..8"]
    GI --> W["World<br/>单个 active scope"]
    GI --> CLA["ICameraOutputLeaseArbiter<br/>composition resource domain"]
    W --> WD["IWorldDefinition<br/>只读已解析 prefab 视图"]
    W --> A["已注册 Actor"]
    W --> GM["GameMode<br/>仅 authority"]
    W --> GS["GameState<br/>已提交 World 状态"]
    GM --> S["IGameSession / GameSession<br/>Unity 参与者 facade"]
    S --> R["ParticipantRoster<br/>纯 Core 规则"]
    GS --> M["MatchStateMachine<br/>纯 Core 规则"]
    GM --> PC["PlayerController"]
    PC --> PS["PlayerState"]
    PC --> P["被 possession 的 Pawn"]
    LP -. 本地关联 .-> PC
    PC --> CM["CameraManager<br/>仅本地 Controller"]
    CM --> CC["CameraContext<br/>view target 和 mode stack"]
    CM --> OUT["ICameraOutput<br/>独占输出资源"]
    W --> CLA
~~~

这些关系具有独立含义：

- 生命周期所有权：GameInstance 拥有 active World。World 拥有通过 `SpawnActor` 和 `SpawnActorDeferred` 创建的 Actor。
- 注册：Scene Actor 和外部 Actor 可以加入 World，而不把 GameObject 销毁所有权交给 World。
- Possession：一个 Controller 独占控制一个 Pawn。Possession 不转移生命周期所有权。
- 参与者状态：PlayerState 标识参与者，并可在同一 World 内的 Pawn 替换过程中继续存在。
- 本地关联：LocalPlayer 把设备/用户槽位关联到当前 world-scoped PlayerController。
- View target：PlayerController 的相机目标与 possession 相互独立。
- Camera resource domain：共享同一个 camera-output lease arbiter 的 World 不能同时持有相互重叠的 backend resource。
- Authority：World 在 Standalone、ListenServer 和 DedicatedServer mode 下接受权威端 Gameplay 编排。

## 目录布局

| 区域 | 职责 |
| --- | --- |
| `Core` | 不依赖 engine 的参与者 roster、login value、match timestamp/state/snapshot、player snapshot、World runtime limit、Actor admission snapshot 与 Actor tag limit |
| `Runtime/Scripts/World` | GameplayWorldHost、terminal cleanup ownership、GameplayWorldComposition、early/late Tick driver、GameInstance、LocalPlayer、World、WorldSettings、IWorldDefinition、KillZVolume |
| `Runtime/Scripts/Foundation` | Actor 生命周期、primary Tick、tag、damage 契约 |
| `Runtime/Scripts/Game` | GameMode、GameSession、GameState、PlayerState |
| `Runtime/Scripts/Controllers` | Controller、PlayerController、AIController |
| `Runtime/Scripts/Pawns` | Pawn、SpectatorPawn、PlayerStart |
| `Runtime/Scripts/Camera` | Camera context、mode、blend、输出、action、post-processor |
| `Runtime/Scripts/Config` | ScriptableObject authoring asset |
| `Runtime/Scripts/Integrations` | 可选跨 package adapter |
| `Editor` | Inspector、property drawer、gizmo、World Debugger、项目校验和 camera 诊断 |
| `Core/Tests/Editor` | 不依赖 engine 的 EditMode 规则与边界测试 |
| `Tests/Editor` | Unity EditMode 契约测试和性能测试 |
| `Tests/PlayMode` | GameplayWorldHost 的 Unity 生命周期测试 |
| `Samples` | 可在 Runtime 使用的 composition 和 camera 示例 |

## Assembly 边界

| Assembly | Auto referenced | 平台 | 使用方操作 |
| --- | --- | --- | --- |
| `CycloneGames.GameplayFramework.Core` | 否 | Managed Runtime 与 Editor；无 engine reference | 源码直接使用 Core 类型时显式添加 reference |
| `CycloneGames.GameplayFramework.Runtime` | 否 | Runtime 和 Editor | 在 asmdef 中显式添加引用 |
| `CycloneGames.GameplayFramework.Editor` | 是 | 仅 Editor | 为支持的 Inspector 和工具加载 |
| `CycloneGames.GameplayFramework.Core.Tests.Editor` | 否 | 仅 Editor；无 engine reference | 使用 Unity Test Framework 运行 Core rule |
| `CycloneGames.GameplayFramework.Tests.Editor` | 否 | 仅 Editor | 使用 Unity Test Framework 运行 |
| `CycloneGames.GameplayFramework.Tests.PlayMode` | 否 | Runtime test Player | 使用 Unity Test Framework 运行 |
| `CycloneGames.GameplayFramework.Sample.PureUnity` | 否 | Runtime 和 Editor | 使用 sample scene，或从 sample 代码显式引用 |
| `CycloneGames.GameplayFramework.Sample.CameraModes` | 否 | Runtime 和 Editor | 使用 camera 示例，或从 sample 代码显式引用 |
| `CycloneGames.GameplayFramework.Sample.StrangeIoC` | 否 | StrangeIoC 插件存在且安装 Factory 时参与 Runtime 和 Editor | 仅从 StrangeIoC composition assembly 显式引用 |
| `CycloneGames.GameplayFramework.Runtime.Integrations.Cinemachine` | 否 | 安装 Cinemachine 时参与 Runtime 和 Editor | 仅从 Cinemachine integration assembly 显式引用 |

`CycloneGames.GameplayFramework.Runtime` 直接引用 Core。这不会让 consumer 源码自动获得 Core 类型的 compile-time reference：consumer asmdef 应添加自身源码直接使用的每个 assembly。Integration assembly 同样不会被自动引用。示例程序集位于独立包：[CycloneGames.GameplayFramework.Sample](../../CycloneGames.GameplayFramework.Sample/README.SCH.md) 与 [CycloneGames.GameplayFramework.Sample.StrangeIoC](../../CycloneGames.GameplayFramework.Sample.StrangeIoC/README.SCH.md)。

## Assembly 接入

模块当前位于：

~~~text
<repo-root>/UnityStarter/Packages/CycloneGames.GameplayFramework/
~~~

只使用 `Actor`、`World`、`GameMode` 或其他 Unity-facing 类型的项目 Unity Runtime 代码需要添加：

~~~json
{
  "references": [
    "CycloneGames.GameplayFramework.Runtime"
  ]
}
~~~

直接构造或查询 `ParticipantRoster`、`PlayerLoginRequest`、`MatchTimestamp`、`MatchStateMachine`、`MatchState`、`MatchStateSnapshot`、`PlayerStateSnapshot`、`WorldRuntimeLimits`、`ActorAdmissionSnapshot` 或 `ActorTagLimits` 的代码还要添加：

~~~json
{
  "references": [
    "CycloneGames.GameplayFramework.Core",
    "CycloneGames.GameplayFramework.Runtime"
  ]
}
~~~

纯规则或 protocol Unity asmdef 可以只引用 `CycloneGames.GameplayFramework.Core` 并设置 `noEngineReferences: true`。这里的 engine independence 指 Unity assembly graph 内的依赖；要把源码发布为独立 .NET artifact，还需要单独的 .NET project/package build 与 target-framework 验证。项目代码还应添加自身直接使用的其他 assembly 引用；源码直接调用 UniTask 或可选 companion integration API 时，也需要显式引用对应 assembly。不要编辑 Unity 生成的 csproj 或 solution 文件。

Sample asmdef 同时面向 Runtime 和 Editor，因此其 Prefab 组件在 Player build 中仍然有效。它们不会被自动引用；调用 sample API 的项目代码必须显式添加 assembly 引用。`GameplayWorldHost` 是 sealed Unity composition root。手动 bootstrap 与 DI container 都在启动前提供同一个 `GameplayWorldComposition`；已经持有其他 loop 的应用可直接使用 `GameInstance`。

## Logging 接入

GameplayFramework 只产生日志。其 package dependency 是 `com.cyclone-games.logging`，所有直接写日志的 assembly 都显式引用 `CycloneGames.Logging.Core`，代码使用 `CycloneGames.Logging` API namespace。Runtime 与 sample 使用稳定 category `CycloneGames.GameplayFramework`，Editor 使用 `CycloneGames.GameplayFramework.Editor`。

模块不初始化、持有或关闭具体 backend。应用未安装 `ILogWriter` 时，process writer 是 `NullLogWriter`，所有记录都是安全 no-op。只有应用 composition root 应通过 `LogRuntime` 安装或替换 writer。需要标准 Unity Console 与文件输出时，组合 `com.cyclone-games.logging.pipeline` 和 `com.cyclone-games.logging.unity`，由 `LoggingBootstrap` 持有 pipeline 生命周期。这两个 backend package 都不是 GameplayFramework 的依赖。

Runtime、Editor 与 PureUnity sample 分别拥有 assembly 本地门面 `Runtime/Scripts/Diagnostics/GameplayFrameworkLog.cs`、`Editor/Diagnostics/GameplayFrameworkEditorLog.cs`，以及独立的 [CycloneGames.GameplayFramework.Sample](../../CycloneGames.GameplayFramework.Sample/README.SCH.md) 包中的 `Samples/Sample.PureUnity/Diagnostics/GameplayFrameworkSampleLog.cs`，所有门面都提供 `Category`、`Channel` 与 `Create(ILogWriter logWriter)`。包内 ambient 字段命名为 `Log`，显式注入的 instance 字段命名为 `_log`。所有记录都通过这些缓存 channel 使用统一的 `Trace`、`Debug`、`Info`、`Warning`、`Error` 与 `Fatal` 方法，不直接调用平台原生日志或具体 pipeline API。异常使用对应严重级别的重载传递完整 `Exception` 和说明失败操作的 message；包含动态值的普通日志使用 deferred generic-state builder。项目 extension 应在自身产生日志的 assembly 中定义同类门面，不应由 extension 自行初始化 backend。Ambient channel 每次写入都会解析当前 process writer，因此成功执行 `LogRuntime.TryReplaceWriter(expected, replacement)` 交接后不需要重新初始化 GameplayFramework。

Logging 不新增 serialized state，也不会自行写文件。持久化、轮转、flush、shutdown 与损坏恢复由所选 backend 及其应用级 owner 负责。

## Runtime 生命周期

## GameInstance 与 LocalPlayer

`GameInstance` 将创建它的线程记录为 owner thread。修改状态的调用（包括 `Tick`）会校验该线程。涉及 Unity API 的调用方应在 Unity main thread 创建和使用该实例。

构造参数：

| 参数 | 含义 |
| --- | --- |
| `IActorLifetime` | 必需的 Actor 创建与释放边界 |
| `localPlayerCount` | 持久本地用户槽位数量，范围为 0 到 `MaxLocalPlayers` |
| `IWorldSettingsReferenceResolver` | 可选 WorldSettings 外部资源加载器 |
| `ISceneTransitionHandler` | 可选 scene navigation adapter |
| `WorldRuntimeLimits` | 可选的不可变 Actor 准入与集合初始容量配置 |
| `IWorldActorSource` | 可选；在 World 初始化期间提供待注册的 externally owned Actor |
| `IMatchClock` | 可选 match-clock domain；默认为 `UnityMatchClock.Scaled` |
| `ICameraOutputLeaseArbiter` | 可选 camera-resource ownership domain；默认为该 GameInstance 的 composition domain 新建一个 `CameraOutputLeaseArbiter` |

`LocalPlayer` 包含稳定的 `Index` 和当前 world-scoped `PlayerController`。每次读取 `PlayerController` 以及内部赋值都会校验所属 GameInstance 的 owner thread。Controller logout、World 停止或 GameInstance dispose 时会清理此关联。

一个 GameInstance 只接受一个 active World。启动下一个 World 前先调用并等待 `StopWorldAsync`。`StopWorldAsync` 与 public `World.ShutdownAsync` 只接收 `EndPlayReason`；shutdown 一旦开始便不可取消。直接调用 public `World.ShutdownAsync` 或 `World.Dispose` 会使用同一 terminal transaction。只有全部 cleanup owner 报告完成后才清空 `CurrentWorld`。失败 pass 会让 World 保持 `Stopping`、拒绝 replacement startup，并可在同一 owner thread 重试。Terminal pass 仍在执行时重入会 fail-fast；只能在该 pass 返回或抛出后重试。

## Host 组合与 DI

`GameplayWorldComposition` 是手动 bootstrap 与 DI 共用的 Host 依赖边界。它包含必需的 `IActorLifetime` 与 `IGameplayWorldTerminalCleanupOwner`，以及可选的 reference resolver、scene transition、session、World runtime limit、Actor source、match clock 与 camera-output lease arbiter。必须在 sealed Host 启动前配置：

~~~csharp
var sharedCameraOutputLeaseArbiter = new CameraOutputLeaseArbiter();
var composition = new GameplayWorldComposition(
    actorLifetime,
    terminalCleanupOwner,
    referenceResolver: referenceResolver,
    sceneTransitionHandler: sceneTransitionHandler,
    gameSession: gameSession,
    runtimeLimits: runtimeLimits,
    actorSource: new SceneWorldActorSource(gameObject.scene),
    matchClock: UnityMatchClock.Unscaled,
    cameraOutputLeaseArbiter: sharedCameraOutputLeaseArbiter);

host.Configure(composition);
await host.StartWorldAsync(cancellationToken);
~~~

调用方保留传入 service 的所有权，并确保它们在 Host 与已注册 GameInstance 完成 terminal cleanup 前保持有效。Host 始终要求 application-lifetime cleanup owner，可通过 serialized root component、`ConfigureTerminalCleanupOwner` 或 `GameplayWorldComposition` 提供。具备该 owner 且未显式配置 composition 时，Host 使用 `UnityActorLifetime`、固定指向 Host GameObject 所在 scene 的 `SceneWorldActorSource`、`UnityMatchClock.Scaled`，以及新建的 `CameraOutputLeaseArbiter`。显式 composition 会严格控制全部 seam：`ActorSource` 为 null 时不执行启动发现。直接构造的 `GameInstance` 在 `actorSource` 为 null 时同样不会扫描 scene。DI container 提供相同依赖即可；不需要 GameplayWorldHost 子类或容器专用 Runtime assembly。

`GameplayWorldTerminalCleanupRegistry` 是 `IGameplayWorldTerminalCleanupOwner` 的纯 Runtime 实现；`GameplayWorldTerminalCleanupOwner` 是对应 Unity root component。二者均绑定 owner thread，并使用固定、预分配的 GameInstance slot。Host startup 会先检查 capacity 并注册新 GameInstance，再调用其异步 startup。Disposal 成功后调用 `ReleaseCompleted`。`TryCleanupAll` 会在一个 pass 内重试全部已注册 instance，保留未完成 owner，并在该 pass 结束后重新抛出第一个 direct 或 nested OOM。Application shutdown composition 应调用 `TryCleanupAll`，确认返回 true 后才能销毁 cleanup owner。

Host 启动是由 `StartWorldAsync` cancellation token 控制的单一事务。首次启动尚未完成时，第二次启动会被拒绝。启动期间调用 `StopWorldAsync` 会取消由 Host 持有的 pending transaction 并等待其回滚；shutdown 本身不接收 cancellation token。预先取消的启动、resolver fault 以及 await 期间发生的销毁都会释放临时 GameInstance；未 dispose 的 Host 会回到 `Stopped`，并可在失败事务完成后重新启动。

World-owned Actor 的每次 `IActorLifetime.Create` 都会与 `Release` 配对，包括 spawn transaction 失败、self-destruction 和 shutdown。即使 Unity destruction 已经发生，实现也必须接受该 Actor。`Release` 必须永久结束该 Actor instance；已进入终态 `Destroyed` 的 Actor 不支持返回 pool 后复用。使用 CycloneGames.Factory 的项目安装 Factory companion package 并组合 `FactoryActorLifetime`；Factory 类型不会出现在 GameplayFramework Runtime interface 中。

## Net mode

| WorldNetMode | IsAuthority | 创建 GameMode | 自动本地登录 |
| --- | --- | --- | --- |
| `Standalone` | 是 | 是 | 是 |
| `Client` | 否 | 否 | 否 |
| `ListenServer` | 是 | 是 | 是 |
| `DedicatedServer` | 是 | 是 | 否 |

Dedicated server composition 应使用零个 LocalPlayer。Client World 提供非权威 scope；network transport 和 replication adapter 负责添加客户端可见状态。

## World 状态

~~~mermaid
stateDiagram-v2
    [*] --> Created
    Created --> Initializing: StartWorldAsync
    Initializing --> Playing: initialization 提交
    Initializing --> Stopping: 取消或失败
    Playing --> Stopping: StopWorldAsync、travel 或 dispose
    Stopping --> Stopping: 重试未完成 terminal cleanup
    Stopping --> Stopped: Actor 和 Gameplay 状态结束
    Stopped --> Disposed: lease 和生命周期资源释放
    Disposed --> [*]
~~~

World 仅在 `Initializing` 或 `Playing` 时接受新 Actor。

## 初始化顺序

`StartWorldAsync` 执行以下事务：

1. 校验 GameInstance 状态和 WorldSettings。
2. 将 WorldSettings 解析为内部 definition owner，并通过 `IWorldDefinition` 公开。
3. 切换到 Unity main thread 并校验 owner-thread affinity。
4. 创建 World，并将其公开为 `CurrentWorld`。
5. 如果配置了 `IWorldActorSource`，则请求它收集 externally owned Actor，并注册结果中非 null、非重复的 Actor。
6. 在 authoritative World 中 spawn 并初始化 GameMode。
7. 在 authority 中，若 GameMode prefab 配置了 `gameStateClass`，则从该 prefab 创建 GameState。
8. 执行 LocalPlayer 登录事务。
9. 将 World 切换到 `Playing`。
10. 向已注册、active、非 deferred 的 Actor 发布 BeginPlay。
11. 通知 GameMode：World 已启动。
12. 启用 Actor Tick dispatch。

任意异常都会中止初始化，并启动与 shutdown 相同的 staged terminal transaction。事务未完成时，`CurrentWorld` 及其 cleanup owner 保持可达；只有 fully disposed World 才会从 GameInstance 移除。

## 关闭与 Travel

`GameInstance.StopWorldAsync(EndPlayReason)` 与 `World.ShutdownAsync(EndPlayReason)` 不提供 cancellation 参数。关闭一旦开始，清理过程不再接受取消：

1. World 停止 Actor Tick dispatch，进入 `Stopping`，并提交 `LifetimeToken` cancellation。
2. GameMode 分阶段移除每个 participant：possession、GameSession registration、GameState PlayerState membership、World PlayerController membership，最后销毁关联 Actor。某阶段失败时保留精确 participant owner，防止后续阶段乱序重复。
3. 剩余 Actor entry 依次执行适用的 CameraContext cleanup、bookkeeping detachment、one-shot World unbind、one-shot lifetime ownership transfer 与 registry removal。已完成阶段会被记录，因此重试不会重复 callback，也不会二次 release 同一 Actor。World 不销毁 scene/external Actor 的 GameObject。
4. Camera-output arbiter 在本轮对每个 unique lease 尝试一次；失败 lease 保持 owned，成功 lease 被移除。
5. 只有 Actor 与 camera-output ownership 全部完成后，内部 definition owner 才按逆序释放已注册 external asset owner。
6. 只有 definition cleanup 成功后，World 才 dispose lifetime cancellation source。
7. World 进入 `Disposed`，GameInstance 清空 `CurrentWorld`，application cleanup owner 释放已完成的 GameInstance registration。

只要仍有 owner，World 就保持 `Stopping`。Non-OOM incomplete pass 抛出预分配的 `WorldShutdownIncompleteException`；其 retained World 可提供 gameplay、Actor、camera-output、WorldSettings lease 与 lifetime-token pending diagnostic。Direct 或 nested terminal OOM 会在必要阶段继续执行期间被保存，并在之后重新抛出。GameInstance 保留 `CurrentWorld`；GameplayWorldHost 即使报告 `Faulted`，仍保留已注册 owner，在同一 owner thread 再次调用 stop 只重试未完成阶段。Host 被销毁后，独立 `IGameplayWorldTerminalCleanupOwner` 继续作为 retry owner。

`GameMode.TravelToLevel(levelName)` 会提交不可取消的 travel operation：先使用 `EndPlayReason.Travel` 停止 World，再以 `CancellationToken.None` 调用 `ISceneTransitionHandler.ChangeScene`。调用前先决定是否开始 travel，并捕获需要跨 scene 传递的数据；调用后 shutdown 与 destination navigation 会运行到完成。目标 scene 创建自身 World。

`GameInstance.Dispose` 同样可重试。它只提交一次 lifetime cancellation，分阶段重试 retained World 或 definition owner、清理 LocalPlayer association，并释放 cancellation source。只有不存在任何 terminal owner 时，`IsDisposalComplete` 才为 true。

## WorldSettings 与 IWorldDefinition

## Authoring 与 Runtime 职责

`WorldSettings` 是 ScriptableObject authoring asset。每个 class entry 都选择一个 prefab，其 root 必须且只能包含一个对应 framework 类型的 component。Runtime 启动时把这些 prefab class 解析为内部 lifetime owner。产品代码通过 `World.Definition` 读取 immutable public `IWorldDefinition` view；该 view 只公开 prefab property，不提供 disposal operation 或 external lease handle。

| 引用 | 必需 | Runtime 用途 |
| --- | --- | --- |
| GameMode | 是 | 权威端规则和玩家编排 |
| PlayerController | 是 | 参与者 Controller spawn |
| Pawn | 是 | 默认非 spectator Pawn spawn |
| PlayerState | 是 | 参与者身份/状态 spawn |
| CameraManager | 否 | 本地相机 Runtime |
| SpectatorPawn | 否 | Spectator possession |

Authoritative GameState 通过 GameMode prefab 的 `gameStateClass` 配置；该字段为空时，authority startup 会让 `World.GameState` 保持 null。Client World 通过“常用 Runtime 查询”章节说明的显式 replication boundary 接收 instance。

`GameMode`、`PlayerController`、`Pawn` 与 `PlayerState` prefab class 为必需项；`CameraManager` 与 `SpectatorPawn` 为可选项。WorldSettings Inspector 会校验必需 entry、prefab root、reference source 与 external location。Runtime 配置始终以 prefab 为基础：这些字段选择要实例化的 Actor class，不引用 scene 中的 live object。

## 引用来源

| Source | Authoring 值 | Resolver 要求 |
| --- | --- | --- |
| `DirectReference` | 直接 prefab 引用 | 无 |
| `AssetReference` | Inspector 记录的 asset location | Resolver 必须支持 `AssetReference` |
| `PathLocation` | 项目定义的 address/path | Resolver 必须支持 `PathLocation` |

每个 external entry 只保存一个显式 `AssetLocation` string。WorldSettings 只使用 selected source 查询 `Supports`，随后通过 `ResolveAsync<T>` 原样传入 location，其中 `T` 是预期 component type。WorldSettings 不保存并行 identity metadata。Location 的含义、规范化、查找与 lease policy 均由 resolver 持有。

必需引用必须解析为非 null asset。可选 direct reference 可以为空。可选外部引用只要 location 非空，就视为已配置并且必须成功解析。

## Resolver 契约

~~~csharp
public interface IWorldSettingsReferenceResolver
{
    bool Supports(WorldSettingsReferenceSource source);

    UniTask<WorldSettingsAssetLoadResult<T>> ResolveAsync<T>(
        string location,
        IWorldSettingsLeaseRegistrar leaseRegistrar,
        CancellationToken cancellationToken)
        where T : UnityEngine.Object;
}
~~~

`WorldSettingsAssetLoadResult<T>` 只包含 `Success`、`Asset` 与 `Error`；ownership 不通过 result 传递。每次 external resolve 前，WorldSettings 会预留一个 registrar slot。Resolver 在该次调用中最多注册一个 non-null `IDisposable` owner，且不得自行 dispose 已注册 owner。需要多个 backend handle 的 resolver 应预先创建一个 composite owner，在任何可能持有 handle 的 await、cancellation observation、validation 或 callback 失败前注册该 owner，再把全部 handle 放入其中。

WorldSettings 会在调用外部代码前预分配 rollback exception carrier 与 lease quarantine。Resolver 可以在 worker thread 完成或 fault；result validation 与 rollback 会先无 cancellation 地返回 owner/main thread。部分失败按逆序释放 registered owner。Cleanup 失败的 owner 会继续留在 quarantine 中。`WorldSettingsLeaseCleanupException` 与 `WorldSettingsLeaseCleanupOutOfMemoryException` 只公开 failure diagnostic 与 `PendingLeaseCount`，不公开 quarantine handle。任一 exception 离开 startup transaction 前，GameInstance 会恰好一次接管 quarantine。Host 的 application-lifetime terminal registry 会保留该 GameInstance 并重试其 terminal disposal；直接组合 GameInstance 时，相同责任由 application owner 持有。解析成功后，只有内部 definition owner 可以释放 registered owner。

Resolver 实现必须：

- 响应 cancellation，且不绕过 registered ownership cleanup；
- 返回有界 error message；
- 在首个可能失败的异步边界前注册其唯一 owner，注册后不得自行 dispose；
- 不把可变解析状态存入 WorldSettings；
- 当 location 可能来自项目 asset 之外时，将其作为不可信输入处理。

## AssetManagement Companion

Sibling package `com.cyclone-games.gameplay-framework-asset-management` 提供 `AssetManagementWorldSettingsReferenceResolver`。它接收显式 `IAssetPackage`、支持 `AssetReference`，并在等待 load 完成前通过 `IWorldSettingsLeaseRegistrar` 注册该次 resolve call 的 load-handle owner。它不支持 `PathLocation`。

~~~csharp
var resolver =
    new AssetManagementWorldSettingsReferenceResolver(assetPackage);

var instance = new GameInstance(
    new UnityActorLifetime(),
    localPlayerCount: 1,
    referenceResolver: resolver);
~~~

## Actor 与 World 所有权

## Actor 生命周期

~~~mermaid
stateDiagram-v2
    [*] --> Constructed
    Constructed --> Initialized: Awake
    Initialized --> Playing: World BeginPlay 或 bound-World Start fallback
    Playing --> Ending: 请求 EndPlay
    Ending --> Ended: EndPlay 返回
    Ended --> Initialized: non-owned Actor 绑定 replacement World
    Constructed --> Destroyed: OnDestroy
    Initialized --> Destroyed: OnDestroy
    Playing --> Destroyed: EndPlay 后 OnDestroy
    Ended --> Destroyed: OnDestroy
    Destroyed --> [*]
~~~

重写以下 hook：

~~~csharp
protected override void BeginPlay()
{
    base.BeginPlay();
    // Subscribe and start world-bound behavior.
}

protected override void EndPlay(EndPlayReason reason)
{
    // Cancel and unsubscribe world-bound behavior.
    base.EndPlay(reason);
}
~~~

每次 World binding 最多发布一次 `BeginPlay`。World 拥有常规发布 barrier；只有 Actor 已绑定且该 World 已处于 `Playing` 时，Unity `Start` 才提供 fallback。关闭后，non-owned scene/external Actor 会解绑，并可在 replacement World 注册它时从 `Ended` 重置为 `Initialized`。World-owned Actor 结束后不能重入。每次 binding 最多发布一次 `OnWorldUnbound`，direct destruction 也包含在内；EndPlay 内发生 destruction 时，终态 `Destroyed` 不会被 `Ended` 覆盖。`OnDestroyed` 是 Unity 销毁终态事件，与 EndPlay 分离。其订阅使用 copy-on-write array，因此 terminal dispatch 直接消费已发布 snapshot，不会在销毁时分配。Non-OOM observer failure 会被记录并隔离。Direct 或 nested OOM 会在 base Actor cleanup 与全部已发布 destruction observer 完成期间保留，随后重新抛出第一个 OOM。

Actor 子类重写 Unity `OnDestroy` 时，必须保证 base terminal cleanup 一定执行：把本地 cleanup 放入 `try`，并在 `finally` 调用 `base.OnDestroy()`；也可以使用等效 accumulator，但必须在传播 failure 前执行 base call。内置 Controller、Pawn、PlayerState、GameMode 与 CameraManager hierarchy 均遵守该 terminal rule。跳过 base call 可能遗留 World registration、lifespan ownership 或 observer。

Actor lifespan cancellation 使用 staged ownership。Cancellation 提交后不会重复；`CancellationTokenSource` 会一直保留 ownership，直到 disposal 成功，并且 disposal 进行期间拒绝 re-entrant cleanup。Terminal cleanup 会识别 direct 或 nested OOM，先完成必需的 base boundary，再传播异常，同时不会丢失后续重试所需的 retained source。

在 Playing World 中注册 inactive Actor 时，它会保持 `Initialized`，直到变为 active；随后 `OnEnable` 请求 World 发布 BeginPlay。Actor 仍属于 deferred spawn 时，World 会拒绝该 fallback，因此 activation 不能绕过 `FinishSpawningActor`。

EndPlay reason 包括：

- `Destroyed`；
- `SceneUnload`；
- `WorldShutdown`；
- `Travel`；
- `InitializationFailure`；
- `ApplicationShutdown`；
- `RemovedFromWorld`。

## Primary Actor Tick

Primary Actor Tick 是可选的 World 生命周期服务，不会替代 Unity 的全部更新机制。`ActorTickPhase.None` 的 Actor 不会进入 Tick registry，也不会收到框架的逐帧 callback。

~~~mermaid
flowchart TD
    PL["Unity PlayerLoop"] --> ED["GameplayWorldTickDriver<br/>Update / FixedUpdate"]
    PL --> LD["GameplayWorldLateTickDriver<br/>LateUpdate"]
    ED --> GI["GameInstance.Tick"]
    LD --> GI
    GI --> W["World.Tick"]
    W --> R["Phase registry snapshot"]
    R --> A["Actor.Tick"]
~~~

可以通过 Actor Inspector 或代码完成配置：

| Member | 用途 |
| --- | --- |
| `ActorTickPhase` | 选择 None、Update、FixedUpdate 或 LateUpdate |
| `CanEverTick` | 配置了可 dispatch phase 时为 true |
| `TickPhase` | 当前 primary phase |
| `IsActorTickEnabled` | 读取 Runtime enable flag |
| `SetActorTickEnabled` | 启用或禁用 Runtime dispatch |
| `SetActorTickPhase` | 修改配置 phase，并在 active phase registry 之间移动已启用的 Actor |
| `ConfigureActorTick` | Protected 的代码侧 phase 和启动配置 |
| `Tick` | Protected virtual Gameplay callback |

只有同时满足以下条件时，World 才会调用 `Tick`：

- World 已完成启动，且 `LifecycleState` 为 `Playing`；
- Actor 仍然注册、不是 deferred，并且已经完成 BeginPlay；
- Actor component 处于 active 和 enabled 状态；
- 配置 phase 与当前 dispatch 一致，且 Runtime Tick 已启用。

每个 active phase registry 只包含 Runtime Tick flag 已启用的 Actor；禁用 Tick 会将 Actor 移出热路径列表。每个 phase 使用可复用 snapshot。Callback 中 spawn、启用或切换到该 phase 的 Actor，会从目标 phase 的下一次 dispatch 开始参与；snapshot 尚未访问到的 Actor 若已被禁用、销毁或移出当前 phase，则会被跳过；World shutdown 会终止剩余 entry。`GetTickActorCount` 返回当前 Runtime-enabled registry count。单个 Actor 抛出的异常会以该 Actor 作为 context 写入日志，并继续执行 phase 中的其他 Actor。Tick dispatch 只能在 owner thread 执行，并拒绝重入。

Tick 顺序不是 Gameplay 排序契约。注册和移除采用 dense swap-back 结构，因此 Actor 之间的依赖必须通过显式状态、事件或编排表达，不能依赖 callback 顺序。

Actor 仍然是 MonoBehaviour，因此专用子类或同级 component 仍可声明原生 Unity message。这些 message 由 Unity 持有，不受 World registration 或 lifecycle gate 约束，适合生命周期跟随 component 的窄 Unity-facing 职责。`DisallowMultipleComponent` 强制每个 GameObject 只有一个 Actor identity；额外 gameplay capability 应放入同级 component 或组合的纯 C# object。

一个 Actor 只有一个 primary phase。需要 Unity physics callback、Animator callback、rendering callback、worker-scheduled simulation 或多个独立 phase 的组件，应继续使用职责收敛的 MonoBehaviour adapter 或纯 C# simulation owner。GameplayAbilities、movement、projectile 和 presentation 模块不会因为 owner 是 Actor 就自动改为 Actor-Tick 驱动。

`GameplayWorldHost` 会在 Runtime 创建两个 sealed driver。`GameplayWorldTickDriver` 的 execution order 为 `-9999`，较早转发 Update 与 FixedUpdate；`GameplayWorldLateTickDriver` 的 execution order 为 `9999`，在普通默认顺序的 LateUpdate callback 之后转发 LateUpdate，使 camera evaluation 可以观察它们已经完成的 transform。直接组合 `GameInstance` 的项目必须通过 `GameInstance.Tick`，从所选 Unity phase 或自定义 loop 中各转发一次。

## 注册与所有权

| API | World registry | Begin/End 通知 | World 销毁 GameObject |
| --- | --- | --- | --- |
| 已配置的 `IWorldActorSource` | 是 | 是 | 否 |
| `RegisterActor` | 是 | 是 | 否 |
| `UnregisterActor` / `TryUnregisterActor` | 移除 registration | 使用传入 reason 发布 EndPlay | 否 |
| `SpawnActor` | 是 | 是 | 是 |
| `SpawnActorDeferred` | 是 | Finish 后 | 是 |

`IWorldActorSource.CollectActors(IWorldActorCollector)` 是 cold-path composition boundary。事务范围内的 collector 提供 `Count`、`RemainingCapacity` 与 `TryAdd`；`TryAdd` 返回 false 时 source 必须停止，且不得在回调结束后保留 collector。World 会忽略 destroyed reference、重复候选项，以及已由更早候选项完成注册的 Actor。超过 `WorldRuntimeLimits.MaximumActorCount` 会在任何已收集候选项绑定前中止发现。回调期间发生 World shutdown 或 replacement 也会中止事务，因此 source 无法将 Actor 绑定到 terminal World。`SceneWorldActorSource` 遍历一个显式选定且已加载 Scene 的 active 与 inactive 子层级，不会先物化 scene-wide Actor list。其不可变 `MaximumVisitedGameObjectCount` 会约束遍历内存与工作量；超过预算会中止初始化，且不会发生部分注册。它会记录创建线程，要求在该线程执行收集，并可在同一 Scene 保持加载时供 replacement World 复用；不会扫描其他已加载 Scene。

`UnregisterActor` 与 `TryUnregisterActor` 仅适用于 externally owned Actor。它们从 Tick 和 gameplay registry 移除 Actor、发布 EndPlay、清除 World binding 以及相关 Controller、PlayerStart 或 GameState bookkeeping，同时保留 GameObject。World-owned Actor 会被拒绝，因为这类 instance 必须通过 `DestroyActor` 完成其生命周期。

`DestroyActor` 是面向任意 registered Actor 的显式销毁命令。它会将 Actor 从 World 移除、发布 EndPlay 并销毁 GameObject。Play Mode 使用 Unity 正常销毁边界；Edit Mode 使用立即销毁。注入的 `IActorLifetime` 只释放 World-owned spawned Actor；显式销毁 non-owned registered Actor 时使用 core Unity destruction helper，不调用 injected lifetime。

销毁已提交的 PlayerController 或其 PlayerState 会升级为 participant logout，使 roster、GameState、LocalPlayer、Pawn、camera 和 spectator 状态作为一次操作完成清理。在 World 处于 `Initializing` 或 `Playing` 时销毁 active GameMode，会升级为完整 World shutdown。

Actor registry 使用 swap-back removal。Registry 顺序以及 `TryGetActor<T>` 返回的第一个结果都不是稳定选择策略。

诊断和低频工具可在 `0..ActorCount` 范围内调用 `TryGetActorRegistration`。该调用返回 readonly value，不创建 collection snapshot；任何 Actor removal 都会使既有 index 失效，因此不得持久化 index。Unity Actor reference 必须在 main thread 读取。

## World Runtime Limit 与准入

Core `WorldRuntimeLimits` 是不可变值，通过 `GameInstance` 或 `GameplayWorldComposition` 提供。Runtime 构造 World 时直接使用该值，不存在镜像 Unity 配置对象或逐帧转换。它控制单个 World 的准入限制和构造期容量：

| Property | 默认值 | 用途 |
| --- | ---: | --- |
| `MaximumActorCount` | `65,536` | 该 World 的产品级 Actor 准入限制 |
| `InitialActorCapacity` | `128` | Actor registry、lifecycle scratch 与 Actor index 初始容量 |
| `InitialUpdateTickCapacity` | `128` | Update registry 与可复用 Tick scratch 容量规划 |
| `InitialFixedUpdateTickCapacity` | `32` | FixedUpdate registry 容量规划 |
| `InitialLateUpdateTickCapacity` | `32` | LateUpdate registry 容量规划 |

每个 initial capacity 都必须为非负值；高于 configured maximum 的值会被 cap 到该 maximum。它们只预留 managed collection storage，不会预创建 Actor，也不会阻止集合在 `MaximumActorCount` 范围内继续增长。应根据实测 scene 和 gameplay workload 配置，而不是把所有值都设置为 ceiling。

`WorldRuntimeLimits.MaximumSupportedActorCount`（`65,536`）是绝对 implementation ceiling，不是每个 World 的 active budget。容量拒绝属于预期结果时，使用 `TrySpawnActor`、`TrySpawnActorDeferred` 与 `TryRegisterActor`。达到 configured maximum 后，`SpawnActor`、`SpawnActorDeferred` 与 `RegisterActor` 抛出 `InvalidOperationException`；已有 Actor 的 Tick、destroy、unregister 与 shutdown 仍然可用。

`GetActorAdmissionSnapshot()` 返回 Core `ActorAdmissionSnapshot`，其中包含 `ActorCount`、configured `MaximumActorCount`、当前 `AllocatedActorCapacity`、`PeakActorCount` 与单调递增的 `RejectedAdmissionCount`，且不创建 collection snapshot。Allocated capacity、peak 与 rejection 数据用于诊断和容量调优；它们随 World 重置，不进行持久化。

## Deferred Spawn

当依赖或状态必须在 BeginPlay 前完成配置时，使用 deferred spawn：

~~~csharp
Pawn pawn = world.SpawnActorDeferred(pawnPrefab);
bool committed = false;

try
{
    pawn.SetPawnConfig(pawnConfig);
    pawn.SetActorLocationAndRotation(position, rotation);

    world.FinishSpawningActor(pawn);
    committed = true;
}
finally
{
    if (!committed && world.IsActorRegistered(pawn))
    {
        world.DestroyActor(pawn, EndPlayReason.InitializationFailure);
    }
}
~~~

如果 spawn 出的实例原本 active，World 会暂时将其设为 inactive，直到 `FinishSpawningActor`。对已注册 Actor 重复 Finish 是幂等的；Finish 未注册 Actor 会抛出异常。

## Actor 服务

Actor 还提供：

- owner 和 instigator 引用；
- transform 和 view-point helper；
- renderer visibility 同步；
- 由 Core `ActorTagLimits` 约束的精确 ordinal tag，最多 64 个，每个最多 128 个字符；
- generic、point 和 radial damage dispatch；
- 可取消 lifespan；
- 可选的 World-scoped primary Tick；
- `HasAuthority`；Actor 未加入 World 时返回 true，加入后跟随 World authority；
- `FellOutOfWorld` 和 `KillZVolume`。

Actor owner、Controller possession 和 World ownership 是独立关系。

`DamageEvent` 是通过 `MakeGenericDamage`、`MakePointDamage` 或 `MakeRadialDamage` 创建的 readonly value。Point factory 要求 hit geometry 全部为有限值；radial factory 要求 origin 为有限值且满足 `0 <= innerRadius <= outerRadius`。`TakeDamage` 通过 `in` 接收该值，先执行 allocation-free `Validate` 入口校验，再进行 dispatch；default value、未知 type 或非法 geometry 会被拒绝。Point 与 radial observer 使用 `DamageEventHandler`，同样通过 `in` 接收该值。此 value 只包含 event type、可选 `IDamageType` 与事件专属 geometry；外部 gameplay system 持有自己的稳定 identifier 与不可变 context snapshot。

`OnTakePointDamage` 与 `OnTakeRadialDamage` 的订阅会发布 copy-on-write observer snapshot。Actor 绑定 World 后，添加或移除 observer 属于 owner-thread boundary，且可能产生分配；damage dispatch 会遍历已经发布的 array，不产生 managed allocation。

`InternalTakeDamage` 返回有效 committed amount 后，point/radial dispatch 会依次调用 typed `ReceivePointDamage`/`ReceiveRadialDamage` receiver、全部 published observer，最后调用 `ReceiveAnyDamage`。每个 receiver 与每个 observer 都会独立记录并隔离 non-OOM exception。Typed-receiver failure 不会跳过 observer 或 generic dispatch；observer failure 不会跳过后续 observer 或 generic dispatch；generic-receiver failure 不会改变返回的 committed damage。Direct 或 nested OOM 会从失败 receiver/observer 立即重新抛出，因此该次调用不会继续后续 damage callback，也不会执行正常 committed-damage return。

Tag bulk operation 使用 span boundary：

~~~csharp
int copied = actor.CopyTagsTo(destinationSpan);
actor.ReplaceTags(replacementSpan);
~~~

`CopyTagsTo(Span<string>)` 写入调用方持有的 storage。`ReplaceTags(ReadOnlySpan<string>)` 会在修改 Actor 前校验完整输入、移除重复 ordinal value，并接受 empty span 清空 tag set。调用方已经持有兼容 span storage 时，这些 overload 不需要 `IEnumerable<string>` adapter、boxing 或新建 transfer array。两个操作都受 `ActorTagLimits` 约束；replacement 属于 owner-thread mutation。

## 常用 Runtime 查询

常用 gameplay 查询不依赖全局 service locator：

~~~csharp
World world = actor.GetWorld();
GameInstance instance = actor.GetGameInstance();
MyGameMode mode = actor.GetAuthGameMode<MyGameMode>();
MyGameState state = actor.GetGameState<MyGameState>();

World currentWorld = instance.GetWorld();
GameInstance owner = world.GetGameInstance();
MyGameMode worldMode = world.GetAuthGameMode<MyGameMode>();
MyGameState worldState = world.GetGameState<MyGameState>();
PlayerController firstPlayer = world.GetFirstPlayerController();
PlayerController player = world.GetPlayerController(index);
~~~

`GetAuthGameMode` 在非 authoritative World 中返回 null。Generic getter 使用安全类型转换；active object 与请求类型不匹配时同样返回 null。`GameInstance.GetWorld()` 返回 current World。GameInstance 与 World 的 live query，包括 lifecycle state、current World、LocalPlayer、Actor/PlayerController registry、Tick count 与 indexed registration read，都要求 owner thread。在 Client World 中，replication adapter 先注册接收的 GameState Actor，再通过 `World.SetReplicatedGameState` 提交；已有非 null instance 时拒绝替换，销毁或显式清除该 Actor 后会释放 World reference，此时才能提交另一个 instance。要让接收的 Controller 可通过 `GetFirstPlayerController`/`GetPlayerController` 查询，adapter 需先注册 Controller 及其 PlayerState 并初始化 Controller，再调用 `CommitReplicatedPlayerController`；可选 LocalPlayer 必须是该 GameInstance 实际持有的精确 slot。销毁 Controller 会清除已提交的 World 与 LocalPlayer 关联。这些 API 沿对象图查询，不创建 ambient global state。

`World.PlayerControllers`、`World.PlayerStarts` 与 `GameState.PlayerArray` 返回具体的 `OwnerThreadReadOnlyList<T>` live view；`GameInstance.LocalPlayers` 遵守同一 contract。`Count`、indexer、enumerator 创建、`Current` 与 `MoveNext` 每次访问都会校验 owner thread。保留 view 或 enumerator 后再从 worker thread 使用，不能绕过该校验。`LocalPlayer.PlayerController` 的每次读取与内部赋值也会执行 owner 校验。在 owner thread 上对具体 view 执行 `foreach` 会使用 struct enumerator，不产生 managed allocation。
