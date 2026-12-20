# GameplayFramework architecture and runtime lifecycle

[English README](../README.md) | [简体中文](ArchitectureAndRuntimeLifecycle.SCH.md)

## Architecture

## Lifecycle and Relationship Diagram

~~~mermaid
flowchart TD
    H["GameplayWorldHost<br/>Unity composition root"] --> GI
    H --> ED["GameplayWorldTickDriver<br/>early Update / FixedUpdate"]
    H --> LD["GameplayWorldLateTickDriver<br/>late LateUpdate"]
    ED --> GI
    LD --> GI
    GI["GameInstance<br/>application scope"] --> LP["LocalPlayer slots<br/>0..8"]
    GI --> W["World<br/>one active scope"]
    GI --> CLA["ICameraOutputLeaseArbiter<br/>composition resource domain"]
    W --> WD["IWorldDefinition<br/>read-only resolved prefab view"]
    W --> A["Registered Actors"]
    W --> GM["GameMode<br/>authority only"]
    W --> GS["GameState<br/>committed World state"]
    GM --> S["IGameSession / GameSession<br/>Unity participant facade"]
    S --> R["ParticipantRoster<br/>pure Core rules"]
    GS --> M["MatchStateMachine<br/>pure Core rules"]
    GM --> PC["PlayerController"]
    PC --> PS["PlayerState"]
    PC --> P["Possessed Pawn"]
    LP -. local association .-> PC
    PC --> CM["CameraManager<br/>local Controller only"]
    CM --> CC["CameraContext<br/>view target and mode stack"]
    CM --> OUT["ICameraOutput<br/>exclusive output resource"]
    W --> CLA
~~~

These relationships have distinct meanings:

- **Lifecycle ownership:** GameInstance owns the active World. World owns Actors created through `SpawnActor` and `SpawnActorDeferred`.
- **Registration:** Scene and external Actors can join a World without transferring GameObject destruction ownership to the World.
- **Possession:** One Controller has exclusive control of one Pawn. Possession does not transfer lifecycle ownership.
- **Participant state:** PlayerState identifies a participant and can survive Pawn replacement within the same World.
- **Local association:** LocalPlayer associates a device/user slot with the current world-scoped PlayerController.
- **View target:** A PlayerController's camera target is independent of possession.
- **Camera resource domain:** Worlds sharing one camera-output lease arbiter cannot concurrently own overlapping backend resources.
- **Authority:** A World accepts authoritative gameplay orchestration in Standalone, ListenServer, and DedicatedServer modes.

## Directory Layout

| Area | Responsibility |
| --- | --- |
| `Core` | Engine-independent participant roster, login values, match timestamps/state/snapshots, player snapshots, World runtime limits, Actor admission snapshots, and Actor-tag limits |
| `Runtime/Scripts/World` | GameplayWorldHost, terminal-cleanup ownership, GameplayWorldComposition, early/late Tick drivers, GameInstance, LocalPlayer, World, WorldSettings, IWorldDefinition, KillZVolume |
| `Runtime/Scripts/Foundation` | Actor lifecycle, primary Tick, tags, and damage contracts |
| `Runtime/Scripts/Game` | GameMode, GameSession, GameState, PlayerState |
| `Runtime/Scripts/Controllers` | Controller, PlayerController, AIController |
| `Runtime/Scripts/Pawns` | Pawn, SpectatorPawn, PlayerStart |
| `Runtime/Scripts/Camera` | Camera context, modes, blends, output, actions, and post-processors |
| `Runtime/Scripts/Config` | ScriptableObject authoring assets |
| `Runtime/Scripts/Integrations` | Optional cross-package adapters |
| `Editor` | Inspectors, property drawers, gizmos, World Debugger, project validation, and camera diagnostics |
| `Core/Tests/Editor` | Engine-independent EditMode rule and boundary tests |
| `Tests/Editor` | Unity EditMode contract and performance tests |
| `Tests/PlayMode` | Unity lifecycle tests for GameplayWorldHost |
| `Samples` | Runtime-capable composition and camera examples |

## Assembly Boundaries

| Assembly | Auto referenced | Platform | Consumer action |
| --- | --- | --- | --- |
| `CycloneGames.GameplayFramework.Core` | No | Managed Runtime and Editor; no engine references | Add an explicit reference when source uses Core types directly |
| `CycloneGames.GameplayFramework.Runtime` | No | Runtime and Editor | Add an explicit asmdef reference |
| `CycloneGames.GameplayFramework.Editor` | Yes | Editor only | Loaded for supported Inspectors and tools |
| `CycloneGames.GameplayFramework.Core.Tests.Editor` | No | Editor only; no engine references | Run Core rules with Unity Test Framework |
| `CycloneGames.GameplayFramework.Tests.Editor` | No | Editor only | Run with Unity Test Framework |
| `CycloneGames.GameplayFramework.Tests.PlayMode` | No | Runtime test Player | Run with Unity Test Framework |
| `CycloneGames.GameplayFramework.Sample.PureUnity` | No | Runtime and Editor | Use its sample scene or reference its code explicitly |
| `CycloneGames.GameplayFramework.Sample.CameraModes` | No | Runtime and Editor | Use the camera samples or reference their code explicitly |
| `CycloneGames.GameplayFramework.Sample.StrangeIoC` | No | Runtime and Editor when the StrangeIoC plugin is present and Factory is installed | Reference only from a StrangeIoC composition assembly |
| `CycloneGames.GameplayFramework.Runtime.Integrations.Cinemachine` | No | Runtime and Editor when Cinemachine is installed | Reference only from a Cinemachine integration assembly |

