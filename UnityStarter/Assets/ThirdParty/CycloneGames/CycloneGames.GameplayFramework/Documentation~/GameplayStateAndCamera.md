# GameplayFramework gameplay state and camera

[English README](../README.md) | [简体中文](GameplayStateAndCamera.SCH.md)

## GameMode Login and Roster

## Authority and Lifecycle

GameMode exists only in authoritative Worlds. Its states are:

~~~text
Uninitialized -> Initialized -> Starting -> Running -> Stopping -> Stopped
~~~

Initialization composes the supplied `IGameSession` or creates a bounded `GameSession`. `GameModeConfig` currently applies default spectator rules. A game-specific configuration asset can inherit it and override `ApplyTo`.

## Login Request Boundary

Core `PlayerLoginRequest` enforces these limits before a Runtime login transaction begins:

| Field | Limit |
| --- | --- |
| PlayerId | Must not be negative |
| PlayerName | At most 64 characters |
| RemoteAddress | At most 256 characters |
| Options | At most 1024 characters |
| IsLocal | Must match a trusted LocalPlayer slot; a local request cannot contain RemoteAddress |

Remote input must be authenticated, rate-limited, normalized, and validated before constructing a request. Calls that modify World or GameSession must run on the owner thread.

GameMode requires `request.IsLocal` to match whether the `localPlayer` argument was supplied. A supplied LocalPlayer must be the exact slot actually owned by `World.GameInstance`. Network and remote callers pass null and set `IsLocal` to false; an input flag cannot establish trusted local identity.

The base `CreateLocalPlayerLoginRequest` maps LocalPlayer index 0 to player ID 1 and the name `LocalPlayer1`, sets `IsLocal` to true, and increments subsequent slots in sequence. Override this method when local identity comes from a platform-user service.

Base request validation allows a null PlayerName. GameSession enforces PlayerId uniqueness within one session. Account authenticity, cross-session identity, and reconnect/rejoin ID allocation remain product admission responsibilities. `PlayerLoginResult.Error` is diagnostic text; sanitize and map it before including it in a network response.

## Transaction Flow

~~~mermaid
flowchart TD
    R["PlayerLoginRequest"] --> V["Validate mode, authority, cancellation, bounds, and trusted local slot"]
    V --> P["PreLogin / IGameSession.ApproveLogin"]
    P --> D["Deferred-spawn Controller and PlayerState"]
    D --> O["Optional local CameraManager or SpectatorPawn"]
    O --> I["Initialize PlayerController"]
    I --> SR["Register roster entry"]
    SR --> WC["Commit PlayerController to World and LocalPlayer"]
    WC --> SP["Possess spectator or spawn and possess default Pawn"]
    SP --> GS["Add PlayerState to GameState"]
    GS --> F["Finish deferred Actors"]
    F --> PL["PostLogin"]
    V -. failure .-> RB["Return status"]
    P -. rejection .-> RB
    D -. failure .-> RO["Roll back possession, roster, World associations, and spawned Actors"]
    O -. failure .-> RO
    I -. failure .-> RO
    SR -. failure .-> RO
    WC -. failure .-> RO
    SP -. failure .-> RO
    GS -. failure .-> RO
    F -. failure .-> RO
    PL -. failure .-> RO
~~~

`PlayerLoginResult.Status` uses Core `PlayerLoginStatus` and reports:

- `Success`;
- `InvalidRequest`;
- `NotAuthoritative`;
- `WorldNotAcceptingPlayers`;
- `Rejected`;
- `AtCapacity`;
- `SpawnFailed`;
- `Cancelled`.

`PostLogin` runs after relationships are committed and every deferred Actor has finished spawning. If PostLogin throws, the login transaction rolls back.

An exception from `PreLogin` or `IGameSession.ApproveLogin` is logged with its full exception inside the authoritative process. The external result is `Rejected` with the bounded message `Player login policy evaluation failed.` and never contains `Exception.Message`. After admission completes, an unexpected participant-staging or extension failure is logged internally and returns `SpawnFailed` with the bounded message `Player login failed while preparing participant state.` Product network adapters still map all result text to their own protocol-safe error catalog.

