# GameplayFramework 集成、诊断与验证

[English](IntegrationsDiagnosticsAndValidation.md) | [简体中文 README](../README.SCH.md)

## 集成

GameplayFramework Core 没有 engine reference。GameplayFramework Runtime 依赖 Core，以及自身声明的 Unity-facing package 与 asmdef reference。可选产品 bridge 位于 sibling companion package，或位于允许第三方依赖缺失的 gated integration assembly。

| Package | Assembly | 能力 | 启用方式 |
| --- | --- | --- | --- |
| GameplayFramework package | `CycloneGames.GameplayFramework.Runtime.Integrations.Cinemachine` | `CinemachineCameraOutput` | 显式引用；仅在受支持 Cinemachine 版本下编译 |
| `com.cyclone-games.gameplay-framework-factory` | `CycloneGames.GameplayFramework.Runtime.Integrations.Factory` | `FactoryActorLifetime` | 安装 companion 与 Factory；显式引用 |
| `com.cyclone-games.gameplay-framework-asset-management` | `CycloneGames.GameplayFramework.Runtime.Integrations.AssetManagement` | `AssetManagementWorldSettingsReferenceResolver` | 安装 companion；显式引用 |
| `com.cyclone-games.gameplay-framework-gameplay-abilities` | `CycloneGames.GameplayFramework.Runtime.Integrations.GameplayAbilities` | AbilitySystem provider 与 Actor-info helper | 安装 companion；显式引用 |
| `com.cyclone-games.gameplay-framework-gameplay-tags` | `CycloneGames.GameplayFramework.Runtime.Integrations.GameplayTags` | Actor tag-container extension method | 安装 companion；显式引用 |
| `com.cyclone-games.gameplay-framework-networking` | `CycloneGames.GameplayFramework.Networking.Core` | 纯 protocol、security-policy composition、Actor migration codec 与 damage validation | 安装 companion 与 Networking；protocol code 显式引用 |
| `com.cyclone-games.gameplay-framework-networking` | `CycloneGames.GameplayFramework.Networking.Runtime` | Actor capture/apply、共享 replication capture 与 Runtime session adapter | Unity replication code 显式引用 |
| GameplayFramework package | `CycloneGames.GameplayFramework.Runtime.Integrations.Navigathena` | `ISceneTransitionHandler` adapter | 显式引用；条件编译 |

## Factory Actor Lifetime

Factory companion 把 Factory 的 `IUnityObjectLifetime` 适配为 core `IActorLifetime`。通过 `GameplayWorldComposition` 或直接向 `GameInstance` 提供 `FactoryActorLifetime`。World 仍是 created Actor instance 的唯一 owner，并为每次成功创建配对一次 release。该边界用于 creation/destruction policy，不会让已进入终态的 Actor instance 变为可复用对象。以 UPM 安装时，companion 声明的 GameplayFramework 与 Factory dependency 由 Package Manager 解析；嵌入 `Assets` 时，物理隔离的 asmdef 直接引用两个模块，不需要 PlayerSettings define。

## AssetManagement

WorldSettings entry 使用 `AssetReference` 时安装 AssetManagement companion。显式组合 `IAssetPackage`，并通过 `GameplayWorldComposition` 或直接向 GameInstance 提供 resolver。

## GameplayAbilities

在 Actor 或其组件上实现 `IAbilitySystemProvider`，然后使用：

- `TryGetAbilitySystem`；
- `InitializeAbilityActorInfo`。

Owner 和 avatar override 都是显式参数。未提供 override 时，会在可用时使用 Actor owner，并使用 Actor 作为 avatar。

GameplayAbilities companion 不负责调度 `AbilitySystemComponent.Tick`。Ability-system owner 选择自身 clock 并显式转发。需要 World 生命周期 gate 时，GameplayFramework Actor 可以从 primary Tick 转发；独立 Unity composition 可以保留专用 MonoBehaviour driver。Movement 和 physics component 继续持有自身 phase。

## GameplayTags

在 Actor GameObject 上添加 `GameObjectGameplayTagContainer`。Integration 提供：

- `TryGetGameplayTagContainer`；
- `ActorHasGameplayTag`；
- `AddGameplayTag`；
- `RemoveGameplayTag`。

Actor 的轻量 string tag 与 GameplayTags container 是独立 API。

这些 extension method 会执行 component discovery，只用于 composition、初始化和其他冷路径。需要重复检查或修改 Tag 的代码，应只调用一次 `TryGetGameplayTagContainer`，在 Actor/component lifetime 内保留返回的 container，并直接使用缓存引用。Integration 不提供隐藏的每帧缓存，也不接管 container 的所有权。

GameplayTags integration 由 sibling companion package 提供，该 companion 持有 GameplayTags dependency。GameplayFramework Core 与 Runtime 都不引用 GameplayTags。使用方从自身 asmdef 显式引用 companion integration assembly；`autoReferenced: false` 会阻止无关 assembly 隐式取得该 API。

## Networking

Networking sibling package 提供两个显式层。`CycloneGames.GameplayFramework.Networking.Core` 没有 engine reference，持有 protocol message、bound、codec、security-policy composition 与 validation。共享的 `CycloneGames.Networking.Core` 持有 replication object、observer、policy、budget 与 `NetworkReplicationPlanner`。`CycloneGames.GameplayFramework.Networking.Runtime` 持有 `NetworkGameSessionAdapter`、Actor capture/apply、replication snapshot capture，以及所有读写 Unity gameplay object 的 adapter。

`NetworkGameSessionAdapter` 可作为权威端 `IGameSession` 传入。Client replication adapter 先注册接收的 GameState Actor 并调用 `World.SetReplicatedGameState`；对每个接收的 PlayerController 和 PlayerState，先完成注册与 Controller 初始化，再调用 `World.CommitReplicatedPlayerController`。这两个 client-only commit boundary 都必须在 World owner thread 运行，并会拒绝 authority World。Transport callback 必须先完成认证并 marshal 到该线程，之后才能调用 gameplay API。

Registration 会在发布任一 identity index 前先暂存两者。Custom composed session 若无法回滚 post-commit registration failure，`NetworkGameSessionAdapter` 会保留恰好一个 recovery owner、报告 `HasRegistrationRollbackFault`，并拒绝后续 registration。修复 session 后，应先在 owner thread 调用 `TryRecoverRegistrationRollback()`，再接纳新 participant。

Protocol code 引用 Networking Core。Unity replication code 引用 Networking Runtime，以及源码直接使用的每个 GameplayFramework assembly。GameplayFramework Core 与 Runtime 都不引用 Networking companion。

