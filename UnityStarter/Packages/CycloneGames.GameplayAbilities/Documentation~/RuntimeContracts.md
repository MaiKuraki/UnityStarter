# Runtime contracts

[简体中文](RuntimeContracts.SCH.md)

This reference covers ownership, lifecycle, failure handling, prediction, allocation and threading contracts that
applications must preserve when composing `CycloneGames.GameplayAbilities`.

## 1. Context and ASC ownership

`GASRuntimeContext` is the composition root for one simulated world or partition. It owns:

- the immutable `Authority` or `Replica` role;
- entity IDs and process-local reconciliation IDs;
- definition and attribute registries;
- owner-thread policy;
- runtime lease accounting;
- bounded `GameplayEffectSpec` backing storage;
- injected cue and service references.

`AbilitySystemComponent` is a plain C# facade owned by one entity. Components and services that exchange gameplay
state should share one explicit context. Applying an effect across different contexts is rejected.

The parameterless `AbilitySystemComponent()` constructor owns a private authoritative context. It is intended for an
isolated actor, offline play or a test. A replica must use an explicitly constructed context with
`GASRuntimeAuthorityMode.Replica`.

### State modes

| Mode | Behavior |
| --- | --- |
| `RuntimeOnly` | Default. The Core mirror is omitted when the project does not consume Core state |
| `MirrorRuntime` | Runtime remains authoritative while local ability, attribute, effect and modifier changes are mirrored into `GASAbilitySystemState` |

Choose the mode during composition and do not change state ownership during a session. Current coverage does not prove
that every process-local state-delta apply produces a complete Core mirror. A reconciled receiver requires
project-specific parity tests.

## 2. Logging

Runtime, Editor, Samples, the AssetManagement integration and logging tests use `CycloneGames.Logging.LogChannel` with
the category `CycloneGames.GameplayAbilities`.

| Assembly | Logging facade |
| --- | --- |
| Runtime | `GameplayAbilitiesLog` |
| Editor | `GameplayAbilitiesEditorLog` |
| AssetManagement integration | `GameplayAbilitiesAssetManagementLog` |
| Runtime sample | `GameplayAbilitiesSampleLog` |
| Editor sample | `GameplayAbilitiesSampleEditorLog` |

Each facade exposes `Category`, `Channel` and `Create(ILogWriter)`. Implementation files name ambient static channels
`Log` and explicitly injected instance channels `_log`.

`LogRuntime` starts with `NullLogWriter.Instance`. When no backend is installed, diagnostic calls are safe no-ops and
do not require a scripting define. A product can install any `ILogWriter` at its composition root.

The optional standard backends are separate packages:

| Package | Responsibility |
| --- | --- |
| `com.cyclone-games.logging.pipeline` | `LogPipeline` processing |
| `com.cyclone-games.logging.unity` | Unity bootstrap, settings and Console integration |

GameplayAbilities does not reference either optional backend.

Production assemblies should own an assembly-local channel:

```csharp
private static readonly LogChannel Log = ProductAbilityLog.Channel;

Log.Warning("Ability activation was rejected.");
Log.Error(exception, "Ability activation failed.");
```

## 3. Ability runtime leases

`GameplayAbility.Initialize` publishes configuration once. It validates:

- a non-empty name with at most `256` characters;
- known instancing and execution policies;
- aggregate tag data within `MaxAggregateTagCount = 256`;
- no more than `MaxTriggerCount = 64` triggers;
- no duplicate trigger pair with the same tag and source.

After validation, tag inputs are copied into immutable `GameplayDefinitionTagSet` values and triggers are snapshotted.
A second initialization throws. `GrantAbility` rejects a definition that was never initialized.

### Instancing

| Policy | Runtime behavior |
| --- | --- |
| `InstancedPerActor` | One instance owns state until the grant is cleared |
| `InstancedPerExecution` | One instance is leased for each activation |
| `NonInstanced` | Core-only stateless simulation; rejected by Unity Runtime grants |

`CreateRuntimeInstance()` must return a distinct object of the same runtime type. Runtime copies the sealed base
configuration from the definition. The factory must not capture scene ownership that outlives the ASC.

Every runtime ability instance is a one-shot lease. Release invalidates and discards the object instead of reusing it
for another grant or activation.

