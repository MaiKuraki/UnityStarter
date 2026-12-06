# GameplayFramework 游戏状态与 Camera

[English](GameplayStateAndCamera.md) | [简体中文 README](../README.SCH.md)

## GameMode 登录与 Roster

## Authority 与生命周期

GameMode 只存在于 authoritative World。其状态为：

~~~text
Uninitialized -> Initialized -> Starting -> Running -> Stopping -> Stopped
~~~

初始化会组合传入的 `IGameSession`，或者创建有界 `GameSession`。`GameModeConfig` 当前用于应用默认 spectator 规则。游戏专属配置 asset 可以继承它并重写 `ApplyTo`。

## 登录请求边界

Core `PlayerLoginRequest` 会在 Runtime 登录事务开始前强制以下限制：

| 字段 | 限制 |
| --- | --- |
| PlayerId | 不得为负数 |
| PlayerName | 最多 64 个字符 |
| RemoteAddress | 最多 256 个字符 |
| Options | 最多 1024 个字符 |
| IsLocal | 必须匹配可信 LocalPlayer slot；local request 不能包含 RemoteAddress |

构造请求前必须先对远程输入完成认证、限流、规范化和校验。修改 World 或 GameSession 的调用必须运行在 owner thread。

GameMode 要求 `request.IsLocal` 与是否传入 `localPlayer` 参数一致。传入的 LocalPlayer 必须是 `World.GameInstance` 实际拥有的同一个 slot。Network 和 remote 调用方传入 null，并把 `IsLocal` 设为 false；输入 flag 不能建立可信 local identity。

基础 `CreateLocalPlayerLoginRequest` 会把 LocalPlayer index 0 映射为 player ID 1 和名称 `LocalPlayer1`，把 `IsLocal` 设为 true，后续槽位依次递增。Local identity 来自 platform-user service 时，应重写该方法。

基础 request validation 允许 PlayerName 为 null。GameSession 强制 PlayerId 在单个 session 内唯一；account authenticity、跨 session identity 和 reconnect/rejoin ID 分配仍属于产品准入职责。`PlayerLoginResult.Error` 是诊断文本，任何网络响应都应先进行脱敏和映射。

## 事务流程

~~~mermaid
flowchart TD
    R["PlayerLoginRequest"] --> V["校验 mode、authority、cancellation、边界和可信 local slot"]
    V --> P["PreLogin / IGameSession.ApproveLogin"]
    P --> D["Deferred spawn Controller 和 PlayerState"]
    D --> O["可选本地 CameraManager 或 SpectatorPawn"]
    O --> I["初始化 PlayerController"]
    I --> SR["注册 roster entry"]
    SR --> WC["提交 PlayerController 到 World 和 LocalPlayer"]
    WC --> SP["Possess spectator，或 spawn 并 possess 默认 Pawn"]
    SP --> GS["将 PlayerState 添加到 GameState"]
    GS --> F["Finish deferred Actor"]
    F --> PL["PostLogin"]
    V -. 失败 .-> RB["返回 status"]
    P -. 拒绝 .-> RB
    D -. 失败 .-> RO["回滚 possession、roster、World 关联和 spawned Actor"]
    O -. 失败 .-> RO
    I -. 失败 .-> RO
    SR -. 失败 .-> RO
    WC -. 失败 .-> RO
    SP -. 失败 .-> RO
    GS -. 失败 .-> RO
    F -. 失败 .-> RO
    PL -. 失败 .-> RO
~~~

`PlayerLoginResult.Status` 使用 Core `PlayerLoginStatus`，并报告：

- `Success`；
- `InvalidRequest`；
- `NotAuthoritative`；
- `WorldNotAcceptingPlayers`；
- `Rejected`；
- `AtCapacity`；
- `SpawnFailed`；
- `Cancelled`。

`PostLogin` 会在关系提交且所有 deferred Actor 完成 spawn 后运行。如果 PostLogin 抛出异常，登录事务会回滚。

`PreLogin` 或 `IGameSession.ApproveLogin` 抛出的异常会在 authoritative process 内以完整 exception 记录。External result 为 `Rejected`，使用有界文本 `Player login policy evaluation failed.`，且不包含 `Exception.Message`。Admission 完成后发生的非预期 participant-staging 或 extension failure 会在内部记录，并返回 `SpawnFailed` 与有界文本 `Player login failed while preparing participant state.`。产品 network adapter 仍应将全部 result text 映射到自身 protocol-safe error catalog。

## GameSession