## GameSession

`GameSession` is the sealed Runtime facade over one Core `ParticipantRoster`. The roster indexes non-negative PlayerId values, rejects duplicate identities, enforces player and spectator capacities, and updates category counts atomically. The facade keeps the admitted `PlayerController`/`PlayerState` binding in its Runtime dictionary so World cleanup and possession remain direct. Product-specific session behavior is composed through `IGameSession`, including DI-provided implementations; GameSession transactions are not subclass extension points.

Registration gives one GameSession an exclusive identity lock on the PlayerState until `UnregisterPlayer`; the same PlayerState cannot be registered with another session concurrently. Change a registered participant's spectator category through `TrySetSpectatorStatus`. On the owner thread, that method first commits the Core roster change, then updates PlayerState and the Runtime binding as one facade operation. Registration rejected for identity or capacity returns before modifying PlayerState. Direct changes to PlayerId or spectator status that would break consistency with a registered entry are rejected.

Capacities are constructor arguments. Each capacity and their sum are limited by `ParticipantRoster.MaximumSupportedParticipants`. The default implementation has a single-thread owner.

The default GameSession receives serialized `maxPlayers` and `maxSpectators` values from the GameMode prefab. When a product owns admission state elsewhere, pass a custom `IGameSession` through `GameInstance.StartWorldAsync`.

Implement `IGameSession` to provide product admission and roster callbacks:

- `ApproveLogin`;
- `TryRegisterPlayer`;
- `ContainsPlayer`;
- `UnregisterPlayer`;
- `TrySetSpectatorStatus`;
- `HandleMatchHasStarted`;
- `HandleMatchHasEnded`.

Session match notifications are paired. `HandleMatchHasStarted` commits only after the World enters Playing and all initial BeginPlay callbacks complete. A startup rollback before that point does not publish `HandleMatchHasEnded`; after one successful start notification, shutdown publishes one end notification.

## Spawn, Restart, Logout, and Travel

GameMode first selects a PlayerStart by exact portal/GameObject name and then calls `ChoosePlayerStart`. The base implementation selects the first cached start. Actor-source and registry order are not stable selection policies, so override `ChoosePlayerStart` when spawn selection must be deterministic.

`RestartPlayer` reuses an existing Pawn or deferred-spawns the default Pawn, then teleports it, publishes initial rotation, performs possession, and finishes the spawn.

The base teleport path handles CharacterController and Rigidbody components. It clears velocity and angular velocity on non-kinematic Rigidbodies. Override `TeleportPawn` when a product movement backend requires a different transaction.

`Logout` is a public, non-virtual atomic entry point. It unpossesses, unregisters the roster entry, removes PlayerState from GameState, clears World and LocalPlayer associations, and destroys World-owned participant Actors. Extend logout behavior through the protected virtual `HandleLogout`. Exceptions from unpossession, roster/GameState removal, the hook, or Actor destruction are isolated and logged so subsequent cleanup continues.

## Controller, Pawn, and Possession

## Possession Contract

A Controller must be registered with the World and initialized for the same World as the Pawn. `TryPossess` returns an error for invalid input; `Possess` throws when the transaction cannot commit.

Transaction steps:

1. Reject reentrant possession.
2. Validate Controller and Pawn World membership.
3. Detach the Controller's current Pawn.
4. Detach the target Pawn's current Controller.
5. Commit Controller, Pawn, and PlayerState associations.
6. Reset control rotation and dispatch Pawn restart.
7. Publish callbacks after all bidirectional relationships are consistent.

Possession is exclusive. It does not set Actor owner or change the World's destruction ownership. Public `Possess`/`TryPossess` and `UnPossess` are non-virtual transaction boundaries. Subclasses extend committed behavior through `OnPossess` and `OnUnPossess` rather than replacing relationship management.