`CycloneGames.GameplayFramework.Runtime` references Core directly. This does not grant a consumer compile-time access to Core types: consumer asmdefs add every assembly whose types appear in their own source. Integration assemblies are not auto-referenced either. Sample assemblies are in separate packages: [CycloneGames.GameplayFramework.Sample](../../CycloneGames.GameplayFramework.Sample/README.md) and [CycloneGames.GameplayFramework.Sample.StrangeIoC](../../CycloneGames.GameplayFramework.Sample.StrangeIoC/README.md).

## Assembly Integration

The module currently resides at:

~~~text
<repo-root>/UnityStarter/Packages/CycloneGames.GameplayFramework/
~~~

Project Unity Runtime code that uses only `Actor`, `World`, `GameMode`, or other Unity-facing types needs this reference:

~~~json
{
  "references": [
    "CycloneGames.GameplayFramework.Runtime"
  ]
}
~~~

Code that directly constructs or queries `ParticipantRoster`, `PlayerLoginRequest`, `MatchTimestamp`, `MatchStateMachine`, `MatchState`, `MatchStateSnapshot`, `PlayerStateSnapshot`, `WorldRuntimeLimits`, `ActorAdmissionSnapshot`, or `ActorTagLimits` also adds:

~~~json
{
  "references": [
    "CycloneGames.GameplayFramework.Core",
    "CycloneGames.GameplayFramework.Runtime"
  ]
}
~~~

A pure rules or protocol Unity asmdef can reference `CycloneGames.GameplayFramework.Core` alone and set `noEngineReferences: true`. This engine independence applies inside Unity's assembly graph; distributing the source as a standalone .NET artifact requires a separate .NET project/package build and target-framework validation. Project code should also add every other assembly it uses directly, including UniTask or an optional companion integration assembly when its APIs appear in project code. Do not edit Unity-generated csproj or solution files.

Sample asmdefs target both Runtime and Editor, so their Prefab components remain available in Player builds. They are not auto-referenced; project code that calls sample APIs must add the assembly reference explicitly. `GameplayWorldHost` is the sealed Unity composition root. Manual bootstrap code and DI containers provide the same `GameplayWorldComposition` value before startup; applications that own another loop can construct `GameInstance` directly.

## Logging Integration

GameplayFramework only produces logs. Its package dependency is `com.cyclone-games.logging`; every assembly that writes records directly references `CycloneGames.Logging.Core` and uses the `CycloneGames.Logging` API namespace. Runtime and sample records use the stable `CycloneGames.GameplayFramework` category, while Editor records use `CycloneGames.GameplayFramework.Editor`.

The module does not initialize, own, or shut down a concrete backend. When the application has not installed an `ILogWriter`, the process writer is `NullLogWriter` and all records are safe no-ops. Only the application composition root should install or replace a writer through `LogRuntime`. For standard Unity Console and file outputs, compose `com.cyclone-games.logging.pipeline` with `com.cyclone-games.logging.unity`; `LoggingBootstrap` then owns the pipeline lifecycle. Neither backend package is a GameplayFramework dependency.

Runtime, Editor, and the PureUnity sample own assembly-local facades at `Runtime/Scripts/Diagnostics/GameplayFrameworkLog.cs`, `Editor/Diagnostics/GameplayFrameworkEditorLog.cs`, and `Samples/Sample.PureUnity/Diagnostics/GameplayFrameworkSampleLog.cs` in the separate [CycloneGames.GameplayFramework.Sample](../../CycloneGames.GameplayFramework.Sample/README.md) package. Every facade exposes `Category`, `Channel`, and `Create(ILogWriter logWriter)`. Package-local ambient fields are named `Log`; explicitly injected instance fields are named `_log`. All records use these cached channels with the shared `Trace`, `Debug`, `Info`, `Warning`, `Error`, and `Fatal` methods rather than platform-native logging or concrete pipeline APIs. Exceptions use the matching severity overload with the complete `Exception` and a message describing the failed operation. Ordinary logs containing dynamic values use deferred generic-state builders. Project extensions should define the same kind of facade in the assembly that produces the logs instead of initializing a backend from the extension. Ambient channels resolve the current process writer on every write, so a successful `LogRuntime.TryReplaceWriter(expected, replacement)` handoff does not require GameplayFramework reinitialization.

