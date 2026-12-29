# Ports

English | [简体中文](Ports.SCH.md) | [SceneManagement](../README.md)

Every port is non-generic and asynchronous through `UniTask`. The signatures below are the frozen surface; the flow
calls nothing else on a port.

## Enums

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

`SceneTransitionStatus.None` keeps `default(SceneTransitionResult)` from reading as success.

## Immutable data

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

Each constructor validates its arguments: an unknown enum value, an empty scene ID, a progress outside `[0, 1]` and
a failure code on a non-failed status throw.

## Interfaces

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

## Implementations shipped by the package

- `SceneFlow`: transition entry point.
- `PersistentSceneProvider`: `IPersistentSceneProvider` for the three modes.
- `SceneLifecycleRegistry`: unique per scene ID, guarded to its creating thread.
- `SceneRootHost`: migrates registered service roots when the persistent scene is replaced.
- `NullSceneTransitionPresenter`, `NullSceneMemoryReclaim`, `NullSceneFlowDiagnostics`: no-op ports.

## Contract for port implementations

- `ISceneLeaseProvider.LoadAsync` returns a lease whose scene is already activated on the provider side; otherwise
  the flow's `SetActiveScene(target)` fails with `ActiveSceneSwitchFailed`.
- A port signals failure by throwing; the flow maps the exception to a failure code and falls back.
- `ISceneLease.UnloadAsync` is the authoritative release; a failed unload keeps the handle reachable for a retry.
- Diagnostics never throw and never change flow state.
- Ports that hold state confine mutation to the creating thread and guard it.