Actor migration 的 transport value 位于 Networking Core。`ActorMigrationState` 使用 `NetworkVector3`、`NetworkQuaternion`、prefab definition ID、有界 readonly tag 与其他 transport-facing Actor state，不持有 Unity object reference。Networking Runtime 提供 `ActorNetworkingExtensions.CaptureMigrationState` 与 `ApplyMigrationState`，在该值与 Actor 之间转换。`CaptureReplicationObject` 会把 Actor 状态采样为共享的 `CycloneGames.Networking.Replication.NetworkReplicatedObject`，供 `NetworkReplicationPlanner` 使用。Observer 构造与 replication planning 直接使用共享 Networking contract。这些转换用于显式 replication 或 travel boundary，不应放入 Actor Tick。

## Navigathena Package 边界

Navigathena integration 要求 UPM package 名为 `com.mackysoft.navigathena`，支持范围为 `[1.1.0,2.0.0)`。GameplayFramework 的 `package.json` 不包含 Navigathena dependency，因此安装 GameplayFramework 不会同时安装 Navigathena。新的主版本需要完成 API 兼容验证后再扩展范围。

Integration asmdef 持有以下启用规则：

~~~text
versionDefines: com.mackysoft.navigathena [1.1.0,2.0.0) -> CYCLONEGAMES_HAS_NAVIGATHENA
defineConstraints: CYCLONEGAMES_HAS_NAVIGATHENA
autoReferenced: false
~~~

当 Package Manager 未解析到 Navigathena 时，integration assembly 及其测试不会参与编译。GameplayFramework Runtime、Editor 工具、sample 和核心测试均不依赖 Navigathena。无需在 PlayerSettings 中维护 scripting define。

调用 adapter 的代码应放在项目自身的 integration asmdef 中。该 asmdef 需要引用 GameplayFramework integration 和 Navigathena assembly，并配置自己的 `versionDefines`/`defineConstraints`；version define 生成的 symbol 仅作用于所属 assembly：

~~~json
{
  "name": "Game.Runtime.Integrations.Navigathena",
  "references": [
    "CycloneGames.GameplayFramework.Runtime",
    "CycloneGames.GameplayFramework.Runtime.Integrations.Navigathena",
    "MackySoft.Navigathena",
    "MackySoft.Navigathena.SceneManagement"
  ],
  "autoReferenced": false,
  "defineConstraints": [
    "GAME_HAS_NAVIGATHENA"
  ],
  "versionDefines": [
    {
      "name": "com.mackysoft.navigathena",
      "expression": "[1.1.0,2.0.0)",
      "define": "GAME_HAS_NAVIGATHENA"
    }
  ]
}
~~~

## Navigathena 最小组合

默认 adapter 将 `ISceneTransitionHandler` 接收的 string 作为 built-in scene name。它向 Navigathena 传递 null transition director，使 `StandardSceneNavigator` 使用自身配置的默认转场。

~~~csharp
public static GameInstance CreateGameInstance(ISceneNavigator sceneNavigator)
{
    var sceneTransitions =
        new NavigathenaSceneTransitionHandler(sceneNavigator);

    return new GameInstance(
        new UnityActorLifetime(),
        localPlayerCount: 1,
        referenceResolver: null,
        sceneTransitionHandler: sceneTransitions);
}
~~~

World 进入 Playing 后，authority 端代码可以请求关卡 travel：

~~~csharp
await world.GameMode.TravelToLevel("Stage02");
~~~

该调用是 travel 的 commit boundary。调用前先决定是否继续；操作开始后会停止当前 World，并以 `CancellationToken.None` 调用 adapter，因此 caller cancellation 不能中断 shutdown 或 navigation。目标 scene 的 composition root 负责启动自身 World。Gameplay travel 发生前，应按照 Navigathena 的生命周期初始化传入的 `ISceneNavigator`。

## 通过 Host 组合 Navigathena

由 `GameplayWorldHost` 持有 GameInstance 时，需要在 Host 启动前通过 composition 提供 Navigator：

~~~csharp
var sceneTransitions =
    new NavigathenaSceneTransitionHandler(sceneNavigator);

host.Configure(new GameplayWorldComposition(
    new UnityActorLifetime(),
    terminalCleanupOwner,
    sceneTransitionHandler: sceneTransitions));
~~~

项目 composition root 应在 Unity 调用 Host 的 `Start` 前执行 `Configure`。如果无法保证该顺序，请关闭 **Auto Start**，完成配置后再调用 `StartWorldAsync`。`GameplayWorldHost` 是 sealed；integration 通过 `GameplayWorldComposition` 完成，不通过继承完成。

## 自定义 Navigathena Request

`NavigathenaLoadSceneRequestFactory` 会在每次 Change、Push 和 Replace 时接收操作类型与 scene key。它返回完整的 Navigathena `LoadSceneRequest`，因此同一 adapter 可以选择自定义 scene identifier、transition director、scene data 和 interrupt operation，而不会把这些类型加入 GameplayFramework 核心契约。

~~~csharp
public static ISceneTransitionHandler CreateSceneTransitions(
    ISceneNavigator navigator,
    Func<string, ISceneIdentifier> resolveScene,
    ITransitionDirector levelTransition,
    ITransitionDirector overlayTransition,
    ISceneData travelData,
    IAsyncOperation interruptOperation)
{
    LoadSceneRequest CreateLoadRequest(
        NavigathenaSceneTransitionOperation operation,
        string sceneKey)
    {
        ITransitionDirector transition =
            operation == NavigathenaSceneTransitionOperation.Push
                ? overlayTransition
                : levelTransition;

        return new LoadSceneRequest(
            resolveScene(sceneKey),
            transition,
            travelData,
            interruptOperation);
    }

    return new NavigathenaSceneTransitionHandler(
        navigator,
        CreateLoadRequest,
        () => new PopSceneRequest(
            overlayTransition,
            interruptOperation));
}
~~~

Scene key 是产品侧输入。Resolver 应在构造 identifier 前拒绝未知或格式错误的 key。Navigathena history、`Reload`、直接进度报告，以及 `ISceneTransitionHandler` 范围之外的 navigation 操作，仍可通过注入的 `ISceneNavigator` 使用。

Integration asmdef 直接引用其依赖 assembly。Companion package 持有自身依赖；gated core integration 会在受支持的可选依赖缺失时退出编译。

## Editor 工具