Do not call `Possess` or `UnPossess` from a possession callback; the reentrancy guard rejects that mutation.

Possession callbacks run after state commits. After each callback returns, the transaction verifies the bidirectional Controller, Pawn, and PlayerState relationships again. If a callback destroys or otherwise invalidates the committed Controller or Pawn, the framework performs an emergency detach without callbacks and `TryPossess` returns false. Exceptions still propagate. When committed relationships remain valid, they are preserved, so a throwing callback still requires an explicit compensation policy.

World unbind clears Controller possession, PlayerState, start spot, input-suppression counters, and initialization state. This also applies to non-owned scene Controllers and externally registered Controllers. AIController also stops AI and clears focus. PlayerController clears LocalPlayer, CameraManager, SpectatorPawn, and view-target relationships, then releases its CameraContext only when `CameraContext.Clear()` reports complete cleanup. If that call returns false or throws a non-fatal exception, the failure is logged and the same context reference is retained so explicit `Clear` or terminal `OnDestroy` can retry. Explicitly reinitialize these non-owned objects only after retained camera cleanup has completed.

## Controller Input and View

Controller provides:

- control rotation with Pawn pitch limits;
- start-spot storage;
- stackable move/look suppression counters;
- Pawn and PlayerState access;
- view-point forwarding;
- movement stop, game end, and spawn-failure hooks.

Every `SetIgnoreMoveInput(true)` and `SetIgnoreLookInput(true)` call should have a matching false call. `ResetIgnoreInputFlags` clears both counters.

## Pawn

Pawn provides:

- bounded accumulated movement input;
- `ConsumeMovementInputVector`;
- controller-rotation flags and eye height;
- pitch limits configured through `PawnConfig`;
- restart and initial-rotation hooks;
- player, bot, and local-control queries;
- turn-on and turn-off state.

Pawn inherits optional primary Actor Tick but does not participate by default. A movement adapter should consume movement input and call `ApplyControllerRotation` in the phase owned by that movement implementation. Rigidbody-based adapters usually retain Unity `FixedUpdate`; a deterministic simulator can expose an explicit `Step` instead.

`PawnConfig` is the Pawn's single serialized authoring source for controller-rotation flags, base eye height, and look-angle limits. When assigned, `Pawn.Awake` validates and applies it before gameplay callbacks. `SetPawnConfig` requires a non-null asset, validates it, stores it, and applies it immediately on the owner thread. Base eye height must be finite; both look angles must be finite and within `[0, 180]`. A Pawn with no assigned asset uses its built-in runtime defaults, while an assigned invalid asset fails initialization instead of publishing partially applied values.

`NotifyInitialRotation` finds components on the Pawn that implement `IInitialRotationSettable` and publishes the spawn rotation before possession completes.

## PlayerController and LocalPlayer

`PlayerController.IsLocalController` is true only when a LocalPlayer is assigned. Only a local PlayerController can own a CameraManager. A remote PlayerController can participate, possess a Pawn, and own PlayerState without creating local camera state.

The possessed Pawn, spectator Pawn, manual view target, and LocalPlayer are independent relationships. Automatic view-target order is:

1. possessed Pawn;
2. spectator Pawn;
3. the PlayerController itself.

`SetViewTarget` creates a manual override. `ClearViewTargetOverride` restores policy-driven targeting.

## AIController and PlayerStart

AIController provides focus-Actor/focal-point state and overridable `RunAI`/`StopAI`. It owns a primary Actor Tick in the Update phase: `RunAI` enables Tick and `StopAI` disables it. While running, Tick turns control rotation toward the focus. Product behavior trees, navigation, and perception remain adapter responsibilities.

PlayerStart registration is World-scoped. Its custom Editor supports 3D, side-scroller, and top-down gizmo displays and does not use a Runtime static registry.

## PlayerState and GameState

## PlayerState

PlayerState stores:

- a bounded player name;
- a non-negative player ID;
- spectator status;
- the current Pawn association.