Derived abilities with mutable private state should override `ResetRuntimeState()`:

```csharp
protected override void ResetRuntimeState()
{
    chargeSeconds = 0f;
    cachedTargetIds.Clear();
}
```

The base release path clears `Spec`, `AbilitySystemComponent`, `ActorInfo`, activation data and task tracking.
`ResetRuntimeState()` must not release shared definition data. An instanced-per-actor ability must also reset
activation-specific state at the normal end of each activation.

If the reset hook throws, the lease is still invalidated and `ReleaseFailures` records the cleanup failure. Treat that
exception as a lifecycle defect.

## 4. Effect ownership

### Core types

| Type | Ownership |
| --- | --- |
| `GameplayEffect` | Reusable immutable definition |
| `GameplayEffectSpec` | One application; caller-owned before submission |
| `GameplayEffectContext` | Attached to exactly one spec |
| `ActiveGameplayEffect` | Owned by the target ASC |

`GameplayEffectSpec.Create` returns a caller-owned spec. Configure SetByCaller values, dynamic tags, context metadata
and reserved capacity only before submission.

`ApplyGameplayEffectSpecToSelf` transfers ownership immediately. The spec is consumed on every accepted transfer path,
including a rejection result. After submission:

- do not mutate the spec;
- do not call `Discard()`;
- do not submit it again.

If a caller-owned spec is never submitted, call `Discard()` exactly once.

### Definition validation

The `GameplayEffect` constructor validates the complete definition before publication:

- non-empty name;
- known duration and stacking policies;
- finite duration, period and magnitude inputs;
- valid stack limits;
- valid modifier operations, capture policies, calculations and SetByCaller keys;
- non-null requirements and overflow entries;
- compatible granted abilities.

Instant definitions cannot be periodic or grant abilities. Runtime-granted abilities cannot use `NonInstanced`.
Definition collections, modifier records and tag containers are copied into runtime storage.

### Levels

Gameplay levels use the inclusive range `1..65535`, exposed as
`GASRuntimeDataContract.MaxGameplayLevel`. A helper value of `-1` means "inherit the current ability level" and is
resolved before spec creation.

### Context ownership

The base `GameplayEffectContext` carries `Instigator`, `AbilityInstance` and `PredictionKey`. Targeting stays in
`AbilityTask` and `TargetData`.

After a context is attached to a spec, only that spec may update prediction state or release the context. Caller
mutation, reset and disposal throw. A derived context can override `ResetCustomState()` to clear only its own mutable
fields.

Do not share one context between specs. Do not retain a context from a cue callback.

### Application outcomes

| Group | Codes |
| --- | --- |
| Success | `Applied`, `Executed`, `Stacked` |
| Invalid input or context | `InvalidSpec`, `InvalidDefinition`, `RuntimeContextMismatch` |
| State or reentrancy rejection | `StateResyncRequired`, `ReentrantMutationRejected` |
| Rule rejection | `BlockedByImmunity`, `MissingRequiredTags`, `BlockedByForbiddenTags`, `BlockedByCustomRequirement` |
| Capacity or prediction rejection | `ActiveEffectLimitReached`, `PredictionLimitReached`, `PredictionUnsupported`, `GrantedAbilityLimitReached` |
| Execution or commit failure | `ExecutionFailed`, `DurationCommitFailed` |

Use `CanApplyGameplayEffectSpec` for preflight. It cannot prove that project callbacks will not throw. Custom
application requirements called during preflight must be pure because they can run more than once.

### Failure atomicity

Effect application provides failure atomicity for framework-owned ASC state:

- validation and capacity failures occur before mutation;
- instant execution snapshots touched attributes and restores them if execution or an attribute hook throws;
- a failed first insertion of a duration effect removes indexes, Core state, granted abilities, tags and modifier
  links before invalidating the effect lease;
- removal-tag processing and cue dispatch occur only after the corresponding operation commits.

Stacking and overflow apply child operations in order. A child that already committed is not undone if later stacking
work fails. Project callbacks, calculations, observers, logs, network sends and external services remain outside the
transaction boundary.

### Non-reentrant phases

Effect mutation transactions and active-effect iteration are non-reentrant. A nested apply, remove, update,
reconciliation apply, `Tick`, ASC disposal or ability end is rejected through the API's documented result, `false`
return or `InvalidOperationException`.