Logging adds no serialized state and writes no files by itself. Persistence, rotation, flushing, shutdown, and corruption recovery belong to the selected backend and its application-level owner.

## Runtime Lifecycle

## GameInstance and LocalPlayer

`GameInstance` records the creating thread as its owner thread. State-mutating calls, including `Tick`, assert that thread. Callers using Unity APIs should create and use the instance on the Unity main thread.

Constructor parameters:

| Parameter | Meaning |
| --- | --- |
| `IActorLifetime` | Required Actor creation-and-release boundary |
| `localPlayerCount` | Number of persistent local-user slots, from 0 through `MaxLocalPlayers` |
| `IWorldSettingsReferenceResolver` | Optional external WorldSettings asset loader |
| `ISceneTransitionHandler` | Optional scene-navigation adapter |
| `WorldRuntimeLimits` | Optional immutable Actor admission and initial collection-capacity profile |
| `IWorldActorSource` | Optional, explicit source of externally owned Actors to register during World initialization |
| `IMatchClock` | Optional match-clock domain; defaults to `UnityMatchClock.Scaled` |
| `ICameraOutputLeaseArbiter` | Optional camera-resource ownership domain; defaults to a new `CameraOutputLeaseArbiter` for this GameInstance's composition domain |

`LocalPlayer` contains a stable `Index` and the current world-scoped `PlayerController`. Every `PlayerController` read and internal assignment enforces the owning GameInstance thread. Controller logout, World stop, and GameInstance disposal clear this association.

One GameInstance accepts only one active World. Call and await `StopWorldAsync` before starting the next World. `StopWorldAsync` and public `World.ShutdownAsync` accept only an `EndPlayReason`; once shutdown begins it cannot be cancelled. Calling public `World.ShutdownAsync` or `World.Dispose` directly uses the same terminal transaction. `CurrentWorld` is cleared only after every cleanup owner reports completion. A failed pass leaves the World in `Stopping`, rejects replacement startup, and can be retried on the same owner thread. Re-entering while a terminal pass is already executing fails fast; retry only after that pass returns or throws.

## Host Composition and DI

`GameplayWorldComposition` is the single Host dependency boundary for manual bootstrap and DI. It contains the required `IActorLifetime` and `IGameplayWorldTerminalCleanupOwner` plus optional reference resolution, scene transition, session, World runtime limits, Actor source, match clock, and camera-output lease arbiter. Configure the sealed Host before it starts:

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

The caller retains ownership of supplied services and keeps them valid until the Host and its registered GameInstances have completed terminal cleanup. A Host always requires an application-lifetime cleanup owner, supplied by its serialized root component, `ConfigureTerminalCleanupOwner`, or `GameplayWorldComposition`. With that owner and no explicit composition, it uses `UnityActorLifetime`, a `SceneWorldActorSource` fixed to the Host GameObject's scene, `UnityMatchClock.Scaled`, and a new `CameraOutputLeaseArbiter`. An explicit composition controls every seam exactly: a null `ActorSource` disables startup discovery. A directly constructed `GameInstance` also performs no scene scan when `actorSource` is null. A DI container supplies the same dependencies; it does not require a GameplayWorldHost subclass or a container-specific Runtime assembly.

`GameplayWorldTerminalCleanupRegistry` is the pure runtime implementation of `IGameplayWorldTerminalCleanupOwner`; `GameplayWorldTerminalCleanupOwner` is its Unity root component. Both are owner-thread-bound and use fixed, preallocated GameInstance slots. Host startup verifies capacity and registers the new GameInstance before invoking its asynchronous startup. Successful disposal calls `ReleaseCompleted`. `TryCleanupAll` retries every registered instance in one pass, keeps incomplete owners registered, and rethrows the first direct or nested OOM only after the pass. The application shutdown composition calls `TryCleanupAll` and verifies that it returns true before destroying the cleanup owner.

Host startup is a single transaction controlled by the `StartWorldAsync` cancellation token. A second start while the first is pending is rejected. `StopWorldAsync` during startup cancels the Host-owned pending transaction and waits for its rollback; shutdown itself has no cancellation token. Pre-cancelled starts, resolver faults, and destruction during an await release the temporary GameInstance; a non-disposed Host returns to `Stopped` and can start again after the failed transaction has completed.

`IActorLifetime.Create` and `Release` are paired for every World-owned Actor, including failed spawn transactions, self-destruction, and shutdown. Implementations must accept the Actor even when Unity destruction has already occurred. `Release` must permanently end that Actor instance; returning an Actor that has reached its terminal `Destroyed` lifecycle state to a pool is unsupported. Projects that use CycloneGames.Factory install the Factory companion package and compose `FactoryActorLifetime`; Factory types do not appear in GameplayFramework Runtime interfaces.