It can survive Pawn replacement within the same World. `CopyProperties` copies identity fields but not the Pawn link.

While registered with GameSession, PlayerId is locked and spectator status is controlled through the session's atomic category-change operation. Setters, property copying, and snapshot restore reject conflicting changes until unregistration completes.

`OnPawnSetEvent` is published after possession commits. Callback observers can read consistent Controller, Pawn, and PlayerState relationships.

## PlayerStateSnapshot

`CaptureSnapshot` creates a Core `PlayerStateSnapshot` containing:

- `PlayerName`;
- `PlayerId`;
- `IsSpectator`.

`TryRestoreSnapshot` validates ID and name bounds before mutating state. The snapshot excludes Pawn, Controller, Transform, Unity object references, and World membership. A save or network adapter owns serialization, envelope metadata, and storage. `PlayerStateSnapshot` is a readonly value type; capturing it does not allocate a snapshot object.

## GameState

GameState contains the participant `PlayerArray` and composes one Core `MatchStateMachine`. It rejects null or duplicate PlayerState entries and validates World membership. The serialized `initialMatchState` field is authoring input for the first state machine; Runtime transitions and restore operations do not write back into that field.

The state machine owns legal transitions, committed `MatchState`, and elapsed in-progress time in one explicit clock domain. `GameplayWorldComposition` and `GameInstance` accept an `IMatchClock`. During Actor registration, World configures every GameState immediately after binding it and before registry commitment or BeginPlay publication; authoritative spawn and client replication therefore observe the same clock-ordering contract. Clock selection is owned by World composition and is not a public GameState mutation. `UnityMatchClock.Scaled` is the default, while `UnityMatchClock.Unscaled` is available when pause and `Time.timeScale` must not stop match time. A server or deterministic simulation can supply another `IMatchClock` without introducing Unity types into Core.

GameState runtime reads and mutations require registration with a World and run on that World's owner thread. This includes `MatchState`, `PlayerArray`, elapsed time, participant counts, transitions, and snapshot capture or restore. Elapsed-time access therefore cannot establish a clock or thread owner lazily; both are fixed before registry commitment.

Every clock reading is a `MatchTimestamp` containing a non-empty `Guid` epoch and finite, non-negative `double` seconds. The epoch prevents scaled, unscaled, restarted, or otherwise unrelated time domains from being combined. The state machine also rejects timestamps that move backwards and confines mutable access to its constructing or restoring thread.

Valid match transitions are:

| Current state | Allowed next state |
| --- | --- |
| EnteringMap | WaitingToStart, LeavingMap, Aborted |
| WaitingToStart | InProgress, LeavingMap, Aborted |
| InProgress | WaitingPostMatch, LeavingMap, Aborted |
| WaitingPostMatch | WaitingToStart, LeavingMap, Aborted |
| LeavingMap | None |
| Aborted | None |

Elapsed time advances only during InProgress. A transition from WaitingPostMatch to WaitingToStart resets the accumulated time. Core transition rules can be tested without a GameObject or Unity clock.

GameMode owns transition policy. Use `TrySetMatchState` when a recoverable result is required; use `SetMatchState` when an illegal transition is a programming error.

`OnMatchStateChanged` observes a transition only after the state machine or restored snapshot has committed. A non-OOM callback failure is logged and isolated. A direct OOM propagates after the committed state remains visible; the re-entry guard is cleared in `finally`, so a later transition or restore can proceed.

`GameState.ElapsedTimeSeconds` exposes the accumulated value as `double`. `CaptureMatchStateSnapshot` returns a readonly Core value with `State`, `ElapsedSeconds`, `CapturedTimestamp`, and `ClockEpoch`. `TryRestoreMatchStateSnapshot` restores only when the current clock has the same epoch and has not moved behind the captured timestamp. If the captured state is InProgress, elapsed time includes the same-epoch interval between capture and restore. `RestoreMatchStateSnapshot` throws when restore rejection is a programming error.

