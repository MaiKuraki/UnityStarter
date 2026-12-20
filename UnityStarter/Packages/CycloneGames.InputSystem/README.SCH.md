# CycloneGames.InputSystem

[English](README.md) | 简体中文

CycloneGames.InputSystem 在 Unity Input System 之上增加严格 YAML authoring、逐玩家设备所有权、context routing、binding override 与可选集成。

## 功能与边界

- 严格 YAML 配置，包含 schema、identity、budget 与 Input System registry 校验。
- 每个加入的本地玩家拥有一个 `InputUser` 和一个 `InputActionAsset`。
- 支持设备锁定、共享设备、lobby 与 multi-device join mode。
- 基于 priority 的 mapping context，支持 blocking、capture scope 与全局 input block。
- R3 action stream、同步读取、press buffer、long press 与 chord。
- rebinding operation，以及有界的 per-player 或 manager profile JSON。
- 可选 UGUI、VContainer、recording tool 与 Editor authoring。

本包负责 input configuration、本地玩家路由、设备所有权、override 与 input diagnostics。玩法 action、UI localization、account identity、cloud save policy 与平台 SDK integration 不属于本包。

Runtime、Editor、UGUI、VContainer、Tools 与测试代码使用独立 assembly。可选的示例 assembly 位于独立的 [CycloneGames.InputSystem.Sample](../CycloneGames.InputSystem.Sample/README.SCH.md) 包。

## 安装与依赖

| 项目 | 值 |
| --- | --- |
| Package | `com.cyclone-games.inputsystem` |
| Package version | `1.0.0` |
| Unity | `2022.3`，上限以项目实际配置为准 |
| 本仓库 Unity | `2022.3.62f3` |
| 声明依赖 | `com.unity.inputsystem` `1.7.0`、`com.cysharp.unitask` `2.5.0`、`com.cysharp.r3` `1.0.0`、`com.cyclone-games.hash` `1.0.0`、`com.cyclone-games.logging` `1.0.0`、`jp.hadashikick.vyaml` `1.4.0` |

本仓库 `UnityStarter/Packages/manifest.json` 当前解析到 Unity Input System `1.20.2`。添加 `CycloneGames.InputSystem.Runtime` asmdef 引用。`CycloneGames.InputSystem.Editor` 只能在 Editor code 中引用。UGUI、VContainer 与 Tools assembly 都按需引用。

## 快速开始

最小 Runtime 配置：

```yaml
schemaVersion: 1
playerSlots:
- playerId: 0
  contexts:
  - name: Gameplay
    actionMap: PlayerActions
    bindings:
    - type: vector2
      action: Move
      expectedControlType: Vector2
      deviceBindings:
      - "<Gamepad>/leftStick"
      compositeBindings:
      - name: 2DVector
        parameters: mode=2
        parts:
        - name: up
          path: <Keyboard>/w
        - name: down
          path: <Keyboard>/s
        - name: left
          path: <Keyboard>/a
        - name: right
          path: <Keyboard>/d
    - type: button
      action: Confirm
      deviceBindings:
      - "<Gamepad>/buttonSouth"
      - "<Keyboard>/enter"
```

Scene-owned `TextAsset` 可直接初始化 manager：

```csharp
using CycloneGames.InputSystem.Runtime;
using CycloneGames.Logging;
using UnityEngine;

public sealed class PlayerInputBootstrap : MonoBehaviour
{
    private static readonly LogChannel Log = LogChannel.Create("Game.Input");

    [SerializeField] private TextAsset _configuration;

    private InputManager _manager;
    private InputContext _gameplay;
    private IInputContextLease _gameplayLease;

    private void Awake()
    {
        _manager = new InputManager();
        InputManagerInitializationResult initialized =
            _manager.InitializeWithResult(_configuration.text);

        if (!initialized.IsSuccess)
        {
            Log.Error($"Input initialization failed: {initialized.Status}: {initialized.Message}");
            enabled = false;
            return;
        }

        IInputPlayer player = _manager.JoinSinglePlayer(0);
        if (player == null)
        {
            Log.Error("No declared control scheme can be matched for player 0.");
            enabled = false;
            return;
        }

        _gameplay = new InputContext("PlayerActions", "Gameplay")
            .AddBinding(
                player.GetButtonObservable("Gameplay", "PlayerActions", "Confirm"),
                new ActionCommand(OnConfirm));
        _gameplayLease = player.AcquireContextLease(_gameplay, this);
    }

    private void OnConfirm()
    {
        // Forward the command to gameplay-owned code.
    }

    private void OnDestroy()
    {
        _gameplayLease?.Dispose();
        _gameplay?.Dispose();
        _manager?.Dispose();
    }
}
```

`InitializeWithResult` 是事务性的。它在 clone 上 parse 与 validate，检查 Input System registration，构建临时 action graph，只有成功后才 commit。已释放的 manager 不能重新使用。

Context 可使用的 composite binding 片段：

```yaml
- type: vector2
  action: Move
  expectedControlType: Vector2
  deviceBindings:
  - "<Gamepad>/leftStick"
  compositeBindings:
  - name: 2DVector
    parameters: mode=2
    parts:
    - name: up
      path: <Keyboard>/w
    - name: down
      path: <Keyboard>/s
    - name: left
      path: <Keyboard>/a
    - name: right
      path: <Keyboard>/d
```

## 核心概念