`GameSession` 是 sealed Runtime facade，内部组合一个 Core `ParticipantRoster`。Roster 按非负 PlayerId 建立索引，拒绝重复 identity，执行 player/spectator capacity 规则，并原子更新分类计数。Facade 在 Runtime dictionary 中保存已准入的 `PlayerController`/`PlayerState` binding，使 World cleanup 与 possession 保持直接访问。产品专属 session 行为通过 `IGameSession` 组合，包括由 DI 提供实现；GameSession transaction 不是 subclass extension point。

注册会让一个 GameSession 独占 PlayerState identity lock，直到 `UnregisterPlayer`；同一个 PlayerState 不能同时注册到另一个 session。已注册参与者的 spectator category 通过 `TrySetSpectatorStatus` 修改；该方法在 owner thread 上先提交 Core roster 变更，再把 PlayerState 与 Runtime binding 作为一次 facade 操作更新。因 identity 或 capacity 被拒绝的注册会在修改 PlayerState 前返回。会破坏已注册 entry 一致性的 PlayerId 或 spectator 直接修改会被拒绝。

容量由构造参数提供。每个容量以及两者总和都受 `ParticipantRoster.MaximumSupportedParticipants` 限制。默认实现由单线程 owner 使用。

默认 GameSession 从 GameMode prefab 接收 serialized `maxPlayers` 和 `maxSpectators`。当产品在其他位置拥有准入状态时，通过 `GameInstance.StartWorldAsync` 传入自定义 `IGameSession`。

实现 `IGameSession` 可提供产品准入和 roster callback：

- `ApproveLogin`；
- `TryRegisterPlayer`；
- `ContainsPlayer`；
- `UnregisterPlayer`；
- `TrySetSpectatorStatus`；
- `HandleMatchHasStarted`；
- `HandleMatchHasEnded`。

Session match notification 成对发布。只有 World 进入 Playing 且全部初始 BeginPlay callback 完成后，`HandleMatchHasStarted` 才会提交。在此之前发生 startup rollback 时，不会发布 `HandleMatchHasEnded`；成功发布一次 start 后，shutdown 会发布一次 end。

## Spawn、Restart、Logout 与 Travel

GameMode 首先按精确 portal/GameObject 名称选择 PlayerStart，然后调用 `ChoosePlayerStart`。基础实现选择缓存中的第一个 start。Actor-source 与 registry order 都不是稳定选择策略，因此 spawn 选择需要确定性时，应重写 `ChoosePlayerStart`。

`RestartPlayer` 会复用已有 Pawn，或 deferred-spawn 默认 Pawn；随后执行 teleport、发布 initial rotation、possession，并 finish spawn。

基础 teleport 路径会处理 CharacterController 和 Rigidbody component。非 kinematic Rigidbody 的 velocity 和 angular velocity 会被清零。产品移动 backend 需要其他事务时，应重写 `TeleportPawn`。

`Logout` 是 public non-virtual atomic entry。它会执行 unpossess、注销 roster entry、从 GameState 移除 PlayerState、清理 World/LocalPlayer 关联，并销毁 World-owned 参与者 Actor。通过 protected virtual `HandleLogout` 扩展 logout 行为。Unpossess、roster/GameState 移除、hook 或 Actor 销毁中的异常会被隔离并记录，后续清理仍会继续。

## Controller、Pawn 与 Possession

## Possession 契约

Controller 必须先注册到 World，并针对与 Pawn 相同的 World 完成初始化。`TryPossess` 对无效输入返回 error；`Possess` 在事务无法提交时抛出异常。

事务步骤：

1. 拒绝 reentrant possession。
2. 校验 Controller 和 Pawn 的 World membership。
3. 解绑 Controller 当前 Pawn。
4. 解绑目标 Pawn 当前 Controller。
5. 提交 Controller、Pawn 和 PlayerState 关联。
6. 重置 control rotation 并 dispatch Pawn restart。
7. 在全部双向关系一致后发布 callback。

Possession 是独占的。它不会设置 Actor owner，也不会改变 World 的销毁所有权。Public `Possess`/`TryPossess` 与 `UnPossess` 是 non-virtual transaction boundary；子类通过 `OnPossess` 与 `OnUnPossess` 扩展已提交行为，不替换关系管理过程。

不要在 possession callback 中调用 `Possess` 或 `UnPossess`；reentrancy guard 会拒绝此修改。