| 工具 | 功能 |
| --- | --- |
| Actor Inspector | Serialized Actor 字段、primary Tick authoring、派生字段、多对象编辑、Runtime 生命周期和 Tick 状态，以及 Play Mode Tick 启用/禁用控制 |
| ActorTag drawer | 为标记 `ActorTagAttribute` 的字段提供可搜索选择 |
| WorldSettings Inspector | 必需/可选概览、Direct/Asset/Path authoring、校验按钮 |
| GameplayWorldHost Inspector | WorldSettings 与 external-resolver 提示、explicit-composition 状态、有效 local-player count、Runtime 状态和 Start/Stop 控制 |
| GameMode Inspector | Runtime mode state 和带 Ping 的 PlayerController roster |
| PlayerStart Inspector | 可配置 3D、side-scroller 和 top-down scene gizmo |
| CameraManager Inspector | Configured/active output、owner、pose、blend、view target、mode 和 FOV telemetry |
| CinemachineCameraOutput Inspector | Integration 参与编译时显示可选 active CinemachineCamera 与 CinemachineBrain telemetry |
| CameraActionStateBehaviour Inspector | 条件式 enter/exit/progress authoring 和容量说明 |
| Camera Debug Window | 使用实测 realtime sample interval 的 buffered camera telemetry、graph 和可配置 alert |
| World Debugger | Host、World、session、Actor admission/allocated-capacity/peak/rejection 诊断、各 phase Tick count 和每页 32 项的 indexed Actor registration |
| Project Validation | 只读扫描 WorldSettings asset 与已加载 Scene 中的 Host，包括同 Scene auto-start conflict 检测和 external-resolver composition 要求 |

通过以下菜单打开 camera window：

~~~text
Tools > CycloneGames > GameplayFramework > Camera Debug Window
~~~

World 和 authoring 工具入口：

~~~text
Tools > CycloneGames > GameplayFramework > World Debugger
Tools > CycloneGames > GameplayFramework > Project Validation
~~~

该 window 只在 Play Mode 采样。Sampling mode 包括 Off、Basic 和 Full。采样率可配置为 5 到 120 Hz。内存 ring buffer 可配置为 120 到 2048 个 sample，默认为 600。Full mode 使用两次成功采样之间实测的 `realtimeSinceStartupAsDouble` interval 计算 linear/angular speed，因此 Editor scheduling delay 不会被误当作配置的 nominal interval。Alert threshold 覆盖 FOV delta、blend remaining time、blend stall 和 motion speed。

World Debugger 每个可见 page 最多读取 32 个 dense registration index，不会物化 World-wide Actor snapshot。Automatic Host binding 只在 hierarchy change 或显式 **Find Loaded Host** 操作时刷新，避免在 repaint path 反复进行 scene-wide search。Project Validation 按 loaded Scene 对 enabled auto-start Host 分组；只有多个 Host 会在同一个 Scene-scoped Actor domain 内 auto-start 时才报告 conflict。

Editor 诊断仅用于观测。将诊断结果作为发布依据前，必须在目标 Player 和 Profiler 中验证性能。

## 持久化与数据所有权

框架不会写入 Runtime save file 或 preference key。

| 数据 | Owner | 模块提供的存储 | 版本控制 | 生命周期与清理 |
| --- | --- | --- | --- | --- |
| WorldSettings | 项目 authoring | 每个 class entry 保存一个 direct prefab 或一个 `AssetLocation` 的 ScriptableObject asset | 通常纳入 | 通过 serialized asset 编辑并校验 |
| Actor phase 和 startup Tick flag | Scene/prefab authoring | Serialized MonoBehaviour 字段 | 通常纳入 | 通过 Actor Inspector 编辑；临时变更使用 Runtime API |
| GameModeConfig、PawnConfig、CameraProfile | 项目 authoring | ScriptableObject asset | 通常纳入 | 通过对应 Inspector 编辑与校验；分配的 PawnConfig 会在 Pawn Awake 时应用 |
| CameraActionPreset、CameraActionMap | 项目 authoring | ScriptableObject asset | 通常纳入 | 保持 action key 与使用方配置一致 |
| `IWorldDefinition` view 与内部 definition owner | World Runtime | 仅内存 | 否 | Public view 只读；分阶段 World shutdown 会按逆序释放内部 owner 注册的 resolver resource |
| GameplayWorldTerminalCleanupRegistry | Application Runtime composition | 仅内存 | 否 | 保留未完成 GameInstance 供 owner-thread retry；只有 `TryCleanupAll()` 返回 true 后才能释放 |
| GameplayWorldHost、GameInstance、LocalPlayer、World | Runtime composition | 仅内存 | 否 | Host 在 World startup 前注册；显式 Stop/Dispose 或 terminal-owner retry 完成分阶段 cleanup |
| CameraOutputLeaseArbiter ownership registry | Runtime composition | 仅内存 | 否 | 随每个 World shutdown 释放 entry；全部共享 World 停止后丢弃 |
| PlayerStateSnapshot | Save/network adapter | Core 内存值 | 取决于 adapter | Restore 前校验 persistence 或 protocol envelope |
| MatchStateSnapshot | Save/network adapter 与 clock owner | 不包含 schema envelope 的 Core 内存值 | 取决于 adapter | 仅在兼容 clock epoch 与已校验产品格式中恢复 |
| Camera debug sample | CameraDebugWindow | 仅 Editor 内存 | 否 | 清空 buffer，或关闭/重新加载 window |
| World Debugger 和 Project Validation 状态 | Editor window | 仅 Editor 内存 | 否 | 关闭或重载窗口；不写入 EditorPrefs 或 SessionState |

对于存档数据：

1. 在受控边界捕获 `PlayerStateSnapshot` 或 `MatchStateSnapshot`；
2. 把该值传给专用 save service；
3. 包含由 save service 拥有的 slot、format 与 integrity metadata；
4. 原子写入平台 persistent-data location；
5. 反序列化前校验大小和完整性；
6. 按当前 build 的产品格式校验 payload；
7. 调用对应的 `TryRestore...` API 并处理 error，包括 match-clock epoch rejection。

应选择并验证在目标 backend 上支持 readonly snapshot property 的 serializer；Unity `JsonUtility` 不会直接序列化这些 contract。两个 Core snapshot 都不携带 storage schema version；format identification 与 compatibility 由 save 或 protocol envelope 持有。

## 性能、线程与平台说明

## 线程所有权