| 概念 | Runtime 表示 | 职责 |
| --- | --- | --- |
| Action | `ActionBindingConfig` 与 Unity `InputAction` | 逻辑动作名、value type、binding、interaction 与 processor |
| Mapping context | YAML definition 与 `InputContext` | 按 priority 与 blocking policy 组织 command |
| Control scheme | `ControlSchemeConfig` | 声明 binding group 以及必需、可选或备选 device layout |
| Player | 由 `InputUser` 支撑的 `IInputPlayer` | 持有配对设备、action asset、context、stream 与 override |
| Configuration store | `IInputConfigurationStore` | 负责 save 与 delete policy |
| Binding profile | `InputBindingOverrideProfile` 或 JSON | 持久化 selector 与已接受的 override |

Action identity 为 `context/actionMap/action`。Generated ID 是该 identity 的确定性 FNV-1a hash。名字区分大小写。

Context 按 priority 降序处理。Priority 相同时保持 stack order。Blocking context 会停止低优先级 dispatch。Capture scope 暂时只暴露栈顶 capture。`BlockInputScope` 用 depth count 禁用全部 map。

## 第一个工作流

在 gameplay 上方加入 menu context：

```csharp
InputContext menu = new InputContext(
        "UIActions",
        "Menu",
        priority: 100,
        blocksLowerPriority: true)
    .AddBinding(
        player.GetButtonObservable("Menu", "UIActions", "Submit"),
        new ActionCommand(SubmitMenu));

IInputContextLease menuLease = player.AcquireContextLease(menu, this);

// Gameplay resumes when the menu context is removed or disposed.
menuLease.Dispose();
menu.Dispose();
```

调用 `AcquireContextLease` 前先绑定 command。Lease 持有该 player 的一个 registration，但不拥有 context。传入 Unity component 后，component 销毁时自动释放 lease。

需要 generated constant 时，打开 `Tools > CycloneGames > Input System Editor`，选择 code output folder 与 namespace，生成 `InputActions.cs`。Context、map 或 action identity 变化后重新生成。

## 生命周期与线程

Composition root 为一个 input session 持有一个 `InputManager`，负责创建与移除 player、跟踪 `OnPlayerInputReady`、释放 feature context，并在 shutdown 时释放 manager。

Unity Input System object 与 `InputPlayer` operation 都属于 Unity main thread。Async file 与 URL read 可以异步执行，但修改 manager 前必须回到 main thread。Loading 与 join 要传递产品 cancellation token。

`SetActive(false)` 调用 `OnDisable`，不调用 `OnDestroy`，所以 component-bound lease 会继续有效。参见 [component 启停生命周期](Documentation~/RuntimeGuide.SCH.md#component-启停生命周期)。

`ReinitializeWithResult` 是 session boundary。先停止 lobby listening、移除 player、释放 context，应用 validated content，再创建 player，最后恢复已接受的 binding profile。Replacement 失败时保留当前 committed configuration。

关闭 Domain Reload 时，Subsystem registration 会使 active manager 失效。下一 Play session 要显式 dispose 旧 manager，并构造新实例。

## 诊断与限制

Initialization result 暴露 `Status`、`Message`、`Validation.Issues` 与 `Preflight.Issues`。默认限制为 8 个 player、每 player 32 个 context、每 context 128 个 action、每 player 共 1,024 个 action、每 action 16 个 direct 或 composite-part binding entry、每 action 16 个 composite、每 composite 16 个 part、每 player 16 个 scheme、每 scheme 16 个 device requirement。

YAML input 上限为 1 MiB strict UTF-8、16,384 行、每行 4,096 字符、64 个缩进空格、65,536 个结构 token、嵌套深度 64。YAML anchor、alias、explicit tag、directive、document marker、block scalar、tab indentation、禁止的 control character 与 CR/LF 以外的 separator 都会被拒绝。

Per-player binding JSON 上限为 128 条记录与 1 MiB。Manager profile 总预算为 4 MiB。Capture scope 受 `InputPlayer.MaximumContextCaptureDepth` 限制，当前为 `1024`。

## 验证

在仓库根目录运行 EditMode 与 PlayMode：

```powershell
& '.scratch/cyclonegames-quality-review/scripts/run-unity-tests.ps1' `
  -Platform EditMode `
  -AssemblyName 'CycloneGames.InputSystem.Tests.Editor' `
  -WaveDirectory '.scratch/cyclonegames-quality-review/validation/wave-03/inputsystem-editmode-sch'

& '.scratch/cyclonegames-quality-review/scripts/run-unity-tests.ps1' `
  -Platform PlayMode `
  -AssemblyName 'CycloneGames.InputSystem.Tests.PlayMode' `
  -WaveDirectory '.scratch/cyclonegames-quality-review/validation/wave-03/inputsystem-playmode-sch'
```

PlayMode suite 才能观察真实 Input System `performed` callback，EditMode test 验证 graph shape 与契约。还要编译 sample assembly，并在 Domain Reload 启用和禁用时测试目标 Player。

## 可选集成

- UGUI：`CycloneGames.InputSystem.Runtime.Integrations.UGUI`
- VContainer：`CycloneGames.InputSystem.Runtime.Integrations.VContainer`
- Recording 与 replay：`CycloneGames.InputSystem.Tools.Runtime`

## 文档

- [快速上手](Documentation~/GettingStarted.SCH.md)
- [配置指南](Documentation~/Configuration.SCH.md)
- [Runtime 指南](Documentation~/RuntimeGuide.SCH.md)
- [CycloneGames.InputSystem.Sample](../CycloneGames.InputSystem.Sample/README.SCH.md)
- [示例工作流与所有权指南](../CycloneGames.InputSystem.Sample/Samples/README.SCH.md)
- [Unity Input System 手册](https://docs.unity3d.com/Manual/com.unity.inputsystem.html)