Possession callback 在状态提交后运行。每个 callback 返回后，transaction 都会复核 Controller、Pawn 和 PlayerState 的双向关系。Callback 若销毁或以其他方式使已提交 Controller/Pawn 失效，框架会执行无 callback 的 emergency detach，且 `TryPossess` 返回 false。异常仍会向外传播；已提交关系保持有效时会被保留，因此抛异常的 callback 仍需要显式 compensation policy。

World unbind 会清除 Controller 的 possession、PlayerState、start spot、input-suppression counter 和 initialization state；non-owned scene Controller 与 externally registered Controller 同样适用。AIController 还会停止 AI 并清除 focus。PlayerController 会清除 LocalPlayer、CameraManager、SpectatorPawn 和 view-target 关系，但只有 `CameraContext.Clear()` 报告 cleanup 完成时才释放 CameraContext。该调用返回 false 或抛出非致命异常时会记录 failure，并保留同一个 context reference，使显式 `Clear` 或 terminal `OnDestroy` 可以重试。只有 retained camera cleanup 完成后，才应显式重新初始化这些 non-owned object。

## Controller 输入与 View

Controller 提供：

- 带 Pawn pitch limit 的 control rotation；
- start-spot 存储；
- 可叠加的 move/look suppression counter；
- Pawn 和 PlayerState 访问；
- view-point 转发；
- movement stop、game end 和 spawn failure hook。

每个 `SetIgnoreMoveInput(true)` 和 `SetIgnoreLookInput(true)` 都应有匹配的 false 调用。`ResetIgnoreInputFlags` 会清空两个 counter。

## Pawn

Pawn 提供：

- 有界累计 movement input；
- `ConsumeMovementInputVector`；
- controller rotation flag 和 eye height；
- 通过 `PawnConfig` 配置 pitch limit；
- restart 和 initial-rotation hook；
- player、bot 和 local-control query；
- turn-on/turn-off 状态。

Pawn 继承可选的 primary Actor Tick，但默认不参与 Tick。Movement adapter 应在该 movement 实现拥有的 phase 中消费 movement input 并调用 `ApplyControllerRotation`。基于 Rigidbody 的 adapter 通常保留 Unity `FixedUpdate`；确定性 simulator 可以改为公开显式 `Step`。

`PawnConfig` 是 Pawn 对 controller-rotation flag、base eye height 与 look-angle limit 的唯一 serialized authoring source。分配 asset 后，`Pawn.Awake` 会在 gameplay callback 前校验并应用。`SetPawnConfig` 要求传入非 null asset，在 owner thread 上完成校验、保存并立即应用。Base eye height 必须为有限值；两个 look angle 必须为有限值并位于 `[0, 180]`。未分配 asset 的 Pawn 使用内置 Runtime default；已分配但非法的 asset 会让初始化失败，不会发布只应用了一部分的值。

`NotifyInitialRotation` 会查找 Pawn 上实现 `IInitialRotationSettable` 的组件，并在 possession 完成前发布 spawn rotation。

## PlayerController 与 LocalPlayer

仅在分配 LocalPlayer 时，`PlayerController.IsLocalController` 才为 true。只有本地 PlayerController 可以拥有 CameraManager。Remote PlayerController 可以参与游戏、possess Pawn 并持有 PlayerState，而不创建本地相机状态。

被 possession 的 Pawn、spectator Pawn、manual view target 和 LocalPlayer 是独立关系。自动 view target 顺序为：

1. 被 possession 的 Pawn；
2. spectator Pawn；
3. PlayerController 自身。

`SetViewTarget` 创建 manual override。`ClearViewTargetOverride` 恢复 policy-driven targeting。

## AIController 与 PlayerStart

AIController 提供 focus Actor/focal point 状态，以及可重写的 `RunAI`/`StopAI`。它拥有 Update phase 的 primary Actor Tick：`RunAI` 启用 Tick，`StopAI` 禁用 Tick。运行期间，Tick 会将 control rotation 转向 focus。产品 behavior tree、navigation 和 perception 仍由 adapter 提供。

PlayerStart registration 为 World-scoped。Custom Editor 支持 3D、side-scroller 和 top-down gizmo 展示，不使用 Runtime static registry。

## PlayerState 与 GameState

## PlayerState

PlayerState 存储：

- 有界 player name；
- 非负 player ID；
- spectator status；
- 当前 Pawn 关联。

它可以在同一 World 内的 Pawn 替换过程中继续存在。`CopyProperties` 复制 identity field，不复制 Pawn link。

注册到 GameSession 期间，PlayerId 会被锁定，spectator status 由 session 的 atomic category-change operation 控制。Setters、property copying 和 snapshot restore 会拒绝冲突修改，直到完成注销。