`MatchStateSnapshot` is runtime state, not a persistence or wire schema. A save, reconnect, or replication adapter owns its envelope, product format, validation, and clock-epoch continuity. A process-local `UnityMatchClock` epoch changes after a domain reload or process restart, so snapshots intended to cross that boundary require an application-owned clock whose epoch and monotonic timebase remain meaningful there.

`MatchState` is the top-level Core enum used by both `MatchStateMachine` and the Runtime GameState facade:

~~~csharp
if (!gameState.TrySetMatchState(MatchState.InProgress, out string error))
{
    throw new InvalidOperationException(error);
}
~~~

## Camera System

## Evaluation Pipeline

~~~mermaid
flowchart LR
    VT["Resolved view target"] --> BP["Actor.CalcCamera base pose"]
    BP --> BM["Base CameraMode"]
    BM --> SM["Stacked CameraModes<br/>oldest to newest"]
    SM --> PP["Post-processors<br/>registration order"]
    PP --> FO["Explicit FOV override"]
    FO --> BL["CameraBlendState"]
    BL --> OUT["CameraManager output"]
    OUT --> IO["ICameraOutput.ApplyPose"]
    IO --> UC["UnityCameraOutput"]
    IO -. optional .-> CM["CinemachineCameraOutput"]
~~~

## CameraContext

Each PlayerController creates a CameraContext on demand. The context owns:

- view-target policy;
- resolved and manual view targets;
- one base CameraMode;
- a fixed-capacity stacked-mode array.

The default mode capacity is 8 and can be changed by overriding `PlayerController.GetCameraModeStackCapacity`. A requested non-positive capacity becomes 1.

CameraContext captures its construction thread as its owner. `Owner` and `MaxCameraModes` are immutable construction values. Every other live-state getter, view-target or mode mutation, `Clear`, and evaluation-scope transition checks that owner on each access, so retaining a context does not authorize worker-thread reads. The successful fast path is one managed-thread ID integer comparison with no lock or managed allocation; a mismatch fails immediately with `InvalidOperationException`.

`TryPushCameraMode` rejects null, duplicate instances, clearing state, and capacity overflow. `TryPushOrReplaceOldest` provides an explicit full-stack policy. During CameraManager evaluation, base-mode replacement and stack push, replace, or remove are rejected so the iterated stack remains stable. A `Clear` requested during evaluation is deferred until the evaluation scope ends; it then deactivates stacked modes in reverse order before deactivating the base mode.

Mode changes are transactional. An activation failure is compensated by deactivating the attempted mode and restoring the previous activation state when applicable. If a deactivation fails, or activation compensation cannot prove the attempted mode inactive or restore the previous mode safely, `HasModeLifecycleFault` becomes true. CameraContext retains exactly one context-owned cleanup reference to every affected mode instead of publishing an unowned lifecycle state. Callback exceptions are logged, and boolean stack operations return false when the transaction cannot commit.

An `OutOfMemoryException` from `CameraMode.OnActivate` or `OnDeactivate` first commits the same fault state—setting `HasModeLifecycleFault`, retaining one cleanup handle for each affected mode, including an uncommitted replacement during a full-stack replace, and freezing mutation and evaluation—then propagates. `Clear` can retry the retained cleanup and clears the fault only after every survivor deactivates successfully.

While `HasModeLifecycleFault` is true, base/stack mutation and CameraMode evaluation are frozen, and `GetPrimaryCameraMode` returns null. `Clear()` is the only lifecycle mutation that remains available: it retries every retained mode in reverse stack order followed by the base mode, removes only successfully deactivated entries, and keeps failed entries for another attempt. It returns true only when cleanup is complete and the fault has cleared; a deferred, reentrant, or incomplete cleanup returns false.

## Camera Modes and Blending

Inherit `CameraMode` and implement:

~~~csharp
public override CameraPose Evaluate(
    CameraContext context,
    in CameraPose basePose,
    float deltaTime)
{
    return basePose;
}
~~~

