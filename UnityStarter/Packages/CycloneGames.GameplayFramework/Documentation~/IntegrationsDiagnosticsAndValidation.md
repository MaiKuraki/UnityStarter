# GameplayFramework integrations, diagnostics, and validation

[English README](../README.md) | [简体中文](IntegrationsDiagnosticsAndValidation.SCH.md)

## Integrations

GameplayFramework Core has no engine references. GameplayFramework Runtime depends on Core plus its declared Unity-facing package and asmdef references. Optional product bridges either live in a sibling companion package or in a gated integration assembly whose third-party dependency can be absent.

| Package | Assembly | Capability | Enablement |
| --- | --- | --- | --- |
| GameplayFramework package | `CycloneGames.GameplayFramework.Runtime.Integrations.Cinemachine` | `CinemachineCameraOutput` | Explicit reference; compiled only for supported Cinemachine versions |
| `com.cyclone-games.gameplay-framework-factory` | `CycloneGames.GameplayFramework.Runtime.Integrations.Factory` | `FactoryActorLifetime` | Install companion and Factory; explicit reference |
| `com.cyclone-games.gameplay-framework-asset-management` | `CycloneGames.GameplayFramework.Runtime.Integrations.AssetManagement` | `AssetManagementWorldSettingsReferenceResolver` | Install companion; explicit reference |
| `com.cyclone-games.gameplay-framework-gameplay-abilities` | `CycloneGames.GameplayFramework.Runtime.Integrations.GameplayAbilities` | AbilitySystem provider and Actor-info helpers | Install companion; explicit reference |
| `com.cyclone-games.gameplay-framework-gameplay-tags` | `CycloneGames.GameplayFramework.Runtime.Integrations.GameplayTags` | Actor tag-container extension methods | Install companion; explicit reference |
| `com.cyclone-games.gameplay-framework-networking` | `CycloneGames.GameplayFramework.Networking.Core` | Pure protocol, security-policy composition, Actor migration codec, and damage validation | Install companion and Networking; explicit reference from protocol code |
| `com.cyclone-games.gameplay-framework-networking` | `CycloneGames.GameplayFramework.Networking.Runtime` | Actor capture/apply, shared replication capture, and Runtime session adapters | Explicit reference from Unity replication code |
| GameplayFramework package | `CycloneGames.GameplayFramework.Runtime.Integrations.Navigathena` | `ISceneTransitionHandler` adapter | Explicit reference; conditionally compiled |

## Factory Actor Lifetime

The Factory companion adapts Factory's `IUnityObjectLifetime` to core `IActorLifetime`. Supply `FactoryActorLifetime` through `GameplayWorldComposition` or directly to `GameInstance`. World remains the sole owner of created Actor instances and pairs every successful creation with one release. This boundary is intended for creation/destruction policy; it does not make terminal Actor instances reusable. UPM installation resolves the companion's declared GameplayFramework and Factory dependencies. In an embedded `Assets` layout, its physically separate asmdef references both modules directly; no PlayerSettings define is required.

## AssetManagement

Install the AssetManagement companion when WorldSettings entries use `AssetReference`. Compose an explicit `IAssetPackage` and pass the resolver through `GameplayWorldComposition` or directly to GameInstance.

## GameplayAbilities

Implement `IAbilitySystemProvider` on an Actor or one of its components, then use:

- `TryGetAbilitySystem`;
- `InitializeAbilityActorInfo`.

Owner and avatar overrides are explicit parameters. Without overrides, the helper uses Actor owner when available and uses the Actor as the avatar.

The GameplayAbilities companion does not schedule `AbilitySystemComponent.Tick`. The ability-system owner selects its clock and forwards it explicitly. When a World-lifecycle gate is required, a GameplayFramework Actor can forward from primary Tick; an independent Unity composition can retain a dedicated MonoBehaviour driver. Movement and physics components continue to own their own phases.

## GameplayTags

Add `GameObjectGameplayTagContainer` to the Actor GameObject. The integration provides:

- `TryGetGameplayTagContainer`;
- `ActorHasGameplayTag`;
- `AddGameplayTag`;
- `RemoveGameplayTag`.

Actor's lightweight string tags and the GameplayTags container are independent APIs.

These extension methods perform component discovery and should be used only during composition, initialization, and other cold paths. Code that checks or modifies tags repeatedly should call `TryGetGameplayTagContainer` once, retain the returned container for the Actor/component lifetime, and use the cached reference directly. The integration provides no hidden per-frame cache and does not take ownership of the container.

The GameplayTags integration is delivered by its sibling companion package, which owns the GameplayTags dependency. GameplayFramework Core and Runtime do not reference GameplayTags. Consumers explicitly reference the companion integration assembly from their own asmdef; `autoReferenced: false` prevents unrelated assemblies from acquiring the API implicitly.

## Networking

The Networking sibling package provides two explicit layers. `CycloneGames.GameplayFramework.Networking.Core` has no engine references and owns protocol messages, bounds, codecs, security-policy composition, and validation. Shared `CycloneGames.Networking.Core` owns replication objects, observers, policies, budgets, and `NetworkReplicationPlanner`. `CycloneGames.GameplayFramework.Networking.Runtime` owns `NetworkGameSessionAdapter`, Actor capture/apply, replication snapshot capture, and every adapter that reads or mutates Unity gameplay objects.