`OnPawnSetEvent` 在 possession 提交后发布。Callback observer 可以读取一致的 Controller、Pawn 和 PlayerState 关系。

## PlayerStateSnapshot

`CaptureSnapshot` 创建包含以下字段的 Core `PlayerStateSnapshot`：

- `PlayerName`；
- `PlayerId`；
- `IsSpectator`。

`TryRestoreSnapshot` 会在修改状态前校验 ID 和 name 边界。Snapshot 不包含 Pawn、Controller、Transform、Unity object reference 或 World membership。Save/network adapter 持有 serialization、envelope metadata 与 storage。`PlayerStateSnapshot` 是 readonly value type，capture 不会分配 snapshot object。

## GameState

GameState 包含参与者 `PlayerArray`，并组合一个 Core `MatchStateMachine`。它拒绝 null/重复 PlayerState entry，并校验 World membership。Serialized `initialMatchState` 字段是首次创建 state machine 时使用的 authoring input；Runtime transition 和 restore operation 不会回写该字段。

State machine 在一个显式 clock domain 内持有合法 transition、已提交 `MatchState` 与 in-progress elapsed time。`GameplayWorldComposition` 和 `GameInstance` 接受 `IMatchClock`。Actor registration 期间，World 会在绑定每个 GameState 后立即配置其 clock，并保证该操作早于 registry commit 与 BeginPlay publication；authoritative spawn 与 client replication 因而遵循相同的 clock-ordering contract。Clock selection 由 World composition 持有，不是 public GameState mutation。默认为 `UnityMatchClock.Scaled`；当 pause 与 `Time.timeScale` 不应停止 match time 时，可使用 `UnityMatchClock.Unscaled`。Server 或 deterministic simulation 可以提供其他 `IMatchClock`，无需向 Core 引入 Unity 类型。

GameState Runtime read 与 mutation 要求先注册到 World，并在该 World 的 owner thread 运行。该规则覆盖 `MatchState`、`PlayerArray`、elapsed time、participant count、transition，以及 snapshot capture/restore。因此 elapsed-time access 不会延迟建立 clock 或 thread owner；二者都在 registry commit 前固定。

每次 clock reading 都是 `MatchTimestamp`，包含非空 `Guid` epoch 与 finite、non-negative `double` 秒数。Epoch 会阻止 scaled、unscaled、已重启或其他互不相关的 time domain 被混合使用。State machine 还会拒绝倒退的 timestamp，并把可变访问限制在创建或恢复它的线程。

合法 match transition：

| 当前状态 | 允许的下一状态 |
| --- | --- |
| EnteringMap | WaitingToStart、LeavingMap、Aborted |
| WaitingToStart | InProgress、LeavingMap、Aborted |
| InProgress | WaitingPostMatch、LeavingMap、Aborted |
| WaitingPostMatch | WaitingToStart、LeavingMap、Aborted |
| LeavingMap | 无 |
| Aborted | 无 |

Elapsed time 仅在 InProgress 时推进。WaitingPostMatch 到 WaitingToStart 的 transition 会重置累计时间。Core transition rule 可以在不创建 GameObject、不读取 Unity clock 的条件下测试。

GameMode 拥有 transition policy。需要可恢复结果时使用 `TrySetMatchState`；非法 transition 属于编程错误时使用 `SetMatchState`。

`OnMatchStateChanged` 只在 state machine 或 restored snapshot 已提交后观察 transition。Non-OOM callback failure 会被记录并隔离。Direct OOM 会继续传播，但 committed state 保持可见；re-entry guard 会在 `finally` 清除，因此后续 transition 或 restore 仍可执行。

`GameState.ElapsedTimeSeconds` 以 `double` 公开累计值。`CaptureMatchStateSnapshot` 返回 readonly Core value，包含 `State`、`ElapsedSeconds`、`CapturedTimestamp` 与 `ClockEpoch`。只有当前 clock 与 snapshot 具有相同 epoch，且未倒退到 captured timestamp 之前时，`TryRestoreMatchStateSnapshot` 才会恢复状态。若捕获时处于 InProgress，elapsed time 会包含 capture 到 restore 之间同 epoch 的时间段。当 restore rejection 属于编程错误时，可使用会抛出异常的 `RestoreMatchStateSnapshot`。

`MatchStateSnapshot` 是 runtime state，不是 persistence 或 wire schema。Save、reconnect 或 replication adapter 持有其 envelope、产品格式、validation 与 clock-epoch continuity。Process-local `UnityMatchClock` 的 epoch 会在 domain reload 或 process restart 后改变；需要跨越该边界的 snapshot 应使用 application-owned clock，确保其 epoch 与 monotonic timebase 在该边界两侧仍有明确含义。