A reentrant `ApplyGameplayEffectSpecToSelf` consumes a caller-owned spec when ownership transfer succeeds, then returns
`ReentrantMutationRejected`. Queue unrelated work for a later owner-thread phase.

## 5. GameplayEffectSpec views

`DynamicGrantedTags` and `DynamicAssetTags` return `GameplayEffectSpecTagView`. The view validates the originating
lease generation on every access. Mutation also requires caller ownership.

A captured view throws after the spec is consumed or discarded. It does not own or extend the backing storage.

`ModifierMagnitudes`, `ModifierMagnitudeRawValues` and `TargetAttributes` are borrowed `ReadOnlySpan<T>` views. Copy
required values before submitting or discarding the spec.

## 6. AbilityTask and TargetData leases

Every AbilityTask is constructed for one lease. Terminal cleanup compares the captured internal generation before
ending or registering the task. A released task is discarded and never issued for a later operation.

One-shot, cancellation, delay, repeat, tag, attribute, event, effect, ability-wait and target-data tasks record
terminal ownership before invoking project code. `AbilityTask_WaitTargetData` nests target-data release and task
teardown so `EndTask` is attempted even when either step throws.

### TargetData boundary

`ITargetActor.Configure(ability, onTargetDataReady, onCancelled)` is a single-operation request/response boundary. For
each configured operation, the target actor must invoke exactly one completion or cancellation callback exactly once.

Completion transfers one `TargetData` lease to the task. The target actor must not retain, release, reuse or publish
that lease after transfer. Cancellation transfers no lease.

`AbilityTask_WaitTargetData` owns the transferred lease and calls `TargetData.Release()` after `OnValidData` returns.
Copy durable values inside the callback:

```csharp
task.OnValidData = data =>
{
    var actors = (GameplayAbilityTargetData_ActorArray)data;
    for (int i = 0; i < actors.ActorCount; i++)
    {
        stableTargetIds.Add(targetIdResolver(actors.GetActor(i)));
    }
};
```

Every `TargetData` object is one-shot. A stale reference never becomes valid for a later operation. Target arrays are
bounded by `MaxTargetsPerTargetData`.

`TryValidateTargetData` checks the owning ASC, spec and prediction relationship, target count, object lifetime, finite
coordinates and a finite non-negative caller range. Local target data is never serialized.

## 7. GameplayCue and pooling contracts

### Committed observation

`AbilitySystemComponent.OnGameplayCueCommitted` publishes a readonly `GameplayCueCommitted` value after the effect
mutation commits.

Instant cues use reconciliation ID `0`. `OnActive`, `Removed` and periodic `Executed` events use the positive
process-local reconciliation ID of the active effect.

Each observer has an independent exception boundary. A failure is logged and cannot undo the effect or suppress later
observers. The callback is not a transport or global event bus.

### Cue manager

`GameplayCueManager` supports:

- static cue addresses and runtime handlers;
- persistent instance tracking;
- prediction commit and rollback;
- asynchronous loading shared by concurrent callers;
- bounded GameObject pooling.

After every await, the manager revalidates registration, target lifetime, cue state, cancellation and lease ownership.
A late or invalid result is not published.

### Pool bounds

`GameObjectPoolManager.PoolConfig` bounds:

- asset pools;
- total active leases;
- active leases per pool;
- retained instances per pool;
- total retained instances;
- minimum retention and idle expiration.

Different asset keys can prewarm concurrently. Each asset pool allows one in-flight prewarm. A global retained budget
is reserved before the await so concurrent prewarm operations cannot oversubscribe it.

`GetAsync`, `PrewarmPoolAsync` and shared handle loading enter on the Unity main thread. Cancellation cleanup returns to
the main thread without the canceled token before changing pool accounting.

### GameObjectLease

`GameObjectLease` records owner, instance ID, raw instance and generation. Release accepts only the exact outstanding
tuple and rejects foreign-manager, duplicate and stale-generation returns.

`IsValid` reports structural issuance only. Each `Instance` access performs an average `O(1)` manager lookup and
validates:

- Unity main-thread affinity;
- shutdown state;
- owner identity;
- non-zero instance and generation;
- exact active lease tuple;
- Unity object liveness.