- GameInstance 和 World 修改由单一 owner thread 执行。
- GameInstance 记录构造线程 ID。
- GameInstance/World live-state read、collection view、registry query 与 GameState Runtime API 都会在访问 mutable state 前校验同一个 owner。`World.Definition` 返回 readonly `IWorldDefinition`，通过 retained definition view 读取每个 property 时也会重复执行同一 owner-thread check。
- `LocalPlayers`、`PlayerControllers`、`PlayerStarts` 与 `PlayerArray` 暴露 live `OwnerThreadReadOnlyList<T>` view；即使 view 或 enumerator 已被保留，其 count、indexer、enumerator 创建、`Current` 与 `MoveNext` 仍会重复校验 owner。`LocalPlayer.PlayerController` 的每次读取与内部赋值也会执行 guard。
- CameraContext 会记录构造线程。其 live getter、view-target/mode mutation、`Clear` 与 evaluation scope 都会重复执行 lock-free、allocation-free 的 thread-ID check；只有 immutable `Owner` 与 `MaxCameraModes` 不需要该 live-state guard。
- 每个 Actor 捕获不可迁移的 lifecycle owner thread；注册到 World 后，mutation 会委托给 World owner-thread check。Tick dispatch、phase change、Runtime enable change 与首次 CameraContext access 都遵守该 contract。
- CameraManager 会在任何 Unity-object lookup 前校验每个 public live-state/output getter 与 public mutation/evaluation API，包括通过 retained reference 访问。
- Network、file 和 asset callback 在修改框架状态前必须 marshal 到 Unity main thread。
- Unity object 与 camera-output 操作运行在 Unity main thread；可选 camera backend 遵循同一规则。
- `CameraOutputLeaseArbiter` 会记录构造线程；共享它的每个 World 都在该 owner thread 获取和释放 lease。
- WorldSettings resolver I/O 可以在其他线程完成。每次调用都必须在第一个 failure point 前通过 `IWorldSettingsLeaseRegistrar` 注册最多一个 owner；多个 backend handle 应归属于一个预先创建的 composite owner。Result validation、ownership transfer 与 rollback 会无 cancellation 地 marshal 回 owner thread。`WorldSettingsAssetLoadResult<T>` 不携带 lease，产品代码只接收 readonly `IWorldDefinition` view，内部 disposal 仍是分阶段 World cleanup 的职责。
- `ParticipantRoster` 与 `GameSession` 都把构造线程记录为 single owner，不添加 lock。
- `MatchStateMachine` 记录构造线程；成功的 `TryRestore` 会创建由执行 restore 的线程持有的 state machine。
- 对三者可变状态的读取与所有 mutation 都会校验 owner；跨线程访问以 `InvalidOperationException` 失败，不会读取可能不一致的 roster、match clock 或 Runtime binding。
- Immutable limit value 与 static validation/transition-policy function 不读取可变 instance state。Worker result 仍须 marshal 到 owner，之后才能访问 live roster、match state machine 或 session。
- Async API 使用 UniTask，并在启动和 asset resolution 期间传播 cancellation。World initialization 会链接 caller、GameInstance 和 World lifetime token；开始 shutdown 会取消 pending async login，阻止 startup 继续提交。随后 Stop 与 shutdown 会运行到完成，不接收 cancellation token。

## 有界结构

| 结构/输入 | 限制或默认值 |
| --- | --- |
| LocalPlayer 槽位 | 最多 8 |
| World Actor registration | 由 `WorldRuntimeLimits.MaximumActorCount` 配置；不会超过 `WorldRuntimeLimits.MaximumSupportedActorCount` |
| World collection 初始容量 | Actor 128、Update 128、FixedUpdate 32、LateUpdate 32；每项都会 cap 到 configured Actor maximum |
| Actor string tag | 最多 64 个；每个最多 128 个字符 |
| 登录文本输入 | name/address/options 分别为 64/256/1024 个字符 |
| GameSession 参与者总数 | 最多 100,000 |
| CameraContext mode | 每个 context 固定；默认 8 |
| CameraManager post-processor | 最多 16 |
| `CameraOutputResourceSet` resource | 每个 snapshot 为 1 到 `CameraOutputLimits.MaximumResourceCount`（4）个 |
| CameraActionStateBehaviour tracking | 最多 8 个 Animator/layer pair |
| CameraActionBinding active/pool count | 可配置；默认各 8，硬上限各 64 |
| CameraActionMap / inline action / Timeline mapping entry | 各自硬上限 256 |
| Actor primary Tick phase | 每个 Actor 一个 phase；热路径 registry size 取决于 Runtime-enabled Actor 数量 |

`WorldRuntimeLimits.MaximumSupportedActorCount` 是 implementation safety ceiling，不是产品预算。通过 `WorldRuntimeLimits` 定义经过测量的单 World maximum 与 initial capacity，使用 `Try*` API 处理可恢复拒绝，并监测 peak/rejection 诊断。Roster growth 由 GameSession limit 单独约束。

## 分配点

性能分析时应检查以下 cold path 或 boundary operation：

- World construction 预留 configured initial collection capacity；
- configured World Actor-source collection，以及超过 initial capacity 后的 collection growth；
- camera-output arbiter ownership registry 超过 configured initial capacity 后的增长；
- WorldSettings resolution 和 lease array 创建；
- PlayerState snapshot capture 之后的 persistence/serializer 工作；
- Actor tag 和 renderer buffer 首次使用；
- Actor lifespan cancellation source 创建；
- point/radial damage observer 与 `OnDestroyed` subscription change；这些操作会发布 copy-on-write array，warmed damage dispatch 与 terminal destruction 都会复用已发布 array，不创建 dispatch snapshot；
- Actor 注册期间的 Tick registry 和可复用 snapshot capacity growth；
- CameraContext 构造；
- 显式 CameraActionMap warmup 与原子 lookup snapshot 构造；
- CameraActionBinding pool 为空时创建 mode；
- timed Animation Event 的 string parsing；
- 诊断 window buffer resize。

Actor Tick dispatch 遍历可复用 phase snapshot，不扫描 Tick phase 为 None 的 Actor。Core rule composition 不会创建每 Actor mirror object，也没有逐帧同步 pass：一个 roster 属于一个 GameSession，一个 state machine 属于一个 GameState。Dense registry、固定 camera array 与可复用 Tick collection 用于降低容量稳定后的 steady-state allocation。Startup、Actor create/release、snapshot serialization、resolver、logging backend、用户 callback、可选 integration 与 collection growth 仍可能分配。模块不声明全局 zero-GC；必须使用代表性 workload 在目标硬件上进行 allocation profiling。

## Player、IL2CPP 与 Server Build

- `CycloneGames.GameplayFramework.Core` 设置 `noEngineReferences: true`，只包含不依赖 engine 的规则与值类型。
- `CycloneGames.GameplayFramework.Runtime` 引用 Core、UnityEngine、Mathematics、UniTask 与 Logging contract。Cinemachine、Factory、AssetManagement、GameplayAbilities、GameplayTags 与 Networking 保持隔离在可选 integration 或 companion assembly 中。
- GameplayWorldHost 使用独立的 sealed early/late MonoBehaviour driver。直接组合 GameInstance 时必须提供等价 loop owner。
- PlayerStateSnapshot 序列化由外部提供。基于反射的 serializer 可能需要 AOT metadata 或 link preservation。
- DedicatedServer mode 会抑制自动本地登录，但 Runtime assembly 仍包含其声明依赖。
- Client mode 本身不提供 replication。
- Mono、IL2CPP、managed stripping、headless/server 和每个目标平台都需要代表性 Player build 验证。

Owner-thread enforcement 与有界输入提供一致的 failure rule，但框架不会让 Unity physics、floating-point result、Actor-source order、用户 callback 或第三方 integration 在不同硬件上自动具备确定性。需要 lockstep 或 replay determinism 的产品，必须在该 gameplay-flow 层之上提供 deterministic simulation model、clock、ordering policy、numeric policy 与目标平台验证。