`CameraPose` is a readonly value containing position, normalized rotation, and FOV. Its constructor rejects non-finite positions, non-finite or degenerate rotations, and FOV values outside the open interval `(0, 180)`. `TryCreate` applies the same rules without throwing and returns an invalid default value on failure. `Lerp` requires two valid poses and a finite interpolation value.

CameraManager treats every external evaluation boundary as untrusted: `Actor.CalcCamera`, CameraMode Tick/Evaluate, post-processors, and custom blend curves are contained. An exception or invalid pose is logged, the last-known-good pose is retained, and invalid data is never written to the manager Transform or active output. Before the first valid pose, the manager uses a validated Transform pose and safe FOV, with zero position and identity rotation as the final fallback.

The base mode evaluates first. Stacked modes then evaluate from index 0 through the newest entry. The newest stacked mode is the primary mode used to select transition blend duration.

`CameraBlendState` supports Linear, SmoothStep, EaseOut, EaseIn, and custom evaluation. Built-in curves are selected through `CameraBlendCurveType` and evaluated without allocating curve objects. Extend the blend policy through `ICameraBlendCurve` or `CustomCameraBlendCurve`. Negative blend durations are clamped to zero.

## CameraManager and Output Ownership

During GameMode login, CameraManager is created only for a local PlayerController and only when the World's `IWorldDefinition.CameraManagerClass` is configured.

It:

- evaluates camera state through primary Actor Tick in the LateUpdate phase after initialization;
- resolves an authored `CameraOutputBehaviour` or accepts an explicit `ICameraOutput` through `SetCameraOutput`;
- discovers the backend's complete ownership-resource snapshot through `TryGetResourceSet`;
- asks the World to acquire one atomic lease for that exact snapshot;
- activates the output with the leased snapshot only after every resource has been acquired;
- publishes the final pose and FOV through `ApplyPose`;
- deactivates the output and releases ownership during replacement, Actor teardown, or World shutdown.

`ICameraOutput.TryGetResourceSet(out CameraOutputResourceSet resources, out string error)` is the side-effect-free discovery boundary. It must not change lifecycle state, capture or mutate backend state, or produce another externally visible effect. `CameraOutputResourceSet` is a readonly, allocation-free value snapshot containing between one and `CameraOutputLimits.MaximumResourceCount` (4) distinct live `UnityEngine.Object` resources and their captured instance IDs. Its constructors enforce the resource contract, while `TryCreate` reports invalid input without throwing. `Count`, `GetResource`, `GetResourceId`, and `TryValidate` provide bounded access and detect missing, destroyed, or identity-mismatched resources.

Resource discovery, atomic lease acquisition, activation with the leased snapshot, and commit form one output transaction. `ICameraOutput.TryActivate(CameraManager owner, in CameraOutputResourceSet resources, out string error)` receives the same snapshot already leased by the World; an implementation must not discover, replace, or substitute a resource during activation. The composed `ICameraOutputLeaseArbiter` rejects the complete request when any resource is already leased in its ownership domain and returns one generation-safe `CameraOutputLease` only after the all-or-nothing acquisition succeeds.

`CameraOutputLeaseArbiter` is a composition-owned, owner-thread-affine registry with no static global ownership state. `GameplayWorldComposition` creates and retains one when none is supplied; a directly constructed GameInstance creates its own default and passes the same instance to every World it creates. One GameInstance still accepts only one active World, so this domain remains continuous across replacement Worlds. Parallel Worlds belong to separate GameInstances: if their outputs can reference the same persistent Camera, CinemachineBrain, or other backend resource, inject the same arbiter instance into every participating composition. Independent default arbiters intentionally represent independent resource domains and cannot detect overlap between those Worlds.

Within one arbiter domain, two CameraManagers cannot hold overlapping resource snapshots even when their output components or Worlds differ. Release checks World identity, owner, output identity, lease generation, and complete resource IDs before removing ownership. The arbiter is created and mutated on one owner thread; all sharing GameInstances and Worlds must perform lease operations on that thread. Destroyed Unity resources are treated as unavailable, while managed reference identity remains the ownership token. World shutdown asks the arbiter to release all leases for that World. CameraManager teardown clears its pose, blend, dirty-state, and backend references before reuse. A CameraManager without an output continues evaluating and exposing `CurrentPose`; output is an optional presentation boundary.