`MatchState` 是 Core 顶层 enum，由 `MatchStateMachine` 与 Runtime GameState facade 共同使用：

~~~csharp
if (!gameState.TrySetMatchState(MatchState.InProgress, out string error))
{
    throw new InvalidOperationException(error);
}
~~~

## Camera 系统

## 计算管线

~~~mermaid
flowchart LR
    VT["已解析 view target"] --> BP["Actor.CalcCamera 基础 pose"]
    BP --> BM["Base CameraMode"]
    BM --> SM["Stacked CameraMode<br/>从最早到最新"]
    SM --> PP["Post-processor<br/>按注册顺序"]
    PP --> FO["显式 FOV override"]
    FO --> BL["CameraBlendState"]
    BL --> OUT["CameraManager 输出"]
    OUT --> IO["ICameraOutput.ApplyPose"]
    IO --> UC["UnityCameraOutput"]
    IO -. 可选 .-> CM["CinemachineCameraOutput"]
~~~

## CameraContext

每个 PlayerController 按需创建一个 CameraContext。Context 拥有：

- view-target policy；
- resolved 和 manual view target；
- 一个 base CameraMode；
- 固定容量的 stacked-mode array。

默认 mode capacity 为 8，可通过重写 `PlayerController.GetCameraModeStackCapacity` 修改。请求的容量非正数时会变为 1。

CameraContext 会把构造线程记录为 owner。`Owner` 与 `MaxCameraModes` 是 immutable construction value。其他所有 live-state getter、view-target 或 mode mutation、`Clear` 与 evaluation-scope transition 都会在每次访问时检查该 owner，因此保留 context 不会授权 worker-thread read。成功 fast path 只执行一次 managed-thread ID integer comparison，不使用 lock，也不产生 managed allocation；线程不匹配时会立即抛出 `InvalidOperationException`。

`TryPushCameraMode` 会拒绝 null、重复实例、clearing 状态和容量溢出。`TryPushOrReplaceOldest` 提供显式 full-stack policy。CameraManager evaluation 期间会拒绝 base-mode replacement 以及 stack push、replace 或 remove，使正在迭代的 stack 保持稳定。Evaluation 期间请求的 `Clear` 会延迟到 evaluation scope 结束；随后按逆序 deactivate stacked mode，再 deactivate base mode。

Mode change 是事务操作。Activation 失败时会 deactivate 本次尝试的 mode，并在需要时恢复 previous activation state。如果 deactivation 失败，或者 activation compensation 无法证明 attempted mode 已 inactive，或无法安全恢复 previous mode，`HasModeLifecycleFault` 会变为 true。CameraContext 会为每个受影响 mode 保留恰好一个由 context 持有的 cleanup reference，不会发布 ownership 不明确的 lifecycle state。Callback exception 会被记录；事务无法 commit 时，bool stack operation 返回 false。

`CameraMode.OnActivate` 或 `OnDeactivate` 抛出 `OutOfMemoryException` 时，会先提交相同 fault state：设置 `HasModeLifecycleFault`，为每个受影响 mode 保留一个 cleanup handle（包括 full-stack replace 中尚未 commit 的 replacement），并冻结 mutation 与 evaluation；随后继续传播该异常。`Clear` 可以重试 retained cleanup，并且只在全部 survivor 成功 deactivate 后解除 fault。

`HasModeLifecycleFault` 为 true 时，base/stack mutation 与 CameraMode evaluation 会冻结，`GetPrimaryCameraMode` 返回 null。`Clear()` 是此时唯一可用的 lifecycle mutation：它按 stacked mode 逆序、最后处理 base mode，重试所有 retained mode；只移除成功 deactivate 的 entry，并保留失败 entry 供再次尝试。Cleanup 完成且 fault 已解除时返回 true；deferred、reentrant 或 incomplete cleanup 返回 false。

## Camera Mode 与 Blend

继承 `CameraMode` 并实现：

~~~csharp
public override CameraPose Evaluate(
    CameraContext context,
    in CameraPose basePose,
    float deltaTime)
{
    return basePose;
}
~~~

`CameraPose` 是包含 position、normalized rotation 与 FOV 的 readonly value。构造器会拒绝 non-finite position、non-finite 或 degenerate rotation，以及不在开区间 `(0, 180)` 内的 FOV。`TryCreate` 应用相同规则，失败时不抛出异常并返回 invalid default value。`Lerp` 要求两个 pose 均有效且 interpolation value 为有限值。