## 由简到深示例

## 不创建 Unity Object 使用 Core 规则

引用 `CycloneGames.GameplayFramework.Core` 并导入 `CycloneGames.GameplayFramework.Core`。Roster 可以在不创建 GameObject 的条件下校验并提交有界参与者 membership：

~~~csharp
var roster = new ParticipantRoster(
    maximumPlayers: 2,
    maximumSpectators: 1);

ParticipantRegistrationResult registration = roster.Register(
    participantId: 42,
    category: ParticipantCategory.Player);

if (registration != ParticipantRegistrationResult.Success)
{
    throw new InvalidOperationException(
        $"Participant registration failed: {registration}");
}
~~~

创建 roster 的线程持有它。`EvaluateRegistration`、`Register`、`Remove`、`ChangeCategory`、`Contains`、`TryGetCategory` 与 `AtCapacity` 都会校验 owner。

Match state machine 接收应用持有、属于一个显式 epoch 的 monotonic timestamp：

~~~csharp
Guid clockEpoch = Guid.NewGuid();
var enteringAt = new MatchTimestamp(clockEpoch, 10d);
var waitingAt = new MatchTimestamp(clockEpoch, 11d);
var startedAt = new MatchTimestamp(clockEpoch, 12d);
var capturedAt = new MatchTimestamp(clockEpoch, 15.5d);

var match = new MatchStateMachine(
    MatchState.EnteringMap,
    in enteringAt);
match.TryTransition(MatchState.WaitingToStart, in waitingAt);
match.TryTransition(MatchState.InProgress, in startedAt);

double elapsedSeconds = match.GetElapsedSeconds(in capturedAt);
MatchStateSnapshot snapshot = match.CaptureSnapshot(in capturedAt);
~~~

Core 不读取 Unity time，也不调度 update。Runtime GameState 读取 composition 提供的 `IMatchClock`；纯 simulation 或 server 提供自己的 epoch 与 monotonic clock。只有 timebase 保持连续时才应复用同一个 epoch。

## 查询 World Actor

~~~csharp
if (world.TryGetActor<PlayerStart>(out PlayerStart start))
{
    Vector3 startLocation = start.GetActorLocation();
}
~~~

Type lookup 适合发现，不适合确定性选择。产品选择应使用显式 identifier 或 policy。

## 创建可选参与 Tick 的 Actor

~~~csharp
public sealed class RotatingActor : Actor
{
    [SerializeField] private Vector3 RotationAxis = Vector3.up;
    [SerializeField, Min(0f)] private float DegreesPerSecond = 45f;

    protected override void Awake()
    {
        base.Awake();
        ConfigureActorTick(
            ActorTickPhase.Update,
            startWithTickEnabled: true);
    }

    protected override void Tick(float deltaSeconds)
    {
        if (RotationAxis.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        transform.Rotate(
            RotationAxis.normalized,
            DegreesPerSecond * deltaSeconds,
            Space.Self);
    }
}
~~~

可以把该 component 添加到 scene object，也可以通过 World spawn。World 只会在 BeginPlay 后开始 dispatch。调用 `SetActorTickEnabled(false)` 可以暂停该 Actor，而无需禁用 GameObject；调用 `SetActorTickPhase` 可以在 owner thread 上切换 phase。[CycloneGames.GameplayFramework.Sample](../CycloneGames.GameplayFramework.Sample/README.SCH.md) 包提供可编译的对应示例：`Samples/Sample.PureUnity/UnitySampleRotatingActor.cs`。

## 转发直接组合的 GameInstance

`GameplayWorldHost` 已经持有这组转发。自定义 composition root 应在自身拥有的每个 phase 中调用同一个 instance 一次：

~~~csharp
private void Update()
{
    gameInstance?.Tick(ActorTickPhase.Update, Time.deltaTime);
}

private void FixedUpdate()
{
    gameInstance?.Tick(ActorTickPhase.FixedUpdate, Time.fixedDeltaTime);
}

private void LateUpdate()
{
    gameInstance?.Tick(ActorTickPhase.LateUpdate, Time.deltaTime);
}
~~~

存在 GameplayWorldHost 时不要添加第二个 forwarder。Headless host 可以从显式 loop 调用同一 API，但 delta 必须经过校验、有限且非负。显式 Tick 本身不会使 gameplay 具备确定性。

## Deferred Spawn 与 Possession

~~~csharp
Pawn pawn = world.SpawnActorDeferred(pawnPrefab);
bool committed = false;

try
{
    pawn.SetPawnConfig(pawnConfig);
    pawn.SetActorLocationAndRotation(spawnPosition, spawnRotation);

    if (!controller.TryPossess(pawn, out string error))
    {
        throw new InvalidOperationException(error);
    }

    world.FinishSpawningActor(pawn);
    committed = true;
}
finally
{
    if (!committed && world.IsActorRegistered(pawn))
    {
        if (ReferenceEquals(controller.GetPawn(), pawn))
        {
            controller.UnPossess();
        }

        world.DestroyActor(pawn, EndPlayReason.InitializationFailure);
    }
}
~~~

Controller 必须已经注册并针对同一 World 完成初始化。

## 权威端远程登录

~~~csharp
PlayerLoginRequest request = new PlayerLoginRequest(
    playerId: authenticatedPlayerId,
    playerName: validatedDisplayName,
    isSpectator: false,
    remoteAddress: normalizedAddress,
    options: validatedOptions,
    isLocal: false);

PlayerLoginResult result = await world.GameMode.LoginAsync(
    request,
    localPlayer: null,
    cancellationToken);

if (!result.Succeeded)
{
    throw new InvalidOperationException(
        $"Login failed with {result.Status}: {result.Error}");
}

PlayerController remoteController = result.PlayerController;
~~~

Authentication 和 transport check 必须在调用前完成。该调用应在 World owner thread 执行。

## 捕获与恢复参与者状态

~~~csharp
PlayerStateSnapshot snapshot = sourcePlayerState.CaptureSnapshot();

if (!targetPlayerState.TryRestoreSnapshot(snapshot, out string error))
{
    throw new InvalidDataException(error);
}
~~~

`PlayerStateSnapshot` 是 readonly Core value；`CaptureSnapshot` 与 `TryRestoreSnapshot` 是 Runtime facade API。持久化 integration 持有 file path、serialization envelope、atomic replace、integrity 与 encryption policy。

## 捕获与恢复 Match State

~~~csharp
MatchStateSnapshot snapshot = sourceGameState.CaptureMatchStateSnapshot();

if (!targetGameState.TryRestoreMatchStateSnapshot(in snapshot, out string error))
{
    throw new InvalidDataException(error);
}
~~~

Target GameState 必须使用与 snapshot 相同 epoch 的 clock，且当前 timestamp 不得早于 `CapturedTimestamp`。负责转移 snapshot 的 adapter 持有 storage/protocol schema，并负责该 clock domain 的连续性。

## 校验轻量 Actor Tag

Core 提供与 Runtime Actor operation 相同的有界 tag validation：

~~~csharp
if (!ActorTagLimits.TryValidate(tag, out ActorTagValidationResult result))
{
    throw new ArgumentException($"Invalid Actor tag: {result}", nameof(tag));
}
~~~

`NullOrWhiteSpace` 与 `TooLong` 是显式 validation result。Actor 在添加或替换 tag 时还会执行 `ActorTagLimits.MaximumTagCount`。

## 自定义 Camera Mode

~~~csharp
public sealed class ShoulderOffsetCameraMode : CameraMode
{
    private readonly Vector3 localOffset;