If activation cleanup or `Deactivate` throws, CameraManager retains the lease and fails closed because the backend may still own or mutate the leased resources. `CameraOutputBehaviour` retains its owner and faulted lifecycle state and accepts a later `Deactivate` retry; it becomes idle only after that call succeeds. World `TryReleaseAll` processes each unique lease once per cleanup pass. Non-OOM and OOM deactivation failures retain only the affected lease and do not prevent attempts for the remaining unique leases in that pass. Successful deactivation removes the corresponding lease. After all unique leases have been visited, the arbiter rethrows the first direct or nested OOM; `World.CompleteShutdown` preserves it while its remaining required terminal cleanup runs, then propagates it.

A `CameraOutputBehaviour` subclass that overrides `Awake`, `OnEnable`, or `OnDestroy` must call the corresponding base method. The first two establish or validate lifecycle-thread ownership; base `OnDestroy` returns the output to its owning CameraManager or performs the final deactivation path. Its public live-state and mutation APIs enforce that captured lifecycle owner thread.

`CameraManager.HasOutputLeaseFault` becomes true when an arbiter exception or output-deactivation failure leaves ownership untrusted. While that flag is set, the current Runtime binding does not attempt another output bind. World unbind or manager Runtime reset clears the flag. Treat it as an operational fault: stop the affected World, inspect the failing output or custom arbiter, and do not assume the backend resource is free until its ownership domain has been reconciled.

## Core Unity Camera Output

`UnityCameraOutput` is included in the GameplayFramework Runtime assembly. Assign a `UnityEngine.Camera` explicitly or place one on the output hierarchy. The component can apply the final transform, field of view, or both. It requires no camera package and is the output used by the PureUnity sample. That sample's Camera and Light authoring uses built-in Unity and GameplayFramework components; it carries no optional Cinemachine or render-pipeline-specific component.

GameplayFramework Runtime and its public interfaces contain no Cinemachine type. Custom backends implement `ICameraOutput` directly or derive from `CameraOutputBehaviour` for Unity authoring. Discovery, activation, pose application, and deactivation run on the World owner thread. `UnityCameraOutput.TryGetResourceSet` discovers exactly one ownership resource: its explicitly assigned Camera or the Camera resolved from its hierarchy. Discovery does not set `ActiveCamera`; activation assigns that property from the already leased snapshot.

## Optional Cinemachine Output

When `com.unity.cinemachine` in the supported `[3.0.0,4.0.0)` range is installed, the gated assembly `CycloneGames.GameplayFramework.Runtime.Integrations.Cinemachine` provides `CinemachineCameraOutput`. Its asmdef uses `versionDefines`, `defineConstraints`, and `autoReferenced: false`; the GameplayFramework package does not declare Cinemachine as a dependency.

Assign a `CinemachineCamera` and `CinemachineBrain` with `SetVirtualCamera`/`SetBrain` or serialized fields. Scene discovery is disabled by default. The output still checks its own component hierarchy; when **Allow Scene Discovery** is enabled, the cold-path scan inspects only the output GameObject's Scene and succeeds only when that Scene contains exactly one eligible CinemachineCamera and exactly one CinemachineBrain. It never selects a candidate from another loaded Scene. `TryGetResourceSet` returns the Brain and CinemachineCamera as one immutable resource snapshot, so sharing either object conflicts atomically; discovery does not set `ActiveBrain` or `ActiveVirtualCamera`. Activation receives that leased snapshot, captures the brain update mode and camera Follow/LookAt targets, assigns the active properties, selects manual brain updates, and starts applying pose and lens. Deactivation attempts to restore Follow, LookAt, and `CinemachineBrain.UpdateMethod` independently, so one failure does not skip the other restore operations. Completed items are no longer pending; a faulted lifecycle retains the owner, active properties, and only the unfinished restore items for a later `Deactivate` retry. Lifecycle state is released only after all three restorations complete.