## Net Mode

| WorldNetMode | IsAuthority | Creates GameMode | Automatic local login |
| --- | --- | --- | --- |
| `Standalone` | Yes | Yes | Yes |
| `Client` | No | No | No |
| `ListenServer` | Yes | Yes | Yes |
| `DedicatedServer` | Yes | Yes | No |

Dedicated-server composition should use zero LocalPlayers. A Client World provides a non-authoritative scope; network transport and replication adapters are responsible for adding client-visible state.

## World States

~~~mermaid
stateDiagram-v2
    [*] --> Created
    Created --> Initializing: StartWorldAsync
    Initializing --> Playing: initialization commits
    Initializing --> Stopping: cancellation or failure
    Playing --> Stopping: StopWorldAsync, travel, or dispose
    Stopping --> Stopping: retry incomplete terminal cleanup
    Stopping --> Stopped: Actors and gameplay state end
    Stopped --> Disposed: leases and lifecycle resources released
    Disposed --> [*]
~~~

A World accepts new Actors only while `Initializing` or `Playing`.

## Initialization Order

`StartWorldAsync` performs this transaction:

1. Validate GameInstance state and WorldSettings.
2. Resolve WorldSettings into the internal definition owner exposed through `IWorldDefinition`.
3. Switch to the Unity main thread and assert owner-thread affinity.
4. Create the World and expose it as `CurrentWorld`.
5. Ask the configured `IWorldActorSource`, when present, to collect externally owned Actors and register its non-null, non-duplicate results.
6. Spawn and initialize GameMode in authoritative Worlds.
7. On authority, create GameState from the GameMode prefab's `gameStateClass` when configured.
8. Perform LocalPlayer login transactions.
9. Transition the World to `Playing`.
10. Publish BeginPlay to registered, active, non-deferred Actors.
11. Notify GameMode that the World has started.
12. Enable Actor Tick dispatch.

Any exception aborts initialization and starts the same staged terminal transaction used by shutdown. `CurrentWorld` and its cleanup owners remain reachable when that transaction is incomplete; only a fully disposed World is removed from the GameInstance.

## Shutdown and Travel

`GameInstance.StopWorldAsync(EndPlayReason)` and `World.ShutdownAsync(EndPlayReason)` expose no cancellation parameter. Once shutdown begins, cleanup no longer accepts cancellation:

1. World stops Actor Tick dispatch, enters `Stopping`, and commits cancellation of `LifetimeToken`.
2. GameMode removes each participant in stages: possession, GameSession registration, GameState PlayerState membership, World PlayerController membership, then associated Actor destruction. A failed stage keeps the exact participant owner reachable and prevents later participant stages from being repeated out of order.
3. Remaining Actor entries advance through CameraContext cleanup when applicable, bookkeeping detachment, one-shot World unbind, one-shot lifetime ownership transfer, and registry removal. Completed stages are recorded so retries neither repeat callbacks nor release the same Actor twice. Scene and external Actor GameObjects are not destroyed by the World.
4. The camera-output arbiter attempts every unique lease once in the pass. Failed leases remain owned; successful leases are removed.
5. Only after Actor and camera-output ownership has completed does the internal definition owner release registered external asset owners in reverse order.
6. Only after definition cleanup succeeds does World dispose its lifetime cancellation source.
7. World enters `Disposed`, GameInstance clears `CurrentWorld`, and the application cleanup owner releases the completed GameInstance registration.

If any owner remains, World stays in `Stopping`. A non-OOM incomplete pass throws the preallocated `WorldShutdownIncompleteException`; its retained World exposes gameplay, Actor, camera-output, WorldSettings-lease, and lifetime-token pending diagnostics. A direct or nested terminal OOM is preserved while required stages continue and is rethrown afterward. GameInstance retains `CurrentWorld`, and GameplayWorldHost retains the registered owner even when it reports `Faulted`; calling stop again on the same owner thread retries only incomplete stages. If the Host is destroyed, the independent `IGameplayWorldTerminalCleanupOwner` remains the retry owner.

`GameMode.TravelToLevel(levelName)` commits a non-cancellable travel operation: it first stops the World with `EndPlayReason.Travel`, then calls `ISceneTransitionHandler.ChangeScene` with `CancellationToken.None`. Decide whether to begin travel and capture any cross-scene data before invoking it; once invoked, shutdown and destination navigation run to completion. The destination scene creates its own World.

`GameInstance.Dispose` is also retryable. It cancels its lifetime once, retries any retained World or definition owner, clears LocalPlayer associations, and releases its cancellation source in stages. `IsDisposalComplete` becomes true only when no terminal owner remains.

## WorldSettings and IWorldDefinition

## Authoring and Runtime Responsibilities