    public ShoulderOffsetCameraMode(Vector3 localOffset)
    {
        this.localOffset = localOffset;
    }

    public override float BlendDuration => 0.12f;

    public override CameraPose Evaluate(
        CameraContext context,
        in CameraPose basePose,
        float deltaTime)
    {
        Vector3 offset = basePose.Rotation * localOffset;
        return new CameraPose(
            basePose.Position + offset,
            basePose.Rotation,
            basePose.Fov);
    }
}

CameraMode mode =
    new ShoulderOffsetCameraMode(new Vector3(0.45f, 0f, 0f));

if (!playerController.TryPushCameraMode(mode))
{
    throw new InvalidOperationException(
        "The camera mode stack rejected the mode.");
}
~~~

拥有该 action 的流程结束时，应移除同一个 mode instance。

## 验证

## EditMode 测试

Core test assembly 覆盖：

- participant capacity、重复 identity、register、remove 与 spectator-category accounting；
- 有界 login request 与 `PlayerLoginStatus` value；
- match-state transition、epoch validation、elapsed-time accounting、snapshot capture/restore、restore 时的 owner-thread transfer 与 reset rule；
- 不引用 UnityEngine 的 World limit、Actor admission snapshot、player snapshot 与 Actor-tag bound。

Unity EditMode test assembly 覆盖：

- World mode 与 invalid-value rejection、startup rollback、client GameState/PlayerController commit boundary、scoped Actor-source discovery、parallel Scene isolation、non-owned Actor unregistration/复用、可信 local login 校验、有界 admission 与 participant-staging failure result、分阶段 participant/GameMode terminal cleanup、logout、保留 live view/enumerator 后的 owner-thread enforcement、`Stopping` retry、`WorldShutdownIncompleteException`，以及最终 CurrentWorld 清理；
- terminal Actor-lifetime pairing 与分阶段 Actor teardown，覆盖正常销毁、spawn failure、self-destruction、shutdown、throwing release、retained cleanup owner，以及 direct 或 nested OOM；
- WorldSettings 校验、single-location external reference、单 owner `IWorldSettingsLeaseRegistrar`、composite-handle ownership、result 不携带 lease、worker completion marshal 回 owner thread、startup cancellation、quarantine 与可重试 lease disposal；
- GameplayWorldHost composition、独立固定容量 terminal-cleanup ownership、startup 前 registration、预先取消与 pending-start cancellation、await 期间销毁、application-lifetime transfer、fault retry、reentrant-start rejection、不可变 WorldRuntimeLimits、Actor admission/allocated-capacity/peak/rejection 诊断、索引式 World 检查、自定义 Inspector 和项目校验；
- Actor tag、readonly damage-event validation 与 `in` dispatch、copy-on-write damage observer、typed/generic receiver 与逐 observer 的 non-OOM fault isolation、committed damage return、direct/nested OOM immediate propagation、allocation-free published `OnDestroyed` dispatch、base cleanup 必达、staged lifespan-source ownership、possession、Pawn input、PawnConfig application/validation、primary Tick phase、Runtime gate、mutation safety、re-entry rejection、exception isolation、不可迁移 lifecycle-owner capture，以及 bound/unbound owner-thread enforcement；
- PlayerState snapshot、session identity lock、atomic spectator change 和 post-commit Pawn notification；
- GameState transition、registration-time BeginPlay 前的 clock 配置、custom match-clock composition、committed-state observer isolation 与 OOM guard reset、match snapshot 和 World-scoped PlayerStart；
- CameraContext capacity、retained-context owner-thread enforcement、transactional mode change、OOM 传播前的 lifecycle-fault retention、frozen evaluation、boolean `Clear` recovery、PlayerController terminal retry ownership、Unity owner fake-null 后的 CameraActionBinding committed-context 与 deferred-removal cleanup、pool ownership、evaluation mutation guard、deferred clear、teardown order、view-target policy 和 action limit；
- readonly CameraPose validation、last-known-good containment、allocation-free built-in camera curve、无副作用 output discovery、immutable resource-snapshot validation、使用 leased snapshot activation、core UnityCameraOutput、atomic multi-resource ownership、shared arbiter 对 parallel World 的排他、OOM 传播前尝试全部 unique lease、deactivation 失败后的 lease retention、独立 Cinemachine-state restoration、lease-fault reporting、destroyed-resource handling、reset、replacement、teardown 与 failure isolation；
- CameraContext、GameSession 和 1,000 个 opt-in Actor Tick 性能 benchmark；
- 安装受支持 Navigathena package 时的 request 映射、自定义、校验和 cancellation 转发。

从 Unity Test Runner 运行：

~~~text
Window > General > Test Runner > EditMode
Assembly: CycloneGames.GameplayFramework.Core.Tests.Editor
Assembly: CycloneGames.GameplayFramework.Tests.Editor
~~~

安装 Navigathena `[1.1.0,2.0.0)` 后，还需要运行：

~~~text
Assembly: CycloneGames.GameplayFramework.Integrations.Navigathena.Tests.Editor
~~~

未安装 Navigathena 时，确认 integration assembly 与 test assembly 均未出现在 `Library/ScriptAssemblies` 中，然后运行上述 Core 与 Unity package test assembly。

产品包含哪些可选 integration 与 companion，就运行对应测试：

| 能力 | EditMode test assembly |
| --- | --- |
| Cinemachine output | `CycloneGames.GameplayFramework.Integrations.Cinemachine.Tests.Editor` |
| Factory Actor lifetime | `CycloneGames.GameplayFramework.Integrations.Factory.Tests.Editor` |
| AssetManagement resolver | `CycloneGames.GameplayFramework.Integrations.AssetManagement.Tests.Editor` |
| GameplayAbilities bridge | `CycloneGames.GameplayFramework.Integrations.GameplayAbilities.Tests.Editor` |
| GameplayTags bridge | `CycloneGames.GameplayFramework.Integrations.GameplayTags.Tests.Editor` |
| Networking protocol 与 rule layer | `CycloneGames.GameplayFramework.Networking.Core.Tests.Editor` |
| Networking Unity adapter | `CycloneGames.GameplayFramework.Networking.Runtime.Tests.Editor` |

对于 UPM 使用方，GameplayFramework package 需要在可选 package 全部缺失时验证一次，并在每个已选 integration dependency 存在时分别验证。缺失可选依赖不得阻止 Core、Runtime 或 Editor assembly 编译。

Batchmode 示例：

运行命令前先创建 `<repo-root>/UnityStarter/TestResults`，或者把两个输出路径替换为已存在且可写的目录。

~~~powershell
<unity-editor> -batchmode -nographics -projectPath "<repo-root>/UnityStarter" -runTests -testPlatform EditMode -assemblyNames "CycloneGames.GameplayFramework.Core.Tests.Editor;CycloneGames.GameplayFramework.Tests.Editor" -testResults "<repo-root>/UnityStarter/TestResults/GameplayFramework.EditMode.xml" -logFile "<repo-root>/UnityStarter/TestResults/GameplayFramework.EditMode.log"
~~~

## PlayMode 测试

PlayMode assembly 验证 auto-start Host 会创建 Playing World、只发现 Host 自身 Scene 中的 Actor、创建独立 early/late driver、按 configured framework phase 包围普通 MonoBehaviour 的 Update/LateUpdate callback、转发 Update/FixedUpdate/LateUpdate Actor Tick phase、Host disabled 时停止转发、externally destroyed World-owned Actor 只释放一次，并随 Host GameObject dispose World。

~~~text
Window > General > Test Runner > PlayMode
Assembly: CycloneGames.GameplayFramework.Tests.PlayMode
~~~

## Editor 手动 Smoke Test

1. Reimport 或 reload 项目，确认 Runtime、Editor、sample 和 test assembly 编译。
2. 打开 PureUnity sample scene，并确认其 Camera 与 Light GameObject 不包含可选 package component。
3. 确认 GameplayWorldHost 引用了 UnitySampleWorldSettings，以及具有可用 capacity、位于独立 root 的 GameplayWorldTerminalCleanupOwner。
4. 保持在 Edit Mode，将 `UnitySampleRotatingActor` 添加到一个 scene GameObject，并保存 scene。
5. 进入 Play Mode。
6. 验证 World 为 Playing，且本地 Controller 拥有 PlayerState 和 Pawn。
7. 验证本地 CameraManager 拥有 configured `UnityCameraOutput`、向目标 Camera 应用 pose/FOV，并在 stop 时释放 output。
8. 确认 sample Actor 仅在 World 为 Playing 时旋转。
9. 打开 World Debugger，检查 World、configured Actor admission limit、allocated capacity、peak/rejection counter、各 phase Tick count 和分页 Actor registration。
10. 在 sample Actor Inspector 中点击 `Disable Runtime Tick`，确认旋转停止、Tick Enabled 诊断发生变化且 Actor 仍保持注册；随后点击 `Enable Runtime Tick` 恢复旋转。
11. 运行 Project Validation，并确认 sample 没有配置错误。
12. 打开 Camera Debug Window，观察 pose/blend 数据。
13. 退出 Play Mode，确认没有遗留参与者、Tick、camera-mode 或 terminal-cleanup registration 状态。

产品包含 Cinemachine 时，使用 `CinemachineCameraOutput` 重复 camera 检查：显式分配 Camera 与 Brain，或在 Scene 恰好各包含一个对应 component 时启用 **Allow Scene Discovery**。确认 manual update 仅在 ownership 持有期间生效，并确认 stop 后恢复 brain update mode 与 Follow/LookAt target。

## Player 与平台验证

对每个发布目标：

1. 在 Build Settings 中加入项目 Runtime composition root 和必需 scene。
2. 执行 clean Player build。
3. 覆盖启动、cancellation、登录失败、logout、travel 和 application shutdown。
4. 测试 direct 和 external WorldSettings reference。
5. 在目标硬件上分析 camera、Actor 和 roster hot path。
6. 验证 IL2CPP/AOT serializer 行为和 managed stripping。
7. Server target 应在没有 LocalPlayer 的条件下运行，并检查依赖、日志和关闭。
8. 按受支持的产品矩阵，在所选 Cinemachine、Factory、AssetManagement、GameplayAbilities、GameplayTags、Networking 与 Navigathena integration 存在和缺失时分别构建。

EditMode 测试和源码检查不能证明 Player、IL2CPP、headless 或目标平台验证通过。

## 故障排查

| 现象 | 检查项 |
| --- | --- |
| “A world is already active” | 在 `StartWorldAsync` 前调用并等待 `StopWorldAsync` |
| WorldNetMode 被拒绝 | 传入 `Standalone`、`Client`、`ListenServer` 或 `DedicatedServer`；未定义 enum value 属于非法输入 |
| Host 报告 terminal-cleanup owner 缺失、与 Host 共用 root 或 capacity 已满 | 在独立 persistent root 分配 `GameplayWorldTerminalCleanupOwner`，并在 startup 前设置足够 capacity；只有 `TryCleanupAll()` 返回 true 后才能销毁它 |
| Stop/Dispose 抛出 `WorldShutdownIncompleteException` | 保留 World、GameInstance 与 terminal-cleanup owner；检查 pending-stage property，修复失败 callback 或 lifetime adapter，再在同一 owner thread 重试 |
| Owner-thread exception | 在 Actor mutation、首次 `GetCameraContext`、retained CameraManager use、`World.Definition` 或 retained `IWorldDefinition` property access、live GameInstance/World/GameState/CameraContext read、retained-view use、login、spawn 或 possession 前，marshal 到捕获的 Actor lifecycle thread 或 composition owner thread；ownership 不会迁移到发起调用的 worker |
| WorldSettings 校验失败 | 配置 GameMode、PlayerController、Pawn 和 PlayerState |
| 外部引用没有 resolver | 向 GameInstance 传入 resolver，并确认 `Supports` 对所选 source 返回 true |
| WorldSettings resolver 的 ownership registration 被拒绝 | 在第一个 await 或其他 failure point 前注册恰好一个 owner。多个 backend handle 应放入一个预先创建的 composite `IDisposable`，resolver 不得返回或 dispose 已注册 owner |
| 外部加载在 cancellation 后失败 | 从 resolver 传播 cancellation，让 WorldSettings marshal 回 owner thread 并 rollback 已注册 owner。GameInstance 会恰好一次接管 cleanup 失败的 quarantine；通过直接 disposal 或已注册 terminal-cleanup owner 重试 |
| Client World 没有 GameMode | Client mode 是非权威端；通过 network adapter 填充客户端可见状态 |
| Dedicated server 没有本地 Controller | 使用远程 `LoginAsync`；自动本地登录已禁用 |
| 登录返回 InvalidRequest | 检查 ID 和 name/address/options 边界、`IsLocal` 以及 GameInstance 中的同一个 LocalPlayer slot |
| 登录返回 Rejected | 检查 session 内 PlayerId 唯一性、产品 admission policy，以及 authoritative log 中的 `PreLogin` 或 `ApproveLogin` exception；external exception detail 会被有界处理 |
| `NetworkGameSessionAdapter.HasRegistrationRollbackFault` 为 true | 修复 custom session 的 rollback path，再在 owner thread 调用 `TryRecoverRegistrationRollback()`，之后才能接受下一次 registration |
| 登录返回 AtCapacity | 检查 GameSession player/spectator capacity 和 count |
| 登录返回 SpawnFailed | 检查 prefab reference、Actor-lifetime result、World state 和自定义初始化 callback |
| Player spawn point 不稳定 | 重写 `ChoosePlayerStart`，或传入精确 portal name |
| Possession 失败 | 注册并初始化 Controller、使用同一 World，并避免 reentrant callback |
| Movement input 没有效果 | Movement adapter 必须消费 pending vector 并应用它 |
| Pawn 初始化报告配置非法 | 分配 base eye height 为有限值、look angle 为 `[0, 180]` 内有限值的 PawnConfig；`SetPawnConfig` 不接受 null |
| TakeDamage 拒绝 event | 使用对应 typed factory 构造 DamageEvent，并确保 event-specific geometry 通过校验 |
| Actor Tick 不执行 | 确认 phase 不是 None、Runtime Tick 已启用、component active/enabled、BeginPlay 已完成、registration 不是 deferred，且 World 为 Playing |
| Actor Tick 报告重入异常 | 不要从 Actor Tick callback 调用 GameInstance.Tick 或 World.Tick；把工作推迟到下一个 owned loop phase |
| 直接组合 GameInstance 时 Actor 从不 Tick | 由 composition root 对每个必需 phase 精确转发一次；GameplayWorldHost 会自动提供该转发 |
| Movement 或 Ability 使用不同 update model | 保留模块自己的 MonoBehaviour 或显式 simulation clock；Actor Tick 是 opt-in，不替代 package-owned scheduling |
| Scene Actor 在 World barrier 外 BeginPlay | 让 composition root 早于普通 Actor Start callback 启动 |
| 直接构造的 GameInstance 没有发现 Scene Actor | 显式提供 `IWorldActorSource`，例如 `SceneWorldActorSource`；null source 表示有意不执行 scan |
| Host 从错误 Scene 发现了 Actor | 使用未配置 Host 以绑定其自身 Scene，或通过 composition 为准确的 loaded Scene 传入 `SceneWorldActorSource` |
| Ended Actor 无法加入另一个 World | non-owned scene/external Actor 必须先解绑再注册到 replacement World；World-owned Actor 不能重入 |
| GameState transition 非法 | 遵循合法 transition table，或处理 `TrySetMatchState` failure |
| Match-state snapshot restore 失败 | 确认 snapshot 有效、当前 `IMatchClock` 具有相同 epoch，且其 timestamp 未倒退到 `CapturedTimestamp` 之前 |
| 没有 CameraManager | 配置可选 prefab，并使用本地 PlayerController |
| CameraManager 没有输出 | 分配 `CameraOutputBehaviour`、调用 `SetCameraOutput`，或者明确选择只计算 pose 而不提供 presentation output |
| Camera evaluation 报告 invalid pose | 检查 custom CalcCamera、CameraMode、post-processor 或 blend-curve code；CameraManager 会保留 last-known-good pose，不发布非法数据 |
| Camera output ownership error | 确保 discovered snapshot 中的 resource 仍存活、互不重复且只被一个 CameraManager lease；activation 必须使用同一 snapshot，Cinemachine 会同时 lease Brain 与 CinemachineCamera |
| `HasOutputLeaseFault` 为 true | 停止受影响的 World，并检查 output deactivation path 与 custom arbiter；lease 会继续保留，binding 保持 fail-closed，直到 cleanup 成功或 World unbind/reset |
| Parallel World 同时获取一个 persistent camera resource | 在共同 owner thread 构造一个 `CameraOutputLeaseArbiter`，并把同一实例注入每个参与的 GameInstance 或 Host composition |
| Camera lease arbiter 报告 owner-thread error | 在所有参与 World 使用的同一 owner thread 创建并修改 shared arbiter |
| Cinemachine integration 不编译 | 确认已解析 `[3.0.0,4.0.0)` 范围内的 `com.unity.cinemachine`，并从匹配的 integration asmdef 引用 gated integration assembly |
| Cinemachine output 无法解析 resource | 显式分配 Camera 与 Brain，或 opt in Scene discovery，并让 output Scene 恰好包含一个 CinemachineCamera 与一个 CinemachineBrain |
| Host 依赖需要来自 DI | 构造 `GameplayWorldComposition` 并在 startup 前调用 `Configure`，不要继承 sealed Host |
| Actor admission 返回 false | 检查 configured `WorldRuntimeLimits.MaximumActorCount`、allocated capacity、peak count 与 rejected admission count，并按产品 policy 释放或延迟工作 |
| Camera mode push 返回 false | 检查重复实例、clearing/evaluation 状态、CameraContext capacity 和 `HasModeLifecycleFault` |
| `HasModeLifecycleFault` 为 true | 检查已记录的 CameraMode callback failure，并调用 `Clear` 重试 retained cleanup；全部 retained mode 成功 deactivate 前，mutation 与 evaluation 会保持冻结 |
| PlayerController 在 unbind 后仍保留 CameraContext | `Clear()` 返回 false 或抛出异常；检查 lifecycle log，并显式重试同一个 context；terminal `OnDestroy` 也会再次尝试 cleanup |
| Camera clear 没有立即执行 | Evaluation 期间请求的 clear 会在 evaluation scope 结束后执行；faulted mode cleanup 仍失败时会被保留，等待下一次 `Clear` |
| Camera action 返回 false | 检查 action key、preset、active-action limit、Controller resolution 和 mode-stack capacity |
| Animator progress action 未触发 | 检查 progress key、threshold、transition flag、loop policy 和 8-pair tracking capacity |
| Snapshot restore 失败 | 校验非负 ID、player-name 长度和已注册 identity/spectator lock；调用 Runtime 前先校验 persistence 或 protocol envelope |
| 产品代码无法访问 Core 类型 | 将 `CycloneGames.GameplayFramework.Core` 直接添加到 consumer asmdef |
| 纯规则 assembly 意外依赖 UnityEngine | 移除 GameplayFramework Runtime 与 Unity adapter reference，直接引用 Core |
| Networking protocol 可以编译但缺少 Actor adapter | 将 `CycloneGames.GameplayFramework.Networking.Runtime` 添加到 Unity replication asmdef |
| Travel 报告没有 handler | 在 GameInstance 中组合 `ISceneTransitionHandler` |
| Player build 中缺少 sample script | 确认 sample asmdef 包含目标平台，并在构建前解决全部编译错误 |