`NetworkGameSessionAdapter` can be supplied as the authoritative `IGameSession`. A client replication adapter registers its received GameState Actor and calls `World.SetReplicatedGameState`; it registers and initializes each received PlayerController and PlayerState before calling `World.CommitReplicatedPlayerController`. Both client-only commit boundaries run on the World owner thread and reject authority Worlds. Transport callbacks must be authenticated and marshalled to that thread before they call gameplay APIs.

Registration stages both identity indexes before either becomes visible. If a custom composed session cannot roll back a post-commit registration failure, `NetworkGameSessionAdapter` retains exactly one recovery owner, reports `HasRegistrationRollbackFault`, and rejects later registrations. After correcting the session, call `TryRecoverRegistrationRollback()` on the owner thread before admitting another participant.

Protocol code references Networking Core. Unity replication code references Networking Runtime and every GameplayFramework assembly whose types it uses directly. GameplayFramework Core and Runtime do not reference the Networking companion.

Actor migration keeps its transport value in Networking Core. `ActorMigrationState` stores `NetworkVector3`, `NetworkQuaternion`, prefab definition ID, bounded readonly tags, and other transport-facing Actor state without a Unity object reference. Networking Runtime provides `ActorNetworkingExtensions.CaptureMigrationState` and `ApplyMigrationState` to convert between this value and an Actor. `CaptureReplicationObject` samples Actor state into the shared `CycloneGames.Networking.Replication.NetworkReplicatedObject` consumed by `NetworkReplicationPlanner`. Observer construction and replication planning use the shared Networking contracts directly. These conversions belong at explicit replication or travel boundaries, not in Actor Tick.

## Navigathena Package Boundary

The Navigathena integration requires the UPM package named `com.mackysoft.navigathena` and supports `[1.1.0,2.0.0)`. GameplayFramework's `package.json` does not declare a Navigathena dependency, so installing GameplayFramework does not install Navigathena. A new major version requires API compatibility validation before extending the range.

The integration asmdef owns these enablement rules:

~~~text
versionDefines: com.mackysoft.navigathena [1.1.0,2.0.0) -> CYCLONEGAMES_HAS_NAVIGATHENA
defineConstraints: CYCLONEGAMES_HAS_NAVIGATHENA
autoReferenced: false
~~~

When Package Manager has not resolved Navigathena, neither the integration assembly nor its tests participate in compilation. GameplayFramework Runtime, Editor tools, samples, and core tests do not depend on Navigathena. No scripting define needs to be maintained in PlayerSettings.

Code that calls the adapter should reside in the project's own integration asmdef. That asmdef must reference the GameplayFramework integration and Navigathena assemblies and configure its own `versionDefines`/`defineConstraints`; a symbol generated by a version define applies only to its owning assembly:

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

## Minimal Navigathena Composition

The default adapter treats the string received from `ISceneTransitionHandler` as a built-in scene name. It passes a null transition director to Navigathena, allowing `StandardSceneNavigator` to use its configured default transition.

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

After the World enters Playing, authority-side code can request level travel:

~~~csharp
await world.GameMode.TravelToLevel("Stage02");
~~~

The call is the commit boundary for travel. Decide whether to proceed before invoking it; it stops the current World and calls the adapter with `CancellationToken.None`, so caller cancellation cannot interrupt shutdown or navigation after the operation begins. The destination scene's composition root starts its own World. Initialize the supplied `ISceneNavigator` according to the Navigathena lifecycle before gameplay travel occurs.

## Composing Navigathena Through the Host

When `GameplayWorldHost` owns the GameInstance, provide the Navigator through composition before the Host starts:

~~~csharp
var sceneTransitions =
    new NavigathenaSceneTransitionHandler(sceneNavigator);

host.Configure(new GameplayWorldComposition(
    new UnityActorLifetime(),
    terminalCleanupOwner,
    sceneTransitionHandler: sceneTransitions));
~~~

The project composition root calls `Configure` before Unity invokes the Host's `Start`. If it cannot guarantee that order, disable **Auto Start** and call `StartWorldAsync` after configuration completes. `GameplayWorldHost` is sealed; integration is performed through `GameplayWorldComposition`, not inheritance.

## Custom Navigathena Requests

`NavigathenaLoadSceneRequestFactory` receives the operation type and scene key for every Change, Push, and Replace. It returns a complete Navigathena `LoadSceneRequest`, allowing one adapter to select custom scene identifiers, transition directors, scene data, and interrupt operations without adding those types to GameplayFramework's core contracts.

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

Scene keys are product-side input. The resolver should reject unknown or malformed keys before constructing an identifier. Navigathena history, `Reload`, direct progress reporting, and navigation operations outside `ISceneTransitionHandler` remain available through the injected `ISceneNavigator`.

The integration asmdef references its dependency assemblies directly. Companion packages own their own dependencies; gated core integrations disappear from compilation when their supported optional dependency is absent.

## Editor Tools