The returned `GameObject` is borrowed only while the lease remains outstanding. A separately cached raw reference
cannot be revoked by the lease, so consumers must discard it at the lease boundary.

### Persistent cue occurrences

Persistent occurrences are reference-counted by target and cue tag. The first occurrence creates one tracked instance;
later occurrences share it. The manager releases presentation only after the final occurrence is removed.

Prediction commit marks matching occurrences as committed. Rollback removes only provisional occurrences carrying the
same prediction key.

## 8. Prediction and reconciliation

### Local prediction

Prediction records, keys, rollback snapshots and closure ordering are local runtime mechanisms. They use simulation
frames instead of Unity render-frame identity. Capacity limits are explicit.

Before mutation, predicted effects reject:

- ambiguous stacking;
- overlapping attribute ownership;
- unsupported custom execution;
- exhausted prediction budgets.

Prediction windows end through `CommitPredictionWindow` or `RollbackPredictionWindow`.

### Authority boundary

`TryExecuteAuthorityAbility` requires:

- an authoritative context;
- the exact live spec owned and registered by that ASC;
- `AuthorityOnly` or `LocalPredicted` execution policy.

The boundary rejects active or unavailable abilities, respects mutation and resync guards, returns the authoritative
state version, allocates no operation object and sends no packet.

Authentication, permission, replay and rate checks, connection ownership and owner-thread marshaling remain endpoint
responsibilities.

### Process-local state buffers

`GASAbilitySystemStateDeltaBuffer` and `GASAbilitySystemFullStateBuffer` contain counted arrays, local identities and
runtime references. They are process-local bridge structures and must never be serialized directly.

`PreparePendingStateDeltaNonAlloc` and `CommitPreparedStateDelta` implement prepare, copy-or-encode and commit over the
authority's pending-change tracker:

```csharp
authorityASC.PreparePendingStateDeltaNonAlloc(delta);

bool encoded = EncodeIntoProductOwnedWireBuffer(delta);
if (encoded && !authorityASC.CommitPreparedStateDelta(delta))
{
    // Source state changed; pending changes remain dirty.
}
```

If encoding is rejected or throws, pending changes remain available for a later capture. Application or checksum
failure enters resync-required mode.

Do not mix replicated-state-changing `LocalOnly` mutations into the same reconciled ASC. A checksum conflict requires
an explicit baseline resync.

## 9. Runtime memory

Each `GASRuntimeContext` accounts for seven public runtime object groups:

- `GameplayEffectSpec`;
- `ActiveGameplayEffect`;
- `GameplayEffectContext`;
- `GameplayAbilitySpec`;
- runtime `GameplayAbility`;
- `AbilityTask`;
- `TargetData`.

Every acquisition creates a fresh public object. Release invalidates and discards it permanently. No public type is
reissued after release.

Only `GameplayEffectSpec` has reusable internal storage. Release clears sensitive and mutable fields before a backing
record enters the bounded context cache.

```csharp
var cacheProfile = new GASRuntimeCacheProfile(
    effectSpecBackingCapacity: 128); // 0..4096; default 64

using var context = new GASRuntimeContext(
    cacheProfile: cacheProfile);

GASRuntimeCacheStatistics cache = context.GetCacheStatistics();
context.TrimCaches();
```

| API | Reports |
| --- | --- |
| `GetCacheStatistics()` | `Retained`, `Capacity`, `Hits`, `Misses`, `Discards` |
| `GetMemoryStatistics()` | Seven lease groups and `OutstandingLeases` |
| `GASRuntimeLeaseStatistics` | `Active`, `PeakActive`, `Acquisitions`, `InvalidReleases`, `ReleaseFailures` |

`TrimCaches()` clears inactive backing records without invalidating active specs.

### Stable views

ASC collection and tag queries return stable live views:

| ASC surface | Type |
| --- | --- |
| `AttributeSets`, `ActiveEffects`, `GetActivatableAbilities()` | `GASReadOnlyListView<T>` |
| `DirtyAttributeNames`, `PendingAddedTags`, `PendingRemovedTags` | `GASReadOnlySetView<T>` |
| `DirtyAttributeValueSnapshots` | `GASReadOnlyListView<GameplayAttribute>` |
| `CombinedTags`, `ImmunityTags` | `GASReadOnlyTagView` |