CameraManager 将所有 external evaluation boundary 视为不可信输入，包括 `Actor.CalcCamera`、CameraMode Tick/Evaluate、post-processor 与 custom blend curve。Exception 或 invalid pose 会被记录，并保留 last-known-good pose；非法数据不会写入 manager Transform 或 active output。首次有效 pose 产生前，manager 使用经过校验的 Transform pose 与 safe FOV；最终 fallback 为 zero position、identity rotation 与 safe FOV。

Base mode 最先计算。Stacked mode 随后从 index 0 计算到最新 entry。最新 stacked mode 是 primary mode，用于选择 transition blend duration。

`CameraBlendState` 支持 Linear、SmoothStep、EaseOut、EaseIn 与自定义计算。内置 curve 通过 `CameraBlendCurveType` 选择，不会分配 curve object。通过 `ICameraBlendCurve` 或 `CustomCameraBlendCurve` 扩展 blend policy。负 blend duration 会被限制为零。

## CameraManager 与输出所有权

GameMode 登录过程中，只有本地 PlayerController 且 World 的 `IWorldDefinition.CameraManagerClass` 已配置时才创建 CameraManager。

它会：

- 初始化后通过 LateUpdate phase 的 primary Actor Tick 计算相机状态；
- 解析 authoring `CameraOutputBehaviour`，或通过 `SetCameraOutput` 接收显式 `ICameraOutput`；
- 通过 `TryGetResourceSet` 发现 backend 的完整 ownership-resource snapshot；
- 请求 World 为该精确 snapshot 获取一个 atomic lease；
- 仅在全部 resource 均获取成功后，使用已 lease 的同一 snapshot activate output；
- 通过 `ApplyPose` 发布最终 pose 和 FOV；
- 在 output replacement、Actor teardown 或 World shutdown 时 deactivate output 并释放 ownership。

`ICameraOutput.TryGetResourceSet(out CameraOutputResourceSet resources, out string error)` 是无副作用的 discovery boundary。它不得修改 lifecycle state、捕获或修改 backend state，也不得产生其他 externally visible effect。`CameraOutputResourceSet` 是 readonly、allocation-free value snapshot，包含 1 到 `CameraOutputLimits.MaximumResourceCount`（4）个互不重复且仍存活的 `UnityEngine.Object` resource，以及其捕获的 instance ID。构造器强制执行 resource contract，`TryCreate` 则在输入无效时不抛出异常并报告失败。`Count`、`GetResource`、`GetResourceId` 与 `TryValidate` 提供有界访问，并检测缺失、destroyed 或 identity-mismatched resource。

Resource discovery、atomic lease acquisition、activation with the leased snapshot 与 commit 构成一次 output transaction。`ICameraOutput.TryActivate(CameraManager owner, in CameraOutputResourceSet resources, out string error)` 接收 World 已经 lease 的同一 snapshot；implementation 不得在 activation 期间重新发现、替换或代换 resource。组合得到的 `ICameraOutputLeaseArbiter` 会在任一 resource 已被其 ownership domain lease 时拒绝整个请求，并且只在 all-or-nothing acquisition 成功后返回一个覆盖全部 resource 的 generation-safe `CameraOutputLease`。

`CameraOutputLeaseArbiter` 是由 composition 持有、具有 owner-thread affinity 的 registry，不包含 static global ownership state。未传入 arbiter 时，`GameplayWorldComposition` 会创建并保留一个；直接构造的 GameInstance 会创建自己的 default，并把同一实例传给它创建的每个 World。一个 GameInstance 仍只接受一个 active World，因此该 ownership domain 会在 replacement World 之间保持连续。Parallel World 属于不同 GameInstance：如果它们的 output 可能引用同一个 persistent Camera、CinemachineBrain 或其他 backend resource，必须向每个参与的 composition 注入同一个 arbiter instance。彼此独立的 default arbiter 有意表示不同 resource domain，无法检测这些 World 之间的重叠。

在同一个 arbiter domain 内，只要两个 CameraManager 的 resource snapshot 存在交集，即使 output component 或 World 不同，也不能同时持有 lease。Release 会在移除 ownership 前校验 World identity、owner、output identity、lease generation 与完整 resource ID。Arbiter 必须在一个 owner thread 创建和修改；所有共享它的 GameInstance 与 World 都必须在该线程执行 lease operation。Destroyed Unity resource 会被视为不可用，而 managed reference identity 继续作为 ownership token。World shutdown 会请求 arbiter 释放该 World 的全部 lease。CameraManager teardown 会清理 pose、blend、dirty state 与 backend reference，之后才可重新使用。没有 output 的 CameraManager 仍会继续计算并公开 `CurrentPose`；output 是可选的 presentation boundary。