| Tool | Capability |
| --- | --- |
| Actor Inspector | Serialized Actor fields, primary Tick authoring, derived fields, multi-object editing, Runtime lifecycle and Tick state, and Play Mode Tick enable/disable controls |
| ActorTag drawer | Searchable selection for fields marked with `ActorTagAttribute` |
| WorldSettings Inspector | Required/optional summary, Direct/Asset/Path authoring, and validation button |
| GameplayWorldHost Inspector | WorldSettings and external-resolver guidance, explicit-composition status, effective local-player count, Runtime state, and Start/Stop controls |
| GameMode Inspector | Runtime mode state and PlayerController roster with Ping |
| PlayerStart Inspector | Configurable 3D, side-scroller, and top-down scene gizmos |
| CameraManager Inspector | Configured/active output, owner, pose, blend, view target, mode, and FOV telemetry |
| CinemachineCameraOutput Inspector | Optional active CinemachineCamera and CinemachineBrain telemetry when the integration is compiled |
| CameraActionStateBehaviour Inspector | Conditional enter/exit/progress authoring and capacity guidance |
| Camera Debug Window | Buffered camera telemetry using measured realtime sample intervals, graphs, and configurable alerts |
| World Debugger | Host, World, session, Actor admission/allocated-capacity/peak/rejection diagnostics, per-phase Tick counts, and 32-entry pages of indexed Actor registrations |
| Project Validation | Read-only scan of WorldSettings assets and loaded-scene Hosts, including same-Scene auto-start conflict detection and required external-resolver composition guidance |

Open the camera window through:

~~~text
Tools > CycloneGames > GameplayFramework > Camera Debug Window
~~~

World and authoring tool entries are:

~~~text
Tools > CycloneGames > GameplayFramework > World Debugger
Tools > CycloneGames > GameplayFramework > Project Validation
~~~

The camera window samples only in Play Mode. Sampling modes are Off, Basic, and Full. Sampling frequency is configurable from 5 to 120 Hz. The in-memory ring buffer is configurable from 120 to 2048 samples and defaults to 600. Full mode computes linear and angular speed from the measured `realtimeSinceStartupAsDouble` interval between successful samples, so Editor scheduling delay is not mistaken for the configured nominal interval. Alert thresholds cover FOV delta, remaining blend time, blend stall, and motion speed.

World Debugger reads at most 32 dense registration indices per visible page and does not materialize a World-wide Actor snapshot. Automatic Host binding is refreshed on hierarchy changes or by the explicit **Find Loaded Host** action, avoiding repeated scene-wide searches on the repaint path. Project Validation groups enabled auto-start Hosts by loaded Scene: multiple Hosts conflict only when they would auto-start in the same Scene-scoped Actor domain.

Editor diagnostics are observational only. Validate performance in a target Player and the Profiler before using diagnostic results as release evidence.

## Persistence and Data Ownership

The framework writes no Runtime save file or preference key.

| Data | Owner | Storage provided by the module | Version control | Lifecycle and cleanup |
| --- | --- | --- | --- | --- |
| WorldSettings | Project authoring | ScriptableObject asset with one direct prefab or one `AssetLocation` per class entry | Usually tracked | Edit and validate the serialized asset |
| Actor phase and startup Tick flag | Scene/prefab authoring | Serialized MonoBehaviour fields | Usually tracked | Edit through Actor Inspector; use Runtime APIs for temporary changes |
| GameModeConfig, PawnConfig, CameraProfile | Project authoring | ScriptableObject assets | Usually tracked | Edit and validate through their Inspectors; an assigned PawnConfig is applied by Pawn during Awake |
| CameraActionPreset, CameraActionMap | Project authoring | ScriptableObject assets | Usually tracked | Keep action keys consistent with consumer configuration |
| `IWorldDefinition` view and internal definition owner | World Runtime | Memory only | No | Public view is readonly; staged World shutdown releases the internal owner's registered resolver resources in reverse order |
| GameplayWorldTerminalCleanupRegistry | Application Runtime composition | Memory only | No | Retains incomplete GameInstances for owner-thread retry; release only after `TryCleanupAll()` returns true |
| GameplayWorldHost, GameInstance, LocalPlayer, World | Runtime composition | Memory only | No | Host startup registers before World startup; explicit Stop/Dispose or terminal-owner retry completes staged cleanup |
| CameraOutputLeaseArbiter ownership registry | Runtime composition | Memory only | No | Releases entries per World shutdown; discard after all sharing Worlds have stopped |
| PlayerStateSnapshot | Save/network adapter | Core in-memory value | Adapter-specific | Validate the persistence or protocol envelope before restore |
| MatchStateSnapshot | Save/network adapter and clock owner | Core in-memory value without a schema envelope | Adapter-specific | Restore only in a compatible clock epoch and validated product format |
| Camera debug samples | CameraDebugWindow | Editor memory only | No | Clear the buffer or close/reload the window |
| World Debugger and Project Validation state | Editor window | Editor memory only | No | Close or reload the window; no EditorPrefs or SessionState writes |

For saved data:

1. Capture `PlayerStateSnapshot` or `MatchStateSnapshot` at a controlled boundary.
2. Pass the value to a dedicated save service.
3. Include slot, format, and integrity metadata owned by the save service.
4. Write atomically to the platform persistent-data location.
5. Validate size and integrity before deserialization.
6. Validate the payload against the product format expected by the current build.
7. Call the corresponding `TryRestore...` API and handle its error, including match-clock epoch rejection.

Select and validate a serializer that supports readonly snapshot properties on the target backend; Unity `JsonUtility` does not serialize these contracts directly. Neither Core snapshot carries a storage schema version; the save or protocol envelope owns format identification and compatibility.

## Performance, Threading, and Platform Notes

## Thread Ownership

