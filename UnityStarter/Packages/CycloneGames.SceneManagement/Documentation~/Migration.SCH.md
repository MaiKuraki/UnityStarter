# 迁移

[English](Migration.md) | 简体中文 | [SceneManagement](../README.SCH.md)

前置条件：包已可解析，且消费程序集引用了 `CycloneGames.SceneManagement.Runtime`。

## 1. 建立组合根

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using CycloneGames.SceneManagement.Runtime;

namespace Game.Composition
{
    public sealed class SceneFlowComposition
    {
        private readonly SceneFlow sceneFlow;
        private readonly PersistentSceneProvider persistentSceneProvider;

        public SceneFlowComposition(
            ISceneLeaseProvider leaseProvider,
            ISceneLifecycleRegistry lifecycleRegistry,
            ISceneTransitionPresenter presenter,
            ISceneMemoryReclaim memoryReclaim,
            ISceneFlowDiagnostics diagnostics)
        {
            var options = new SceneFlowOptions(PersistentSceneMode.RuntimeEmpty, null);
            var rootHost = new SceneRootHost();
            persistentSceneProvider = new PersistentSceneProvider(options, leaseProvider, rootHost, diagnostics);
            sceneFlow = new SceneFlow(
                leaseProvider,
                persistentSceneProvider,
                lifecycleRegistry,
                presenter,
                memoryReclaim,
                diagnostics,
                options);
        }

        public UniTask EnsurePersistentSceneAsync(CancellationToken cancellationToken)
        {
            return persistentSceneProvider.EnsureAsync(cancellationToken);
        }

        public UniTask<SceneTransitionResult> EnterTitleAsync(CancellationToken cancellationToken)
        {
            return sceneFlow.SwitchToAsync("title", cancellationToken);
        }
    }
}
```

## 2. 每个 sceneID 注册一个生命周期

目标 ID 没有注册生命周期时切换会以 `LifecycleNotRegistered` 失败；`Register` 对重复 ID 返回 false。

## 3. 提供项目端口

- 呈现端口：绑定加载遮罩、输入锁与进度。`ShowAsync` 让遮罩不透明并锁输入，`HideAsync` 揭开，`RecoverAsync` 在失败后
  恢复 UI。呈现失败即切换失败。
- 内存回收：默认无操作；项目策略调用 `Resources.UnloadUnusedAssets` 并按目标设备实测决定回收策略。
- 诊断：接入日志集成前使用 `NullSceneFlowDiagnostics`。

## 4. 替换零散加载

把直接的 `SceneManager.LoadScene` 调用替换为 `SwitchToAsync`，并删除手写的卸载与手动 `SetActiveScene`；两者都由流程
负责。

## 5. 采纳启动场景

1. 以 `PersistentSceneMode.AdoptActive` 创建 provider。
2. 调用 `EnsureAsync`，让当前激活的启动场景成为临时常驻场景。
3. 调用 `ReplaceAsync`，它先建立稳定场景再卸载被借用的场景。
4. 通过 `SceneRootHost` 迁移持久服务根对象。

## 6. DedicatedServer

无头入口创建常驻场景并加载服务端 StreamingScene，使用 `NullSceneTransitionPresenter` 与
`NullSceneMemoryReclaim`；不加载 UI 场景、不订阅 UI 输入。

## 7. AOT 与热更

运行时与集成程序集按 AOT 归类，因为 Boot 阶段在热更程序集尚不存在时就需要场景切换。项目策略由热更代码在端口后实现；
AOT 不得引用热更成员。

## 8. 校验 Editor 场景设置

创建 Editor 校验 profile、声明角色并运行
`Tools > CycloneGames > SceneManagement > Validate Open Scene Setup`。

## 检查清单

- 组合根持有 `SceneFlow`、`PersistentSceneProvider`、`SceneRootHost` 与注册表。
- `SwitchToAsync` 使用的每个 sceneID 都已注册生命周期。
- 没有代码绕过流程卸载 StreamingScene 或改写 Active Scene。
- 常驻场景保持光照中立，且 Editor 校验通过。