`WorldSettings` is a ScriptableObject authoring asset. Each class entry selects a prefab whose root contains exactly one component of the required framework type. Runtime startup resolves these prefab classes into an internal lifetime owner. Product code reads the immutable public `IWorldDefinition` view through `World.Definition`; the view exposes prefab properties but no disposal operation or external lease handle.

| Reference | Required | Runtime purpose |
| --- | --- | --- |
| GameMode | Yes | Authoritative rules and player orchestration |
| PlayerController | Yes | Participant Controller spawning |
| Pawn | Yes | Default non-spectator Pawn spawning |
| PlayerState | Yes | Participant identity/state spawning |
| CameraManager | No | Local camera runtime |
| SpectatorPawn | No | Spectator possession |

An authoritative GameState is configured through the GameMode prefab's `gameStateClass`; when that field is empty, authority startup leaves `World.GameState` null. A Client World receives its instance through the explicit replication boundary described under Familiar Runtime Queries.

The `GameMode`, `PlayerController`, `Pawn`, and `PlayerState` prefab classes are required. `CameraManager` and `SpectatorPawn` are optional. The WorldSettings Inspector validates required entries, prefab roots, reference source, and external location. Runtime configuration remains prefab-based: the fields select Actor classes to instantiate, not live scene objects.

## Reference Sources

| Source | Authoring value | Resolver requirement |
| --- | --- | --- |
| `DirectReference` | Direct prefab reference | None |
| `AssetReference` | Inspector-recorded asset location | Resolver must support `AssetReference` |
| `PathLocation` | Project-defined address/path | Resolver must support `PathLocation` |

Every external entry stores one explicit `AssetLocation` string. WorldSettings uses the selected source only to query `Supports`, then passes the location unchanged through `ResolveAsync<T>`, where `T` is the expected component type. WorldSettings stores no parallel identity metadata. The resolver owns location meaning, normalization, lookup, and lease policy.

Required references must resolve to non-null assets. An optional direct reference may be null. An optional external reference is considered configured whenever its location is non-empty and must then resolve successfully.

## Resolver Contract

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

`WorldSettingsAssetLoadResult<T>` contains only `Success`, `Asset`, and `Error`; ownership never travels in the result. Before each external resolve call, WorldSettings reserves one registrar slot. The resolver may register at most one non-null `IDisposable` owner for that call, and a registered owner must never be disposed by the resolver. A resolver that needs several backend handles pre-creates one composite owner, registers that owner before any handle-bearing await, cancellation observation, validation, or callback can fail, and places every handle under it.

WorldSettings preallocates the rollback exception carriers and lease quarantine before invoking external code. A resolver may complete or fault on a worker thread; result validation and rollback first return to the owner/main thread without cancellation. Partial failure releases registered owners in reverse order. A failed cleanup owner remains quarantined. `WorldSettingsLeaseCleanupException` and `WorldSettingsLeaseCleanupOutOfMemoryException` expose diagnostic failures and `PendingLeaseCount`, but no quarantine handle. Before either exception leaves the startup transaction, GameInstance adopts the quarantine exactly once. A Host's application-lifetime terminal registry retains that GameInstance and retries its terminal disposal; direct GameInstance composition keeps the same responsibility with its application owner. On successful resolution, only the internal definition owner can release the registered owners.

Resolver implementations must:

- respond to cancellation without bypassing registered ownership cleanup;
- return bounded error messages;
- register its single owner before the first failure-capable asynchronous boundary and never dispose it after registration;
- avoid storing mutable resolution state in WorldSettings;
- treat a location as untrusted input when it can originate outside project assets.

## AssetManagement Companion

The sibling package `com.cyclone-games.gameplay-framework-asset-management` provides `AssetManagementWorldSettingsReferenceResolver`. It receives an explicit `IAssetPackage`, supports `AssetReference`, and registers the resolve call's load-handle owner through `IWorldSettingsLeaseRegistrar` before awaiting completion. It does not support `PathLocation`.

~~~csharp
var resolver =
    new AssetManagementWorldSettingsReferenceResolver(assetPackage);

var instance = new GameInstance(
    new UnityActorLifetime(),
    localPlayerCount: 1,
    referenceResolver: resolver);
~~~

## Actor and World Ownership

## Actor Lifecycle

~~~mermaid
stateDiagram-v2
    [*] --> Constructed
    Constructed --> Initialized: Awake
    Initialized --> Playing: World BeginPlay or bound-World Start fallback
    Playing --> Ending: EndPlay requested
    Ending --> Ended: EndPlay returns
    Ended --> Initialized: non-owned Actor binds to replacement World
    Constructed --> Destroyed: OnDestroy
    Initialized --> Destroyed: OnDestroy
    Playing --> Destroyed: OnDestroy after EndPlay
    Ended --> Destroyed: OnDestroy
    Destroyed --> [*]
~~~

Override these hooks:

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