- GameInstance and World mutations run on one owner thread.
- GameInstance records the constructor thread ID.
- GameInstance and World live-state reads, collection views, registry queries, and GameState runtime APIs assert that same owner before accessing mutable state. `World.Definition` returns the readonly `IWorldDefinition`, and every property read through a retained definition view repeats the same owner-thread check.
- `LocalPlayers`, `PlayerControllers`, `PlayerStarts`, and `PlayerArray` expose live `OwnerThreadReadOnlyList<T>` views whose count, indexer, enumerator creation, `Current`, and `MoveNext` repeat the owner check even after the view or enumerator has been retained. `LocalPlayer.PlayerController` guards every read and internal assignment.
- CameraContext captures its construction thread. Its live getters, view-target and mode mutations, `Clear`, and evaluation scope repeat a lock-free, allocation-free thread-ID check; only immutable `Owner` and `MaxCameraModes` omit that live-state guard.
- Each Actor captures a non-transferable lifecycle owner thread; while registered, mutation delegates to the World owner-thread check. Tick dispatch, phase changes, Runtime enable changes, and first CameraContext access follow this contract.
- CameraManager guards every public live-state/output getter and public mutation/evaluation API before any Unity-object lookup, including access through a retained reference.
- Network, file, and asset callbacks must marshal to the Unity main thread before mutating framework state.
- Unity object and camera-output operations run on the Unity main thread. Optional camera backends follow the same rule.
- `CameraOutputLeaseArbiter` captures its construction thread; every World sharing it acquires and releases leases on that owner thread.
- WorldSettings resolver I/O can complete on other threads. Each call registers at most one owner through `IWorldSettingsLeaseRegistrar` before its first failure point; multiple backend handles belong to one pre-created composite owner. Result validation, ownership transfer, and rollback marshal without cancellation to the owner thread. `WorldSettingsAssetLoadResult<T>` carries no lease, product code receives only the readonly `IWorldDefinition` view, and internal disposal remains a staged World responsibility.
- `ParticipantRoster` and `GameSession` capture their constructing thread as the single owner and add no locks.
- `MatchStateMachine` captures its constructing thread; a successful `TryRestore` creates a state machine owned by the restoring thread.
- Reads of their mutable state and every mutation assert that owner. Cross-thread access fails with `InvalidOperationException` instead of observing a potentially inconsistent roster, match clock, or Runtime binding.
- Immutable limit values and static validation/transition-policy functions do not read mutable instance state. Worker results still marshal to the owner before accessing a live roster, match state machine, or session.
- Async APIs use UniTask and propagate cancellation during startup and asset resolution. World initialization links caller, GameInstance, and World lifetime tokens; beginning shutdown cancels pending async login so startup cannot continue committing. Stop and shutdown then run to completion without accepting a cancellation token.

## Bounded Structures

| Structure/input | Limit or default |
| --- | --- |
| LocalPlayer slots | At most 8 |
| World Actor registrations | Configured by `WorldRuntimeLimits.MaximumActorCount`; never above `WorldRuntimeLimits.MaximumSupportedActorCount` |
| Initial World collection capacities | Actor 128, Update 128, FixedUpdate 32, LateUpdate 32; each capped to the configured Actor maximum |
| Actor string tags | At most 64; each at most 128 characters |
| Login text inputs | name/address/options: 64/256/1024 characters respectively |
| Total GameSession participants | At most 100,000 |
| CameraContext modes | Fixed per context; default 8 |
| CameraManager post-processors | At most 16 |
| `CameraOutputResourceSet` resources | 1 through `CameraOutputLimits.MaximumResourceCount` (4) per snapshot |
| CameraActionStateBehaviour tracking | At most 8 Animator/layer pairs |
| CameraActionBinding active/pool counts | Configurable; default 8 each, hard maximum 64 each |
| CameraActionMap / inline action / Timeline mapping entries | Hard maximum 256 each |
| Actor primary Tick phase | One phase per Actor; hot-path registry size depends on Runtime-enabled Actors |

`WorldRuntimeLimits.MaximumSupportedActorCount` is an implementation safety ceiling, not a product budget. Use `WorldRuntimeLimits` to define a measured per-World maximum and initial capacities, use the `Try*` admission APIs for recoverable rejection, and monitor peak/rejection diagnostics. Roster growth is bounded separately by GameSession limits.

## Allocation Points

When profiling, inspect these cold-path or boundary operations:

- World construction when configured initial collection capacities are reserved;
- configured World Actor-source collection and growth beyond those initial capacities;
- camera-output arbiter ownership-registry growth beyond its configured initial capacity;
- WorldSettings resolution and lease-array creation;
- persistence/serializer work performed after PlayerState snapshot capture;
- first use of Actor tags and renderer buffers;
- Actor lifespan cancellation-source creation;
- point/radial damage-observer and `OnDestroyed` subscription changes, which publish copy-on-write arrays; warmed damage dispatch and terminal destruction reuse their published arrays without creating a dispatch snapshot;
- Tick registry and reusable-snapshot capacity growth during Actor registration;
- CameraContext construction;
- explicit CameraActionMap warmup and atomic lookup-snapshot construction;
- mode creation when the CameraActionBinding pool is empty;
- string parsing from timed Animation Events;
- diagnostic-window buffer resizing.

Actor Tick dispatch traverses a reusable phase snapshot and does not scan Actors whose Tick phase is None. Core rule composition adds no per-Actor mirror object or per-frame synchronization pass: one roster belongs to a GameSession and one state machine belongs to a GameState. Dense registries, fixed camera arrays, and reusable Tick collections are designed to reduce steady-state allocation after capacities stabilize. Startup, Actor creation/release, snapshot serialization, resolver work, logging backends, user callbacks, optional integrations, and collection growth can allocate. The module does not claim global zero-GC behavior; use allocation profiling with representative workloads on target hardware.

## Player, IL2CPP, and Server Builds

