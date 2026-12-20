# InputSystem 示例

[English](README.md) | [简体中文](README.SCH.md) | [快速开始](../../CycloneGames.InputSystem/Documentation~/GettingStarted.SCH.md) | [配置](../../CycloneGames.InputSystem/Documentation~/Configuration.SCH.md) | [运行时](../../CycloneGames.InputSystem/Documentation~/RuntimeGuide.SCH.md)

示例覆盖本地输入会话：校验配置加载、本地玩家加入、gameplay context、设备显示、设备锁定与 shutdown。

## 功能

- 单个玩家使用锁定的键盘/鼠标或 gamepad scheme。
- 两个玩家共享键盘。
- 带或不带设备锁定的 Lobby 加入。
- 单个玩家在配对的键盘、鼠标与 gamepad 之间切换。
- 键盘/鼠标对 gamepad 本地多人。
- Context 绑定、长按、设备显示、取消与 shutdown。

示例程序集不自动引用，场景不在 Build Settings 中，fixture 不会自动复制到 `StreamingAssets`。

## 安装

包依赖见[示例包 README](../README.SCH.md)与 [InputSystem README](../../CycloneGames.InputSystem/README.SCH.md)。

| 文件 | 职责 |
| --- | --- |
| `SampleScene.unity` | Bootstrap、spawn point 与玩家 Prefab |
| `GameInitializer_Sample.cs` | 初始化、join policy、订阅、玩家生成与 shutdown |
| `SimplePlayerController.cs` | 命令接收与玩家材质持有 |
| `Generated/InputActions.cs` | 示例配置的生成常量 |
| `Fixtures/input_config.txt` | 标准 authoring fixture |
| `Fixtures/input_config_mixed.txt` | 键盘、鼠标与 gamepad fixture |

## 快速开始

1. 打开 `Samples/SampleScene.unity`。
2. 选择 `InputManagerSample`。
3. 确认 `Configuration` 与 `Mixed Configuration` 引用对应 fixture。
4. 选择 `Startup Mode`。
5. 准备该模式所需设备并进入 Play Mode。

场景以序列化 `TextAsset` 引用保存配置。

## 核心概念

`GameInitializer_Sample` 创建一个 `InputManager`，加载配置与用户覆盖，并保持 manager 存活到场景销毁：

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

取消令牌归 bootstrap GameObject 所有。

| 模式 | 结果 |
| --- | --- |
| `AutoJoinLockedSinglePlayer` | 玩家 `0` 使用选定 scheme |
| `AutoJoinSharedKeyboard` | 玩家 `0` 与 `1` 共享设备 |
| `LobbyWithDeviceLocking` | 加入监听，独占设备声明 |
| `LobbyWithSharedDevices` | 加入监听，允许共享设备 |
| `AutoJoinMixedDevices` | 玩家 `0` 为每种引用的 layout 分配一个设备，不设 active scheme |
| `AutoJoinKeyboardMouseVsGamepad` | 键盘/鼠标玩家与备用 gamepad 玩家 |

每种模式使用独立的用户键，并将选中的 `TextAsset` 作为 active 默认值。

## 首个流程

玩家持有 action asset 后，manager 触发 `OnPlayerInputReady`：

```csharp
_inputManager.OnPlayerInputReady += HandlePlayerInputReady;

private void HandlePlayerInputReady(IInputPlayer inputPlayer)
{
    int playerId = inputPlayer.PlayerId;
    // Validate references, instantiate once, then create the context.
}
```

示例为每个玩家创建 gameplay context：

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

`MoveCommand`、`ActionCommand` 与 controller 方法属于产品代码。Context 决定绑定何时生效；context 激活期间玩家持有对应订阅。

## 生命周期与线程

Shutdown 按所有权逆序执行：

1. 取消订阅 `OnPlayerInputReady`。
2. 停止 join 监听。
3. 销毁生成的 player 对象，通过取消释放其 context 与订阅。
4. Dispose manager。
5. 清理静态示例状态。

`SubsystemRegistration` 在新的 Play 会话（包括无 Domain Reload 的会话）重置静态示例状态。Input System 与场景修改在 Unity 主线程执行。

用户存储将 `user_input_settings_<Mode>.yaml` 写入 `Application.persistentDataPath`。无效的用户内容会保留用于诊断。

## 诊断与限制

示例记录所选 startup mode、fixture 名称、用户键与 `InputSystemLoadResult.Status`。join 失败按初始化失败处理。

`ActiveDeviceKind` 是显示提示。`InputPlayer.DeviceActivity` 提供更详细的设备标识。锁定 scheme 会屏蔽该 scheme 之外的绑定。`pairAllMatchingDevices` 槽位不设置 scheme，并通过 `maxDevicesPerLayout` 限制设备声明。

## 验证

1. 运行 `CycloneGames.InputSystem.Tests.Editor`。
2. 分别在启用与禁用 Domain Reload 时运行场景。
3. 配合所需设备执行每种 startup mode。
4. 加载过程中销毁 bootstrap，确认没有残留 player 或订阅。