Each World binding publishes `BeginPlay` at most once. World owns the ordinary publication barrier; Unity `Start` only provides a fallback when the Actor is already bound and that World is already `Playing`. After shutdown, a non-owned scene or external Actor is unbound and can reset from `Ended` to `Initialized` when registered with a replacement World. A World-owned Actor cannot re-enter after ending. Each binding publishes `OnWorldUnbound` at most once, including direct destruction; when destruction occurs inside EndPlay, the terminal `Destroyed` state is not overwritten by `Ended`. `OnDestroyed` is the terminal Unity-destruction event and is separate from EndPlay. Its subscriptions use a copy-on-write array, so terminal dispatch consumes the already published snapshot without allocating. Non-OOM observer failures are logged and isolated. Direct or nested OOM is retained while base Actor cleanup and all published destruction observers finish, then the first OOM is rethrown.

An Actor subclass that overrides Unity `OnDestroy` must make base terminal cleanup unconditional: place local cleanup in `try` and invoke `base.OnDestroy()` from `finally`, or use an equivalent accumulator that still reaches the base call before propagating a failure. The built-in Controller, Pawn, PlayerState, GameMode, and CameraManager hierarchy follows this terminal rule. Skipping the base call can leave World registration, lifespan ownership, or observers unreleased.

Actor lifespan cancellation uses staged ownership. Once cancellation commits it is not repeated; the `CancellationTokenSource` remains owned until disposal succeeds, and re-entrant cleanup is rejected while that disposal is in progress. Terminal cleanup detects direct or nested OOM, finishes the required base boundary, and then propagates it without losing the retained source needed by a later retry.

An inactive Actor registered with a Playing World remains `Initialized` until it becomes active; `OnEnable` then asks the World to publish BeginPlay. The World rejects that fallback while the Actor is still a deferred spawn, so activation cannot bypass `FinishSpawningActor`.

EndPlay reasons include:

- `Destroyed`;
- `SceneUnload`;
- `WorldShutdown`;
- `Travel`;
- `InitializationFailure`;
- `ApplicationShutdown`;
- `RemovedFromWorld`.

## Primary Actor Tick

Primary Actor Tick is an optional World-lifecycle service and does not replace all Unity update mechanisms. An Actor with `ActorTickPhase.None` never enters a Tick registry and receives no per-frame framework callback.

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

Configure it through the Actor Inspector or in code:

| Member | Purpose |
| --- | --- |
| `ActorTickPhase` | Select None, Update, FixedUpdate, or LateUpdate |
| `CanEverTick` | True when a dispatchable phase is configured |
| `TickPhase` | Current primary phase |
| `IsActorTickEnabled` | Read the Runtime enable flag |
| `SetActorTickEnabled` | Enable or disable Runtime dispatch |
| `SetActorTickPhase` | Change the configured phase and move an enabled Actor between active-phase registries |
| `ConfigureActorTick` | Protected code-side phase and startup configuration |
| `Tick` | Protected virtual gameplay callback |

World calls `Tick` only when all of these conditions hold:

- World startup has completed and `LifecycleState` is `Playing`;
- the Actor remains registered, is not deferred, and has completed BeginPlay;
- the Actor component is active and enabled;
- its configured phase matches the current dispatch, and Runtime Tick is enabled.

Each active-phase registry contains only Actors whose Runtime Tick flag is enabled; disabling Tick removes an Actor from the hot-path list. Each phase uses a reusable snapshot. An Actor spawned, enabled, or moved into that phase during a callback participates beginning with the next dispatch of the target phase. An Actor that the snapshot has not yet visited is skipped if it has since been disabled, destroyed, or moved out of the current phase. World shutdown terminates the remaining entries. `GetTickActorCount` returns the current Runtime-enabled registry count. An exception from one Actor is logged with that Actor as context, and the phase continues with other Actors. Tick dispatch can run only on the owner thread and rejects re-entry.

Tick order is not a gameplay ordering contract. Registration and removal use dense swap-back structures, so dependencies between Actors must be expressed with explicit state, events, or orchestration rather than callback order.

Actor remains a MonoBehaviour, so a dedicated subclass or sibling component may still declare native Unity messages. Unity owns those messages; World registration and lifecycle gates do not control them. They are appropriate for narrow Unity-facing responsibilities whose lifecycle follows the component. `DisallowMultipleComponent` enforces one Actor identity per GameObject; additional gameplay capabilities belong in sibling components or composed pure C# objects.

One Actor has only one primary phase. Components requiring Unity physics callbacks, Animator callbacks, rendering callbacks, worker-scheduled simulation, or multiple independent phases should continue to use a focused MonoBehaviour adapter or a pure C# simulation owner. GameplayAbilities, movement, projectile, and presentation modules do not become Actor-Tick-driven merely because an Actor owns them.