- `CycloneGames.GameplayFramework.Core` sets `noEngineReferences: true` and contains only engine-independent rule and value types.
- `CycloneGames.GameplayFramework.Runtime` references Core, UnityEngine, Mathematics, UniTask, and Logging contracts. Cinemachine, Factory, AssetManagement, GameplayAbilities, GameplayTags, and Networking remain isolated behind optional integration or companion assemblies.
- GameplayWorldHost uses separate sealed early and late MonoBehaviour drivers. Direct GameInstance composition must provide an equivalent loop owner.
- PlayerStateSnapshot serialization is external. Reflection-based serializers may require AOT metadata or link preservation.
- DedicatedServer mode suppresses automatic local login, but the Runtime assembly still contains its declared dependencies.
- Client mode does not provide replication by itself.
- Mono, IL2CPP, managed stripping, headless/server, and every target platform require representative Player-build validation.

Owner-thread enforcement and bounded inputs provide consistent failure rules, but the framework does not make Unity physics, floating-point results, Actor-source order, user callbacks, or third-party integrations deterministic across hardware. Products that require lockstep or replay determinism must provide a deterministic simulation model, clock, ordering policy, numeric policy, and target-platform verification above this gameplay-flow layer.

## Examples from Basic to Advanced

## Use Core Rules Without Unity Objects

Reference `CycloneGames.GameplayFramework.Core` and import `CycloneGames.GameplayFramework.Core`. A roster can validate and commit bounded participant membership without a GameObject:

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

The thread that constructs the roster owns it. `EvaluateRegistration`, `Register`, `Remove`, `ChangeCategory`, `Contains`, `TryGetCategory`, and `AtCapacity` enforce that owner.

A match-state machine accepts application-owned monotonic timestamps from one explicit epoch:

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

Core does not read Unity time or schedule updates. Runtime GameState reads the `IMatchClock` supplied by composition; a pure simulation or server supplies its own epoch and monotonic clock. Reuse an epoch only while its timebase remains continuous.

## Query World Actors

~~~csharp
if (world.TryGetActor<PlayerStart>(out PlayerStart start))
{
    Vector3 startLocation = start.GetActorLocation();
}
~~~

Type lookup is suitable for discovery, not deterministic selection. Product selection should use an explicit identifier or policy.

## Create an Actor That Optionally Participates in Tick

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

Add this component to a scene object or spawn it through World. World begins dispatch only after BeginPlay. Call `SetActorTickEnabled(false)` to pause this Actor without disabling its GameObject; call `SetActorTickPhase` to change phases on the owner thread. The [CycloneGames.GameplayFramework.Sample](../CycloneGames.GameplayFramework.Sample/README.md) package provides a compilable counterpart at `Samples/Sample.PureUnity/UnitySampleRotatingActor.cs`.

## Forward a Directly Composed GameInstance

`GameplayWorldHost` already owns these forwards. A custom composition root should call the same instance once in every phase that it owns:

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

Do not add a second forwarder when GameplayWorldHost is present. A headless host can call the same API from an explicit loop, but delta must be validated, finite, and non-negative. Explicit ticking alone does not make gameplay deterministic.

## Deferred Spawn and Possession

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

The Controller must already be registered and initialized for the same World.

## Authoritative Remote Login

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

Authentication and transport checks must complete before this call. Run the call on the World owner thread.

## Capture and Restore Participant State

~~~csharp
PlayerStateSnapshot snapshot = sourcePlayerState.CaptureSnapshot();

if (!targetPlayerState.TryRestoreSnapshot(snapshot, out string error))
{
    throw new InvalidDataException(error);
}
~~~

`PlayerStateSnapshot` is a readonly Core value; `CaptureSnapshot` and `TryRestoreSnapshot` are Runtime facade APIs. A persistence integration owns file paths, serialization envelopes, atomic replacement, integrity, and encryption policy.

## Capture and Restore Match State

~~~csharp
MatchStateSnapshot snapshot = sourceGameState.CaptureMatchStateSnapshot();

if (!targetGameState.TryRestoreMatchStateSnapshot(in snapshot, out string error))
{
    throw new InvalidDataException(error);
}
~~~

The target GameState must use a clock with the snapshot's epoch, and its current timestamp must be at or after `CapturedTimestamp`. The adapter that moves the snapshot owns the storage or protocol schema and the continuity of that clock domain.

## Validate a Lightweight Actor Tag

Core provides the same bounded tag validation used by Runtime Actor operations:

~~~csharp
if (!ActorTagLimits.TryValidate(tag, out ActorTagValidationResult result))
{
    throw new ArgumentException($"Invalid Actor tag: {result}", nameof(tag));
}
~~~

`NullOrWhiteSpace` and `TooLong` are explicit validation results. An Actor additionally enforces `ActorTagLimits.MaximumTagCount` when adding or replacing tags.

## Custom Camera Mode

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

Remove the same mode instance when the flow that owns the action ends.

## Validation

## EditMode Tests

The Core test assembly covers:

- participant capacity, duplicate identity, registration, removal, and spectator-category accounting;
- bounded login requests and `PlayerLoginStatus` values;
- match-state transitions, epoch validation, elapsed-time accounting, snapshot capture/restore, owner-thread transfer on restore, and reset rules;
- World limits, Actor admission snapshots, player snapshots, and Actor-tag bounds without UnityEngine references.

The Unity EditMode test assembly covers:

