# 集成

[English](Integrations.md) | 简体中文 | [SceneManagement](../README.SCH.md)

可选集成位于独立程序集。每个集成都把 `defineConstraints` 与 `versionDefines` 成对使用，源码同时用同一宏包裹，依赖缺失时
不编译。

- `Integrations.AssetManagement`：`CYCLONEGAMES_HAS_ASSETMANAGEMENT`，绑定 `com.cyclone-games.asset-management`
  `[1.0.0,2.0.0)`。
- `Integrations.Logging`：`CYCLONEGAMES_HAS_LOGGING`，绑定 `com.cyclone-games.logging`，任意版本。
- `Integrations.VContainer`：`CYCLONEGAMES_HAS_VCONTAINER`，绑定 `jp.hadashikick.vcontainer`，任意版本。

## AssetManagement

`AssetManagementSceneLeaseProvider` 基于 `IAssetSceneLoader` 实现 `ISceneLeaseProvider`：

```csharp
var provider = new AssetManagementSceneLeaseProvider(assetSceneLoader);
```

- 每次加载都是 Additive，并使用 `SceneActivationMode.ActivateOnLoad`，返回的租约已完成激活。
- `SceneLoadRequest` 的 `bucket`、`tag`、`owner` 原样透传。
- 取消只在 provider 调用开始前生效；已开始的加载会走到终态，经权威卸载路径释放句柄后再抛出取消。
- 可选注入 `ISceneTransitionProgressSink` 接收 provider 加载进度。

`AssetManagementSceneLease` 不实现 `IDisposable`：`UnloadAsync` 先执行 provider 卸载，卸载失败保留句柄以便重试，
重复释放不会再次进入 provider。

## Logging

`LoggingSceneFlowDiagnostics` 把 `ISceneFlowDiagnostics` 适配到显式注入的 `ILogWriter`。它不持有流程状态、不丢弃记录、
也不抛异常；端口异常以 exception 记录转发，异常为 `null` 时仍以普通记录上报。`Succeeded` 与 `CancelledPreCommit`
映射为 info，`ConcurrentTransition` 为 warning，`Failed` 为 error。

## VContainer

`SceneScope` 以调用方显式提供的父解析器与安装器创建子作用域。`Release` 只释放一次，非创建线程调用会抛异常，释放后
`Resolver` 失败闭合。该类型既不实现 `IDisposable` 也不实现 `ISceneLifecycle`。

## 另一个 provider

替换资源提供方只需替换一个 `ISceneLeaseProvider` 实现，流程零改动。

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using CycloneGames.SceneManagement.Runtime;
using UnityEngine.SceneManagement;

namespace Game.SceneFlow
{
    public sealed class BuiltInSceneLeaseProvider : ISceneLeaseProvider
    {
        public async UniTask<ISceneLease> LoadAsync(SceneLoadRequest request, CancellationToken cancellationToken)
        {
            AsyncOperation operation = SceneManager.LoadSceneAsync(request.SceneID, LoadSceneMode.Additive);
            await operation.ToUniTask(cancellationToken: cancellationToken);
            Scene scene = SceneManager.GetSceneByName(request.SceneID);
            return new BuiltInSceneLease(request.SceneID, scene);
        }

        private sealed class BuiltInSceneLease : ISceneLease
        {
            private readonly Scene scene;

            internal BuiltInSceneLease(string sceneID, Scene scene)
            {
                SceneID = sceneID;
                this.scene = scene;
            }

            public string SceneID { get; }

            public Scene Scene => scene;

            public bool IsLoaded => scene.IsValid() && scene.isLoaded;

            public async UniTask UnloadAsync(CancellationToken cancellationToken)
            {
                AsyncOperation operation = SceneManager.UnloadSceneAsync(scene);
                await operation.ToUniTask(cancellationToken: cancellationToken);
            }
        }
    }
}
```