Activation cleanup 或 `Deactivate` 抛出异常时，CameraManager 会保留 lease 并进入 fail-closed 状态，因为 backend 可能仍在持有或修改已 lease resource。`CameraOutputBehaviour` 保留 owner 与 faulted lifecycle state，并接受后续 `Deactivate` 重试；只有该调用成功后才回到 idle。World `TryReleaseAll` 在每个 cleanup pass 中只处理每个 unique lease 一次。Non-OOM 与 OOM deactivation failure 都只保留受影响 lease，不会阻止本轮继续尝试其余 unique lease。Deactivation 成功后才移除对应 lease。全部 unique lease 访问完毕后，arbiter 重新抛出第一个 direct 或 nested OOM；`World.CompleteShutdown` 会在其余必要 terminal cleanup 运行期间保留该异常，之后继续传播。

`CameraOutputBehaviour` 子类重写 `Awake`、`OnEnable` 或 `OnDestroy` 时，必须调用对应 base method。前两个 callback 建立或校验 lifecycle-thread ownership；base `OnDestroy` 会把 output 归还给所属 CameraManager，或执行最终 deactivation path。其 public live-state 与 mutation API 都会校验捕获的 lifecycle owner thread。

Arbiter exception 或 output-deactivation failure 使 ownership 不再可信时，`CameraManager.HasOutputLeaseFault` 会变为 true。该 flag 为 true 时，当前 Runtime binding 不会再次尝试绑定 output。World unbind 或 manager Runtime reset 会清除 flag。应将其作为 operational fault 处理：停止受影响的 World、检查失败的 output 或 custom arbiter，并在 ownership domain 完成核对前不要假定 backend resource 已释放。

## Core Unity Camera Output

`UnityCameraOutput` 位于 GameplayFramework Runtime assembly。可以显式分配 `UnityEngine.Camera`，也可以把 Camera 放在 output hierarchy。该 component 可选择应用最终 transform、field of view 或两者，不需要其他 camera package；PureUnity sample 使用此 output。该 sample 的 Camera/Light authoring 只使用 Unity 内置与 GameplayFramework component，不携带可选 Cinemachine 或 render-pipeline-specific component。

GameplayFramework Runtime 与 public interface 不包含 Cinemachine 类型。自定义 backend 可以直接实现 `ICameraOutput`，也可以继承 `CameraOutputBehaviour` 获得 Unity authoring 支持。Discovery、activation、pose application 与 deactivation 都在 World owner thread 执行。`UnityCameraOutput.TryGetResourceSet` 只发现一个 ownership resource，即显式分配的 Camera 或从自身 hierarchy 解析到的 Camera。Discovery 不会设置 `ActiveCamera`；activation 才会从已经 lease 的 snapshot 为该属性赋值。

## 可选 Cinemachine Output

安装受支持 `[3.0.0,4.0.0)` 范围的 `com.unity.cinemachine` 后，gated assembly `CycloneGames.GameplayFramework.Runtime.Integrations.Cinemachine` 提供 `CinemachineCameraOutput`。其 asmdef 使用 `versionDefines`、`defineConstraints` 与 `autoReferenced: false`；GameplayFramework package 不声明 Cinemachine dependency。

通过 `SetVirtualCamera`/`SetBrain` 或 serialized field 分配 `CinemachineCamera` 与 `CinemachineBrain`。Scene discovery 默认关闭。Output 仍会检查自身 component hierarchy；启用 **Allow Scene Discovery** 后，cold-path scan 只检查 output GameObject 所在 Scene，并且仅在该 Scene 恰好包含一个可用 CinemachineCamera 与一个 CinemachineBrain 时成功，不会选择其他 loaded Scene 中的 candidate。`TryGetResourceSet` 将 Brain 与 CinemachineCamera 作为一个 immutable resource snapshot 返回，因此共享任一对象都会发生 atomic conflict；discovery 不会设置 `ActiveBrain` 或 `ActiveVirtualCamera`。Activation 接收该 leased snapshot，捕获 brain update mode 与 camera Follow/LookAt target，设置 active property，选择 manual brain update，并开始应用 pose 与 lens。Deactivation 会分别尝试恢复 Follow、LookAt 与 `CinemachineBrain.UpdateMethod`，其中一项失败不会跳过其他 restore operation。已完成项不再 pending；faulted lifecycle 会保留 owner、active property 与尚未完成的 restore item，供后续 `Deactivate` 重试。三项全部恢复后才释放 lifecycle state。