`GameplayWorldHost` creates two sealed drivers at Runtime. `GameplayWorldTickDriver` has execution order `-9999` and forwards Update and FixedUpdate early. `GameplayWorldLateTickDriver` has execution order `9999` and forwards LateUpdate after ordinary default-order LateUpdate callbacks, allowing camera evaluation to observe their completed transforms. Projects that compose `GameInstance` directly must forward each selected Unity phase or custom-loop phase exactly once through `GameInstance.Tick`.

## Registration and Ownership

| API | World registry | Begin/End notification | World destroys GameObject |
| --- | --- | --- | --- |
| Configured `IWorldActorSource` | Yes | Yes | No |
| `RegisterActor` | Yes | Yes | No |
| `UnregisterActor` / `TryUnregisterActor` | Removes registration | EndPlay with the supplied reason | No |
| `SpawnActor` | Yes | Yes | Yes |
| `SpawnActorDeferred` | Yes | After Finish | Yes |

`IWorldActorSource.CollectActors(IWorldActorCollector)` is a cold-path composition boundary. The transaction-scoped collector exposes `Count`, `RemainingCapacity`, and `TryAdd`; a source must stop when `TryAdd` returns false and must not retain the collector. World ignores destroyed references, duplicate candidates, and Actors already registered by an earlier candidate. Exceeding `WorldRuntimeLimits.MaximumActorCount` aborts discovery before any collected candidate is bound. World shutdown or replacement during the callback also aborts the transaction, so a source cannot bind an Actor into a terminal World. `SceneWorldActorSource` traverses active and inactive children beneath the roots of one explicitly selected, loaded Scene without materializing a scene-wide Actor list. Its immutable `MaximumVisitedGameObjectCount` bounds traversal memory and work; exceeding that budget aborts initialization without partial registration. It records its creating thread, requires collection on that thread, and can be reused when a replacement World starts for the same loaded Scene. It never scans another loaded Scene.

`UnregisterActor` and `TryUnregisterActor` are available only for externally owned Actors. They remove the Actor from Tick and gameplay registries, publish EndPlay, clear the World binding and related Controller, PlayerStart, or GameState bookkeeping, and leave the GameObject alive. They reject World-owned Actors because those instances must complete their lifetime through `DestroyActor`.

`DestroyActor` is the explicit destruction command for any registered Actor. It removes the Actor from the World, publishes EndPlay, and destroys the GameObject. Play Mode uses the normal Unity destruction boundary; Edit Mode destroys it immediately. The injected `IActorLifetime` releases only World-owned spawned Actors; explicitly destroying a non-owned registered Actor uses the core Unity destruction helper and does not call the injected lifetime.

Destroying a committed PlayerController or its PlayerState escalates to participant logout so roster, GameState, LocalPlayer, Pawn, camera, and spectator state are cleaned up as one operation. Destroying the active GameMode while the World is `Initializing` or `Playing` escalates to complete World shutdown.

The Actor registry uses swap-back removal. Registry order, and the first result returned by `TryGetActor<T>`, are not stable selection policies.

Diagnostics and low-frequency tools can call `TryGetActorRegistration` over `0..ActorCount`. The call returns a readonly value and does not create a collection snapshot. Any Actor removal invalidates existing indices, so indices must not be persisted. Unity Actor references must be read on the main thread.

## World Runtime Limits and Admission

Core `WorldRuntimeLimits` is immutable and is supplied through `GameInstance` or `GameplayWorldComposition`. Runtime consumes this value directly when it constructs a World; no mirrored Unity configuration object or per-frame conversion is involved. It controls the per-World admission limit and construction-time capacities:

| Property | Default | Purpose |
| --- | ---: | --- |
| `MaximumActorCount` | `65,536` | Product-selected admission limit for this World |
| `InitialActorCapacity` | `128` | Actor registry, lifecycle scratch, and Actor index capacity |
| `InitialUpdateTickCapacity` | `128` | Update registry and reusable Tick scratch planning |
| `InitialFixedUpdateTickCapacity` | `32` | FixedUpdate registry planning |
| `InitialLateUpdateTickCapacity` | `32` | LateUpdate registry planning |

Every initial capacity must be non-negative. A value above the configured maximum is capped to that maximum. The capacities reserve managed collection storage; they do not pre-create Actors and do not prevent later growth up to `MaximumActorCount`. Choose them from measured scene and gameplay workloads rather than setting all values to the ceiling.

`WorldRuntimeLimits.MaximumSupportedActorCount` (`65,536`) is the absolute implementation ceiling, not the active budget of every World. Use `TrySpawnActor`, `TrySpawnActorDeferred`, and `TryRegisterActor` when capacity rejection is expected. `SpawnActor`, `SpawnActorDeferred`, and `RegisterActor` throw `InvalidOperationException` when the configured maximum has been reached. Existing Actor Tick, destruction, unregistration, and shutdown remain available at capacity.