## View Target and Post-processors

`DefaultGameplayViewTargetPolicy` resolves manual override, suggested target, possessed Pawn, spectator Pawn, and PlayerController in that order.

CameraManager supports at most 16 registered `ICameraPostProcessor` instances. They run in registration order after every CameraMode. Owners should unregister processors when they end.

`PerlinNoiseShakePostProcessor` is a Runtime object with trauma, amplitude, frequency, decay, and exponent controls.

## Camera Actions

`CameraActionBinding` is a sealed authoring component. Compose it with gameplay components or the bridges below, and map string action keys to `CameraActionPreset`:

1. Check inline entries first.
2. Use `CameraActionMap` as the fallback.
3. For duplicate keys in the map, use the last entry.

Trigger policies are:

- `ReplaceSameKey`;
- `IgnoreIfRunning`;
- `Stack`.

The binding has configurable active-action and pooled-mode limits, both defaulting to 8 and hard-limited to 64. Inline entries, shared `CameraActionMap` entries, and Timeline signal mappings are each hard-limited to 256. `Awake` validates every budget before allocating lookup or pool storage. At the active limit or CameraContext capacity, `PlayAction`/`PlayPreset` returns false. When the pool has no available mode, the binding creates a `PresetCameraMode`; returned modes are retained only up to the configured pool limit.

Every committed `ActiveAction` captures the exact CameraContext that accepted its `PresetCameraMode`. Stop, automatic completion, disable, and destruction cleanup use that stored context instead of resolving the current PlayerController, so a destroyed Unity owner that compares as fake-null does not orphan the mode. A removal requested during CameraContext evaluation can be accepted and deferred; the binding keeps the ActiveAction and checks the captured context again in `LateUpdate`. The mode returns to the pool only after that context no longer contains it. If lifecycle cleanup retains the mode for `Clear`, CameraActionBinding does not reset or pool that instance.

Available bridges are:

- `AnimatorCameraActionBridge` for Animation Events;
- `CameraActionStateBehaviour` for Animator state enter, progress thresholds, and exit;
- `TimelineCameraActionReceiver` for Playables notifications;
- direct calls from gameplay code.

`CameraActionMap.Warmup()` validates and builds a complete immutable Runtime snapshot before publishing it. Runtime reads use `EntryCount`, `GetEntry`, and `TryGetEntry`; callers never receive the serialized backing list. `CameraActionBinding`, `AnimatorCameraActionBridge`, and `TimelineCameraActionReceiver` are sealed owner-thread components. Their live entry points reject use before lifecycle initialization or from a worker thread, and missing required bindings fail during initialization instead of dropping actions silently.

Each CameraActionStateBehaviour instance tracks at most 8 concurrent Animator/layer pairs. At capacity, enter and exit actions continue to run, but progress triggers for additional pairs pause until a slot is released. `OnStateExit` releases the slot.

Exit mode can perform no operation, stop an action key, or play an action key. Progress triggers when normalized time crosses the configured threshold and can run once per entire state lifetime or once per loop. Enter and progress triggers have independent transition gates.

## Camera Authoring Assets

| Asset/Runtime type | Purpose |
| --- | --- |
| `CameraProfile` | Shared default FOV and fallback blend duration; requires an explicit `ApplyTo` call |
| `CameraActionPreset` | Timed framing, offsets, lens, weight curve, and blend data for an action shot |
| `CameraActionMap` | Shared action-key table with an explicitly warmed, atomically published Runtime snapshot |
| `PresetCameraMode` | Runtime evaluator used by CameraActionBinding |
| `ViewTargetCameraMode` | Pass-through base mode that uses the resolved Actor camera pose |

The Runtime-capable CameraModes sample includes first-person, orbital, third-person follow, and collision post-processor examples.