- World modes and invalid-value rejection, startup rollback, client GameState/PlayerController commit boundaries, scoped Actor-source discovery, parallel Scene isolation, non-owned Actor unregistration/reuse, trusted local-login validation, bounded admission and participant-staging failure results, staged participant/GameMode terminal cleanup, logout, retained live-view/enumerator owner-thread enforcement, `Stopping` retry, `WorldShutdownIncompleteException`, and final CurrentWorld cleanup;
- terminal Actor-lifetime pairing and staged Actor teardown across successful destruction, spawn failure, self-destruction, shutdown, throwing release, retained cleanup owners, and direct or nested OOM;
- WorldSettings validation, single-location external references, one-owner `IWorldSettingsLeaseRegistrar`, composite-handle ownership, result-without-lease, worker completion marshalled to the owner thread, startup cancellation, quarantine, and retryable lease disposal;
- GameplayWorldHost composition, independent fixed-capacity terminal-cleanup ownership, registration before startup, pre-cancelled and pending-start cancellation, destruction during await, application-lifetime transfer, fault retry, reentrant-start rejection, immutable WorldRuntimeLimits, Actor admission/allocated-capacity/peak/rejection diagnostics, indexed World inspection, custom Inspectors, and project validation;
- Actor tags, readonly damage-event validation and `in` dispatch, copy-on-write damage observers, typed/generic receiver and per-observer non-OOM fault isolation through committed damage return, immediate direct/nested OOM propagation, allocation-free published `OnDestroyed` dispatch, unconditional base cleanup, staged lifespan-source ownership, possession, Pawn input, PawnConfig application/validation, primary Tick phases, Runtime gates, mutation safety, re-entry rejection, exception isolation, immutable lifecycle-owner capture, and bound/unbound owner-thread enforcement;
- PlayerState snapshots, session identity locks, atomic spectator changes, and post-commit Pawn notification;
- GameState transitions, clock configuration before registration-time BeginPlay, custom match-clock composition, committed-state observer isolation and OOM guard reset, match snapshots, and World-scoped PlayerStart;
- CameraContext capacity, retained-context owner-thread enforcement, transactional mode changes, lifecycle-fault retention before OOM propagation, frozen evaluation, boolean `Clear` recovery, PlayerController terminal retry ownership, CameraActionBinding committed-context and deferred-removal cleanup after Unity owner fake-null, pool ownership, evaluation mutation guards, deferred clear, teardown order, view-target policy, and action limits;
- readonly CameraPose validation, last-known-good containment, allocation-free built-in camera curves, side-effect-free output discovery, immutable resource-snapshot validation, activation with the leased snapshot, core UnityCameraOutput, atomic multi-resource ownership, shared-arbiter exclusion across parallel Worlds, all-unique-lease terminal attempts before OOM propagation, retained leases after failed deactivation, independent Cinemachine-state restoration, lease-fault reporting, destroyed-resource handling, reset, replacement, teardown, and failure isolation;
- CameraContext, GameSession, and 1,000 opt-in Actor Tick performance benchmarks;
- request mapping, customization, validation, and cancellation forwarding when a supported Navigathena package is installed.

Run it from Unity Test Runner:

~~~text
Window > General > Test Runner > EditMode
Assembly: CycloneGames.GameplayFramework.Core.Tests.Editor
Assembly: CycloneGames.GameplayFramework.Tests.Editor
~~~

After installing Navigathena `[1.1.0,2.0.0)`, also run:

~~~text
Assembly: CycloneGames.GameplayFramework.Integrations.Navigathena.Tests.Editor
~~~

Without Navigathena installed, confirm that neither the integration assembly nor its test assembly appears in `Library/ScriptAssemblies`, then run the Core and Unity package test assemblies above.

Run optional integration and companion tests for every package included by the product:

| Capability | EditMode test assembly |
| --- | --- |
| Cinemachine output | `CycloneGames.GameplayFramework.Integrations.Cinemachine.Tests.Editor` |
| Factory Actor lifetime | `CycloneGames.GameplayFramework.Integrations.Factory.Tests.Editor` |
| AssetManagement resolver | `CycloneGames.GameplayFramework.Integrations.AssetManagement.Tests.Editor` |
| GameplayAbilities bridge | `CycloneGames.GameplayFramework.Integrations.GameplayAbilities.Tests.Editor` |
| GameplayTags bridge | `CycloneGames.GameplayFramework.Integrations.GameplayTags.Tests.Editor` |
| Networking protocol and rule layer | `CycloneGames.GameplayFramework.Networking.Core.Tests.Editor` |
| Networking Unity adapters | `CycloneGames.GameplayFramework.Networking.Runtime.Tests.Editor` |

For a UPM consumer, validate the GameplayFramework package once with optional packages absent and once with each selected integration dependency present. Missing optional dependencies must not prevent Core, Runtime, or Editor assemblies from compiling.

Batchmode example:

Before running the command, create `<repo-root>/UnityStarter/TestResults`, or replace both output paths with an existing writable directory.

~~~powershell
<unity-editor> -batchmode -nographics -projectPath "<repo-root>/UnityStarter" -runTests -testPlatform EditMode -assemblyNames "CycloneGames.GameplayFramework.Core.Tests.Editor;CycloneGames.GameplayFramework.Tests.Editor" -testResults "<repo-root>/UnityStarter/TestResults/GameplayFramework.EditMode.xml" -logFile "<repo-root>/UnityStarter/TestResults/GameplayFramework.EditMode.log"
~~~

## PlayMode Tests

