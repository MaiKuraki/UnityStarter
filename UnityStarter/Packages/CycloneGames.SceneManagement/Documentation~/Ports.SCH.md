# 端口

[English](Ports.md) | 简体中文 | [SceneManagement](../README.SCH.md)

全部端口非泛型，并经 `UniTask` 异步。下面的签名是冻结面，流程不会在端口上调用除此之外的任何成员。

## 枚举

```csharp
public enum PersistentSceneMode { RuntimeEmpty = 0, ProjectScene = 1, AdoptActive = 2 }

public enum SceneFlowState { Idle = 0, PreCommit = 1, Commit = 2, Recovering = 3 }

public enum SceneTransitionStatus
{
    None = 0, Succeeded = 1, CancelledPreCommit = 2, Failed = 3, ConcurrentTransition = 4
}

public enum SceneFailureCode
{
    None = 0,
    StreamingSceneAlreadyActive = 1,
    LifecycleNotRegistered = 2,
    PersistentSceneMissing = 3,
    PersistentSceneEnsureFailed = 4,
    PresenterShowFailed = 5,
    PresenterHideFailed = 6,
    PresenterRecoverFailed = 7,
    ActiveSceneSwitchFailed = 8,
    LifecycleExitFailed = 9,
    LeaseUnloadFailed = 10,
    LifecycleFinalizeFailed = 11,
    MemoryReclaimFailed = 12,
    LeaseLoadFailed = 13,
    LifecycleInitializeFailed = 14,
    LifecycleEnterFailed = 15
}
```

`SceneTransitionStatus.None` 使 `default(SceneTransitionResult)` 不再读作成功。

## 不可变数据

```csharp
public readonly struct SceneFlowOptions
{
    public SceneFlowOptions(PersistentSceneMode persistentSceneMode, string persistentSceneID);
    public PersistentSceneMode Mode { get; }
    public string PersistentSceneID { get; }
}

public readonly struct SceneLoadRequest
{
    public SceneLoadRequest(string sceneID, string bucket = null, string tag = null, string owner = null);
    public string SceneID { get; }
    public string Bucket { get; }
    public string Tag { get; }
    public string Owner { get; }
}

public readonly struct SceneTransitionProgress
{
    public SceneTransitionProgress(string sceneID, SceneFlowState state, float normalizedProgress);
    public string SceneID { get; }
    public SceneFlowState State { get; }
    public float NormalizedProgress { get; }
}

public readonly struct SceneTransitionResult
{
    public SceneTransitionResult(SceneTransitionStatus status, SceneFailureCode failureCode, string targetSceneID);
    public SceneTransitionStatus Status { get; }
    public SceneFailureCode FailureCode { get; }
    public string TargetSceneID { get; }
}
```

每个构造函数都校验参数：未知枚举值、空场景 ID、`[0, 1]` 之外的进度、非失败状态携带失败码都会抛异常。

## 接口

```csharp
public interface ISceneLease
{
    string SceneID { get; }
    Scene Scene { get; }
    bool IsLoaded { get; }
    UniTask UnloadAsync(CancellationToken cancellationToken);
}

public interface ISceneLeaseProvider
{
    UniTask<ISceneLease> LoadAsync(SceneLoadRequest request, CancellationToken cancellationToken);
}

public interface IPersistentSceneProvider
{
    PersistentSceneMode Mode { get; }
    bool HasPersistentScene { get; }
    Scene PersistentScene { get; }
    UniTask EnsureAsync(CancellationToken cancellationToken);
    UniTask ReplaceAsync(CancellationToken cancellationToken);
    UniTask ReleaseAsync(CancellationToken cancellationToken);
}

public interface ISceneLifecycle
{
    UniTask OnInitializeAsync(ISceneLease lease, ISceneTransitionProgressSink progress, CancellationToken cancellationToken);
    UniTask OnEnterAsync(ISceneLease lease, CancellationToken cancellationToken);
    UniTask OnExitAsync(ISceneLease lease, CancellationToken cancellationToken);
    UniTask OnFinalizeAsync(ISceneLease lease, CancellationToken cancellationToken);
}

public interface ISceneLifecycleRegistry
{
    bool Register(string sceneID, ISceneLifecycle lifecycle);
    bool Unregister(string sceneID);
    bool TryGet(string sceneID, out ISceneLifecycle lifecycle);
}

public interface ISceneTransitionPresenter
{
    UniTask ShowAsync(string targetSceneID, CancellationToken cancellationToken);
    UniTask HideAsync(CancellationToken cancellationToken);
    UniTask RecoverAsync(SceneFailureCode failureCode, CancellationToken cancellationToken);
    void ReportProgress(in SceneTransitionProgress progress);
}

public interface ISceneTransitionProgressSink
{
    void Report(in SceneTransitionProgress progress);
}

public interface ISceneMemoryReclaim
{
    UniTask ExecuteAsync(CancellationToken cancellationToken);
}

public interface ISceneFlowDiagnostics
{
    void OnTransitionStarted(string targetSceneID);
    void OnCommitPointReached(string targetSceneID);
    void OnTransitionFinished(in SceneTransitionResult result);
    void OnPortException(string sceneID, SceneFailureCode failureCode, Exception exception);
}

public interface ISceneRootHost
{
    Scene HostScene { get; }
    bool TryRegister(GameObject serviceRoot);
    bool TryUnregister(GameObject serviceRoot);
}
```

## 包内实现

- `SceneFlow`：切换入口。
- `PersistentSceneProvider`：三种模式的 `IPersistentSceneProvider`。
- `SceneLifecycleRegistry`：按 sceneID 唯一，守卫到创建线程。
- `SceneRootHost`：常驻场景被替换时迁移已注册的服务根对象。
- `NullSceneTransitionPresenter`、`NullSceneMemoryReclaim`、`NullSceneFlowDiagnostics`：无操作端口。

## 端口实现约定

- `ISceneLeaseProvider.LoadAsync` 返回的租约必须已在 provider 侧完成激活，否则流程的 `SetActiveScene(target)` 会以
  `ActiveSceneSwitchFailed` 失败。
- 端口以抛异常表示失败；流程把异常映射为失败码并回落。
- `ISceneLease.UnloadAsync` 是权威释放；卸载失败保留句柄以便重试。
- 诊断端口永不抛异常，也不改写流程状态。
- 持有状态的端口把变更限定在创建线程并显式守卫。