`GetActorAdmissionSnapshot()` returns a Core `ActorAdmissionSnapshot` containing `ActorCount`, configured `MaximumActorCount`, current `AllocatedActorCapacity`, `PeakActorCount`, and the monotonic `RejectedAdmissionCount` without creating a collection snapshot. Use allocated capacity, peak, and rejection values for diagnostics and capacity tuning; they reset with the World and are not persisted.

## Deferred Spawn

Use deferred spawn when dependencies or state must be configured before BeginPlay:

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

When the spawned instance was active, World temporarily deactivates it until `FinishSpawningActor`. Repeating Finish for a registered Actor is idempotent. Finishing an unregistered Actor throws an exception.

## Actor Services

Actor also provides:

- owner and instigator references;
- transform and view-point helpers;
- renderer-visibility synchronization;
- exact ordinal tags bounded by Core `ActorTagLimits` (up to 64 tags of at most 128 characters each);
- generic, point, and radial damage dispatch;
- cancellable lifespan;
- optional World-scoped primary Tick;
- `HasAuthority`, which returns true before the Actor joins a World and follows World authority afterward;
- `FellOutOfWorld` and `KillZVolume`.

Actor owner, Controller possession, and World ownership are independent relationships.

`DamageEvent` is a readonly value created with `MakeGenericDamage`, `MakePointDamage`, or `MakeRadialDamage`. Point factories require finite hit geometry; radial factories require a finite origin and `0 <= innerRadius <= outerRadius`. `TakeDamage` accepts the value by `in`, calls its allocation-free `Validate` ingress check, and rejects default, unknown-type, or invalid geometry before dispatch. Point and radial observers use `DamageEventHandler` and also receive the same value by `in`. The value contains the event type, optional `IDamageType`, and event-specific geometry; external gameplay systems retain their own stable identifiers and immutable context snapshots.

Subscriptions to `OnTakePointDamage` and `OnTakeRadialDamage` publish copy-on-write observer snapshots. Adding or removing an observer is an owner-thread boundary after the Actor is bound and can allocate; damage dispatch traverses the published array without managed allocation.

After `InternalTakeDamage` returns a valid committed amount, point and radial dispatch calls the typed `ReceivePointDamage`/`ReceiveRadialDamage` receiver, every published observer, and finally `ReceiveAnyDamage`. Each receiver and each observer independently logs and isolates non-OOM exceptions. A typed-receiver failure does not skip observers or generic dispatch; an observer failure does not skip later observers or generic dispatch; a generic-receiver failure does not change the returned committed damage. A direct or nested OOM is rethrown immediately from the failing receiver or observer, so later damage callbacks and the normal committed-damage return do not run for that call.

Tag bulk operations use span boundaries:

~~~csharp
int copied = actor.CopyTagsTo(destinationSpan);
actor.ReplaceTags(replacementSpan);
~~~

`CopyTagsTo(Span<string>)` writes into caller-owned storage. `ReplaceTags(ReadOnlySpan<string>)` validates the complete input before mutating the Actor, removes duplicate ordinal values, and accepts an empty span to clear the set. These overloads do not require an `IEnumerable<string>` adapter, boxing, or creation of a transfer array when the caller already owns compatible span storage. Both operations remain bounded by `ActorTagLimits`; replacement is an owner-thread mutation.

## Familiar Runtime Queries

Common gameplay queries are available without a global service locator:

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

`GetAuthGameMode` returns null in a non-authoritative World. Generic getters use safe casts and also return null when the active object does not match the requested type. `GameInstance.GetWorld()` returns the current World. Live GameInstance and World queries—including lifecycle state, current World, LocalPlayers, Actor and PlayerController registries, Tick counts, and indexed registration reads—require the owner thread. On a Client World, a replication adapter registers the received GameState Actor and commits it with `World.SetReplicatedGameState`; replacing a non-null committed instance is rejected, and destroying or explicitly clearing that Actor releases the World reference before another instance can be committed. The adapter exposes received Controllers through `GetFirstPlayerController`/`GetPlayerController` by calling `CommitReplicatedPlayerController` after the Controller and its PlayerState are registered and the Controller is initialized; an optional LocalPlayer must be the exact slot owned by that GameInstance. Destroying the Controller clears the committed World and LocalPlayer associations. These APIs are scoped to the object graph and do not create ambient global state.

`World.PlayerControllers`, `World.PlayerStarts`, and `GameState.PlayerArray` return concrete `OwnerThreadReadOnlyList<T>` live views; `GameInstance.LocalPlayers` uses the same contract. `Count`, the indexer, enumerator creation, `Current`, and `MoveNext` enforce the owner thread on every access. Retaining a view or enumerator and using it from a worker thread cannot bypass the check. `LocalPlayer.PlayerController` also performs the owner check on every read and internal assignment. A concrete-view `foreach` on the owner thread uses the struct enumerator and creates no managed allocation.