The PlayMode assembly verifies that an auto-start Host creates a Playing World; discovers Actors only from the Host's own Scene; creates separate early and late drivers; brackets ordinary MonoBehaviour Update/LateUpdate callbacks with the configured framework phases; forwards Update, FixedUpdate, and LateUpdate Actor Tick phases; stops forwarding while the Host is disabled; releases an externally destroyed World-owned Actor exactly once; and disposes the World with the Host GameObject.

~~~text
Window > General > Test Runner > PlayMode
Assembly: CycloneGames.GameplayFramework.Tests.PlayMode
~~~

## Editor Manual Smoke Test

1. Reimport or reload the project and confirm that Runtime, Editor, sample, and test assemblies compile.
2. Open the PureUnity sample scene and confirm its Camera and Light GameObjects contain no optional package components.
3. Confirm GameplayWorldHost references UnitySampleWorldSettings and an independent-root GameplayWorldTerminalCleanupOwner with available capacity.
4. While still in Edit Mode, add `UnitySampleRotatingActor` to a scene GameObject and save the scene.
5. Enter Play Mode.
6. Verify the World is Playing and the local Controller owns a PlayerState and Pawn.
7. Verify the local CameraManager owns its configured `UnityCameraOutput`, applies pose/FOV to the target Camera, and releases the output on stop.
8. Confirm that the sample Actor rotates only while the World is Playing.
9. Open World Debugger and inspect the World, configured Actor admission limit, allocated capacity, peak/rejection counters, per-phase Tick counts, and paged Actor registrations.
10. Click `Disable Runtime Tick` in the sample Actor Inspector. Confirm rotation stops, the Tick Enabled diagnostic changes, and the Actor remains registered; then click `Enable Runtime Tick` to resume.
11. Run Project Validation and confirm the sample reports no configuration errors.
12. Open Camera Debug Window and observe pose/blend data.
13. Exit Play Mode and confirm no participant, Tick, camera-mode, or terminal-cleanup registration state remains.

When Cinemachine is part of the product, repeat the camera check with `CinemachineCameraOutput`: assign the Camera and Brain explicitly, or enable **Allow Scene Discovery** in a Scene containing exactly one of each. Confirm manual update is active only while owned and that brain update mode plus Follow/LookAt targets are restored after stop.

## Player and Platform Validation

For each release target:

1. Add the project Runtime composition root and required scenes to Build Settings.
2. Perform a clean Player build.
3. Cover startup, cancellation, login failure, logout, travel, and application shutdown.
4. Test both direct and external WorldSettings references.
5. Profile camera, Actor, and roster hot paths on target hardware.
6. Validate IL2CPP/AOT serializer behavior and managed stripping.
7. Run Server targets without LocalPlayers and inspect dependencies, logging, and shutdown.
8. Build with the selected Cinemachine, Factory, AssetManagement, GameplayAbilities, GameplayTags, Networking, and Navigathena integrations both present and absent according to the supported product matrix.

EditMode tests and source inspection do not prove Player, IL2CPP, headless, or target-platform validation.

## Troubleshooting