These views expose no mutable backing collection. Count, index, query and enumeration check owner-thread affinity and
disposal. Copy stable IDs or immutable values when a snapshot is required.

### Consumed and borrowed references

| Reference | Owner | Invalidating operation |
| --- | --- | --- |
| `GameplayEffectSpec` | Caller, ASC, then active effect | Discard, submission or effect removal |
| `GameplayEffectContext` | Independent caller, then one owning spec | Dispose before attachment or owning-spec consumption |
| `ActiveGameplayEffect` | Target ASC | Remove, expiry or ASC disposal |
| `GameplayAbilitySpec` | Owning ASC | Clear, grant removal, reconciliation replacement or disposal |
| Runtime `GameplayAbility` | Grant or activation | Ability end, clear or disposal |
| `AbilityTask` | Active ability | End, cancel or disposal |
| `TargetData` | Renter, receiver or waiting task | Release or callback completion |

Consumed references cannot be read, compared as live identity, mutated or stored. Borrowed references cannot outlive
their owner.

### Hard limits

`GASRuntimeLimits` bounds:

- attribute sets and attributes;
- granted abilities and active effects;
- prediction windows and targets per `TargetData`;
- SetByCaller entries and modifiers per effect;
- Core modifiers and predicted attribute snapshots;
- tag changes per delta and per-tick catch-up work.

`MaxPeriodicEffectExecutionsPerTick` and `MaxAbilityTaskRepeatExecutionsPerTick` default to `8`. Excess elapsed work
remains in the timer as deterministic backlog.

### Allocation boundaries

Steady-state operations can avoid managed allocation after capacity is established, provided callbacks, diagnostics,
warnings and project code also avoid allocation. First use, collection growth, subscriptions, warnings, authoring and
external adapters can allocate.

`GASTrace` stores successful hot-path events in a bounded ring. Trace capacity defaults to `4096`; `SetCapacity` accepts
`1..65536`.

## 10. Threading and shutdown

`GASRuntimeContext` captures its owner managed-thread ID.

| Policy | Behavior |
| --- | --- |
| `Throw` | Reject cross-thread access immediately |
| `LogWarning` | Log, then reject before mutation |
| `Disabled` | Skip only the ASC thread-ID check; state is not made thread-safe |

Mutable context, ASC, state-delta application and runtime memory use owner-thread confinement instead of broad locks.
Definition and attribute registries protect only their own maps.

Unity runtime objects, GameObject targeting, ScriptableObject authoring, cue loading, cue handlers and pools have Unity
main-thread affinity. Network and file callbacks must marshal validated data before entering runtime APIs.

ASC disposal fails fast while runtime mutation, state transmission, tick or typed-observer dispatch is active.
Accepted shutdown continues across individual cleanup failures and aggregates them for diagnostics.

Release order:

1. Stop input and inbound transport delivery.
2. Cancel or finish abilities and tasks.
3. Release target data and unsubmitted caller-owned specs.
4. Dispose every ASC.
5. Check memory statistics for unexpected leases.
6. Dispose the context.
7. Dispose cue and transport services owned by composition.

## 11. Platform verification

| Platform | Package behavior | Project verification |
| --- | --- | --- |
| Windows, Linux, macOS | Core is Unity-free; Runtime uses managed Unity APIs and UniTask | Mono/IL2CPP, profiler captures and long sessions |
| iOS | No runtime code generation is required | IL2CPP, stripping, memory warnings and suspend/resume |
| Android | Cache and cue retention are composition profiles | Low-memory tiers, lifecycle and thermal behavior |
| WebGL | Runtime fits a single-thread owner model | Transport, browser memory and tab suspension |
| Dedicated server | Core is headless; cues can use the null manager | Transport, tick scheduling and recovery |
| Future consoles | Core and Runtime avoid unsafe code and native plugins | SDK, AOT, stripping and certification |

## Validation

The main package test assemblies are:

```text
CycloneGames.GameplayAbilities.Tests.Editor
CycloneGames.GameplayAbilities.Tests.PlayMode
```

Optional integration packages provide their own focused test assemblies. Platform Player tests and transport-specific
soak tests remain project responsibilities.