## View Target 与 Post-processor

`DefaultGameplayViewTargetPolicy` 依次解析 manual override、suggested target、被 possession 的 Pawn、spectator Pawn 和 PlayerController。

CameraManager 最多支持 16 个已注册 `ICameraPostProcessor`。它们在所有 CameraMode 后按注册顺序运行。Owner 结束时应 unregister processor。

`PerlinNoiseShakePostProcessor` 是带 trauma、amplitude、frequency、decay 和 exponent 控制的 Runtime object。

## Camera Action

`CameraActionBinding` 是 sealed authoring component。通过与 gameplay component 或下列 bridge 组合使用，将 string action key 映射到 `CameraActionPreset`：

1. 先检查 inline entry；
2. `CameraActionMap` 作为 fallback；
3. Map 中重复 key 使用最后一个 entry。

Trigger policy：

- `ReplaceSameKey`；
- `IgnoreIfRunning`；
- `Stack`。

Binding 具有可配置 active-action 和 pooled-mode limit，默认均为 8，硬上限各为 64。Inline entry、共享 `CameraActionMap` entry 与 Timeline signal mapping 的硬上限各为 256。`Awake` 会在分配 lookup 或 pool storage 前验证全部预算。达到 active limit 或 CameraContext capacity 时，`PlayAction`/`PlayPreset` 返回 false。Pool 中没有可用 mode 时会创建 `PresetCameraMode`；返回的 mode 只保留到配置的 pool limit。

每个已 commit 的 `ActiveAction` 都会捕获接受其 `PresetCameraMode` 的精确 CameraContext。Stop、automatic completion、disable 与 destruction cleanup 会使用该 stored context，不会重新解析当前 PlayerController，因此已销毁且比较为 fake-null 的 Unity owner 不会造成 mode orphan。CameraContext evaluation 期间请求 removal 时，该请求可以先被接受并延迟执行；binding 会保留 ActiveAction，并在 `LateUpdate` 再次检查 captured context。只有 context 不再包含该 mode 时，mode 才会返回 pool。Lifecycle cleanup 为 `Clear` 保留 mode 时，CameraActionBinding 不会 reset 或 pool 该实例。

可用 bridge：

- `AnimatorCameraActionBridge`，用于 Animation Event；
- `CameraActionStateBehaviour`，用于 Animator state enter、progress threshold 和 exit；
- `TimelineCameraActionReceiver`，用于 Playables notification；
- Gameplay 代码直接调用。

`CameraActionMap.Warmup()` 会先验证并完整构建 immutable Runtime snapshot，成功后再一次性发布。Runtime 通过 `EntryCount`、`GetEntry` 与 `TryGetEntry` 读取，调用方不会取得 serialized backing list。`CameraActionBinding`、`AnimatorCameraActionBridge` 与 `TimelineCameraActionReceiver` 都是 sealed owner-thread component；其 live entry point 会拒绝 lifecycle 尚未初始化或来自 worker thread 的访问，必需 binding 缺失也会在初始化时失败，不会静默丢弃 action。

每个 CameraActionStateBehaviour 实例最多跟踪 8 个并发 Animator/layer pair。满载时 enter 和 exit action 继续执行；额外 pair 的 progress trigger 会暂停，直到槽位释放。`OnStateExit` 负责释放槽位。

Exit mode 可以不执行操作、停止 action key 或播放 action key。Progress 在 normalized time 跨过配置 threshold 时触发，并可配置为整个 state lifetime 一次，或每个 loop 一次。Enter 和 progress trigger 分别拥有独立 transition gate。

## Camera Authoring Asset

| Asset/Runtime 类型 | 用途 |
| --- | --- |
| `CameraProfile` | 共享默认 FOV 和 fallback blend duration；需要显式调用 `ApplyTo` |
| `CameraActionPreset` | Action shot 的定时 framing、offset、lens、weight curve 和 blend 数据 |
| `CameraActionMap` | 带显式 warmup、原子发布 Runtime snapshot 的共享 action-key table |
| `PresetCameraMode` | CameraActionBinding 使用的 Runtime evaluator |
| `ViewTargetCameraMode` | 使用 resolved Actor camera pose 的 pass-through base mode |

可在 Runtime 使用的 CameraModes sample 包含 first-person、orbital、third-person follow 和 collision post-processor 示例。