| Symptom | Check |
| --- | --- |
| “A world is already active” | Call and await `StopWorldAsync` before `StartWorldAsync` |
| WorldNetMode is rejected | Pass one of `Standalone`, `Client`, `ListenServer`, or `DedicatedServer`; undefined enum values are invalid input |
| Host reports a missing, shared-root, or full terminal-cleanup owner | Assign a `GameplayWorldTerminalCleanupOwner` on an independent persistent root and set enough capacity before startup; do not destroy it until `TryCleanupAll()` returns true |
| Stop/Dispose throws `WorldShutdownIncompleteException` | Keep the World, GameInstance, and terminal-cleanup owner alive; inspect pending-stage properties, repair the failing callback or lifetime adapter, and retry on the same owner thread |
| Owner-thread exception | Marshal to the captured Actor lifecycle thread or the composition owner thread before Actor mutation, first `GetCameraContext` access, retained CameraManager use, `World.Definition` or retained `IWorldDefinition` property access, live GameInstance/World/GameState/CameraContext reads, retained-view use, login, spawn, or possession; ownership cannot move to the calling worker |
| WorldSettings validation fails | Configure GameMode, PlayerController, Pawn, and PlayerState |
| External reference has no resolver | Pass a resolver to GameInstance and confirm `Supports` returns true for the selected source |
| A WorldSettings resolver is rejected for ownership registration | Register exactly one owner before the first await or other failure point. Put multiple backend handles in one pre-created composite `IDisposable`, and never return or dispose the registered owner from the resolver |
| External load fails after cancellation | Propagate cancellation from the resolver and let WorldSettings marshal to the owner thread and roll back its registered owner. GameInstance adopts any failed quarantine once; retry its disposal directly or through the registered terminal-cleanup owner |
| Client World has no GameMode | Client mode is non-authoritative; populate client-visible state through a network adapter |
| Dedicated server has no local Controller | Use remote `LoginAsync`; automatic local login is disabled |
| Login returns InvalidRequest | Check ID and name/address/options bounds, `IsLocal`, and the exact LocalPlayer slot from GameInstance |
| Login returns Rejected | Check PlayerId uniqueness, product admission policy, and the authoritative log for a `PreLogin` or `ApproveLogin` exception; external exception details are intentionally bounded |
| `NetworkGameSessionAdapter.HasRegistrationRollbackFault` is true | Correct the custom session rollback path, then call `TryRecoverRegistrationRollback()` on the owner thread before accepting another registration |
| Login returns AtCapacity | Check GameSession player/spectator capacity and counts |
| Login returns SpawnFailed | Check prefab references, Actor-lifetime results, World state, and custom initialization callbacks |
| Player spawn point is unstable | Override `ChoosePlayerStart` or pass an exact portal name |
| Possession fails | Register and initialize the Controller, use the same World, and avoid reentrant callbacks |
| Movement input has no effect | The movement adapter must consume and apply the pending vector |
| Pawn initialization reports invalid configuration | Assign a PawnConfig with finite base eye height and finite look angles in `[0, 180]`; `SetPawnConfig` does not accept null |
| TakeDamage rejects the event | Construct DamageEvent with its typed factory and pass a value whose event-specific geometry validates |
| Actor Tick does not run | Confirm the phase is not None, Runtime Tick is enabled, the component is active/enabled, BeginPlay completed, registration is not deferred, and World is Playing |
| Actor Tick reports re-entry | Do not call GameInstance.Tick or World.Tick from an Actor Tick callback; defer work to the next owned loop phase |
| Actors never Tick with direct GameInstance composition | Forward each required phase exactly once from the composition root; GameplayWorldHost supplies this automatically |
| Movement or Ability uses another update model | Retain the module's own MonoBehaviour or explicit simulation clock; Actor Tick is opt-in and does not replace package-owned scheduling |
| Scene Actor begins play outside the World barrier | Start the composition root before ordinary Actor Start callbacks |
| Direct GameInstance does not discover Scene Actors | Supply an explicit `IWorldActorSource`, such as `SceneWorldActorSource`; a null source intentionally performs no scan |
| Host discovers Actors from the wrong Scene | Leave the Host unconfigured to use its own Scene, or pass a `SceneWorldActorSource` for the exact loaded Scene through composition |
| Ended Actor cannot join another World | A non-owned scene/external Actor must be unbound before registration with a replacement World; World-owned Actors cannot re-enter |
| GameState transition is illegal | Follow the valid transition table or handle `TrySetMatchState` failure |
| Match-state snapshot restore fails | Confirm the snapshot is valid, the current `IMatchClock` has the same epoch, and its timestamp has not moved behind `CapturedTimestamp` |
| No CameraManager | Configure the optional prefab and use a local PlayerController |
| CameraManager has no output | Assign a `CameraOutputBehaviour`, call `SetCameraOutput`, or intentionally run pose evaluation without presentation output |
| Camera evaluation reports an invalid pose | Inspect custom CalcCamera, CameraMode, post-processor, or blend-curve code; CameraManager keeps the last-known-good pose instead of publishing invalid data |
| Camera output ownership error | Ensure the discovered snapshot contains live, distinct resources and is leased by only one CameraManager; activation must use that same snapshot, and Cinemachine leases both its Brain and CinemachineCamera |
| `HasOutputLeaseFault` is true | Stop the affected World and inspect the output deactivation path and custom arbiter; the lease remains held and binding stays fail-closed until successful cleanup or World unbind/reset |
| Parallel Worlds both acquire one persistent camera resource | Construct one `CameraOutputLeaseArbiter` on their common owner thread and inject that same instance into every participating GameInstance or Host composition |
| Camera lease arbiter reports an owner-thread error | Create and mutate the shared arbiter on the same owner thread used by every participating World |
| Cinemachine integration does not compile | Confirm `com.unity.cinemachine` in `[3.0.0,4.0.0)` is resolved and reference the gated integration assembly from a matching integration asmdef |
| Cinemachine output cannot resolve resources | Assign Camera and Brain explicitly, or opt into Scene discovery and keep exactly one CinemachineCamera and one CinemachineBrain in the output Scene |
| Host dependency must come from DI | Build `GameplayWorldComposition`, call `Configure` before startup, and do not subclass the sealed Host |
| Actor admission returns false | Inspect configured `WorldRuntimeLimits.MaximumActorCount`, allocated capacity, peak count, and rejected admission count; release or defer work according to product policy |
| Camera-mode push returns false | Check duplicate instance, clearing/evaluation state, CameraContext capacity, and `HasModeLifecycleFault` |
| `HasModeLifecycleFault` is true | Inspect the logged CameraMode callback failure and call `Clear` to retry retained cleanup; mutation and evaluation remain frozen until all retained modes deactivate successfully |
| PlayerController retains its CameraContext after unbind | `Clear()` returned false or threw; inspect the lifecycle log and retry the same context explicitly, while terminal `OnDestroy` also performs another cleanup attempt |
| Camera clear does not execute immediately | A clear requested during evaluation runs after the evaluation scope ends; a faulted mode that fails cleanup remains retained for the next `Clear` attempt |
| Camera action returns false | Check action key, preset, active-action limit, Controller resolution, and mode-stack capacity |
| Animator progress action does not trigger | Check progress key, threshold, transition flag, loop policy, and the 8-pair tracking capacity |
| Snapshot restore fails | Validate non-negative ID, player-name length, and registered identity/spectator locks; validate persistence or protocol envelopes before calling Runtime |
| Core type is not visible to product code | Add `CycloneGames.GameplayFramework.Core` directly to the consumer asmdef |
| Pure rules assembly unexpectedly depends on UnityEngine | Remove GameplayFramework Runtime and Unity adapter references; reference Core directly |
| Networking protocol compiles but Actor adapters are missing | Add `CycloneGames.GameplayFramework.Networking.Runtime` to the Unity replication asmdef |
| Travel reports no handler | Compose `ISceneTransitionHandler` into GameInstance |
| Sample script is missing from a Player build | Confirm the sample asmdef includes the target platform and resolve every compilation error before building |
