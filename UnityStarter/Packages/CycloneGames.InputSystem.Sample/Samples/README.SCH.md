# InputSystem 示例

[English](README.md) | 简体中文 | [快速上手](../../CycloneGames.InputSystem/Documentation~/GettingStarted.SCH.md) | [配置](../../CycloneGames.InputSystem/Documentation~/Configuration.SCH.md) | [Runtime 指南](../../CycloneGames.InputSystem/Documentation~/RuntimeGuide.SCH.md)

示例展示完整的本地输入 session：加载已验证配置、加入本地 player、压入 gameplay context、观察 active device，并释放全部自有资源。

## 功能与边界

示例覆盖：

- 单玩家使用锁定的键盘/鼠标或 gamepad scheme。
- 两名玩家使用共享键盘。
- 带或不带设备锁定的 lobby join。
- 单玩家在已配对的键盘、鼠标和 gamepad 之间切换。
- 键盘/鼠标与 gamepad 的本地多人。
- Context binding、long press、device presentation、cancellation 与 shutdown。

示例 assembly 按需引用，scene 不在 Build Settings 中，fixture 也不会自动复制到 `StreamingAssets`。

## 安装与依赖

示例包要求见[示例包入口](../README.SCH.md)，runtime 包与 Unity Input System 要求见[核心包入口](../../CycloneGames.InputSystem/README.SCH.md)。通过 Package Manager 安装示例包，或直接打开本仓库中的示例。

示例文件：

| 文件 | 职责 |
| --- | --- |
| `SampleScene.unity` | Bootstrap、spawn point 与 player prefab |
| `GameInitializer_Sample.cs` | Initialization、join policy、subscription、spawned player 与 shutdown |
| `SimplePlayerController.cs` | 接收 command，并持有 player material |
| `Generated/InputActions.cs` | 示例配置的 generated constant |
| `Fixtures/input_config.txt` | 标准 authoring fixture |
| `Fixtures/input_config_mixed.txt` | 键盘、鼠标与 gamepad 混合 fixture |

## 快速开始

1. 打开 `Samples/SampleScene.unity`。
2. 选择 `InputManagerSample`。
3. 确认 `Configuration` 与 `Mixed Configuration` 引用对应 fixture。
4. 选择 `Startup Mode`。
5. 连接该模式需要的设备并进入 Play Mode。

Scene 通过 serialized `TextAsset` 引用保存配置。产品也可以改用 `StreamingAssets`、Addressables、remote source 或其他有界 `IInputConfigurationSource`。

## 核心概念

`GameInitializer_Sample` 创建一个 `InputManager`，加载配置与 user override，并持有 manager 直到 scene teardown：

```csharp
var userStore = new FileInputConfigurationStore(
    Application.persistentDataPath);

InputSystemLoadResult result = await InputSystemLoader.LoadAndInitializeAsync(
    new TextAssetInputConfigurationSource(_configuration),
    _configuration.name,
    userStore,
    "user_input_settings.yaml",
    _inputManager,
    false,
    cancellationToken);

if (!result.IsSuccess)
{
    throw new InvalidOperationException(result.Error);
}
```

Cancellation token 属于 bootstrap GameObject。销毁 scene 会取消尚未完成的工作。

Startup mode：

| Mode | 结果 |
| --- | --- |
| `AutoJoinLockedSinglePlayer` | Player `0` 使用选中的 scheme |
| `AutoJoinSharedKeyboard` | Player `0` 与 `1` 使用共享设备 |
| `LobbyWithDeviceLocking` | Join listening，设备独占占用 |
| `LobbyWithSharedDevices` | Join listening，允许共享设备 |
| `AutoJoinMixedDevices` | Player `0` 为每个引用 layout 配对设备，不激活 scheme |
| `AutoJoinKeyboardMouseVsGamepad` | 键盘/鼠标 player 与剩余 gamepad player |

每个 mode 使用独立 user key，并把选中的 `TextAsset` 保持为 active default。

## 第一个工作流

Player 拥有 action asset 后，manager 触发 `OnPlayerInputReady`：

```csharp
_inputManager.OnPlayerInputReady += HandlePlayerInputReady;

private void HandlePlayerInputReady(IInputPlayer inputPlayer)
{
    int playerId = inputPlayer.PlayerId;
    // Validate references, instantiate once, then create the context.
}
```

示例为每个 player 创建 gameplay context：

```csharp
var gameplayContext = new InputContext(
        InputActions.ActionMaps.PlayerActions,
        InputActions.Contexts.Gameplay)
    .AddBinding(
        inputPlayer.GetVector2Observable(InputActions.Actions.Gameplay_Move),
        new MoveCommand(controller.OnMove))
    .AddBinding(
        inputPlayer.GetButtonObservable(InputActions.Actions.Gameplay_Confirm),
        new ActionCommand(controller.OnConfirm));

gameplayContext.AddTo(controller.destroyCancellationToken);
inputPlayer.AcquireContextLease(gameplayContext, controller);
```

`MoveCommand`、`ActionCommand` 和 controller method 都属于产品代码。Context 决定 binding 何时 active；active 期间由 player 持有 live subscription。

## 生命周期与线程

Shutdown 按所有权反向执行：

1. 取消订阅 `OnPlayerInputReady`。
2. 停止 join listening。
3. 销毁 spawned player object，通过 cancellation 释放 context 与 subscription。
4. 释放 manager。
5. 清理 static sample state。

`SubsystemRegistration` 会在新 Play session 开始时重置 static sample state，也覆盖关闭 Domain Reload 的会话。Input System 与 scene mutation 都留在 Unity main thread。

User store 在 `Application.persistentDataPath` 下写入 `user_input_settings_<Mode>.yaml`。无效 user content 会保留用于诊断，同时 selected fixture 仍可使用。

## 诊断与限制

示例日志包含 startup mode、fixture name、user key 与 `InputSystemLoadResult.Status`。Join failure 按 initialization failure 处理。产品可以改成有界 retry UI、device selection 或 cancellation。

`ActiveDeviceKind` 只是 presentation hint。`InputPlayer.DeviceActivity` 提供更完整的 device identity。Locked scheme 会 mask 其他 scheme 的 binding。`pairAllMatchingDevices` slot 不激活 scheme，并通过 `maxDevicesPerLayout` 限制设备占用。

## 验证

1. 运行 `CycloneGames.InputSystem.Tests.Editor`。
2. 分别在启用和禁用 Domain Reload 时运行 scene。
3. 使用对应设备执行每个 startup mode。
4. 确认每个 player ID 只有一个 scene object。
5. 在 loading 期间销毁 bootstrap，确认没有遗留 player 或 subscription。
6. 在 Input Debugger 中验证 keyboard、mouse 与 gamepad path。
7. 比较 `AutoJoinLockedSinglePlayer` 与 `AutoJoinMixedDevices`。
8. 运行 `AutoJoinKeyboardMouseVsGamepad`，确认两个 player 的 device set 不相交。

## 文档

- [示例包入口](../README.SCH.md)
- [核心包入口](../../CycloneGames.InputSystem/README.SCH.md)
- [快速上手](../../CycloneGames.InputSystem/Documentation~/GettingStarted.SCH.md)
- [配置](../../CycloneGames.InputSystem/Documentation~/Configuration.SCH.md)
- [Runtime 指南](../../CycloneGames.InputSystem/Documentation~/RuntimeGuide.SCH.md)
