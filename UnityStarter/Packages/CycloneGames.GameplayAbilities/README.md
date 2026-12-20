# CycloneGames.GameplayAbilities

English | [简体中文](README.SCH.md)

`CycloneGames.GameplayAbilities` is a Unity gameplay ability system modelled on Unreal Engine GAS. It covers
attribute-driven ability activation, tag-based blocking, gameplay effects, prediction, target data and cosmetic
cues. The Core state model has no `UnityEngine` dependency and runs in headless simulations and dedicated-server
builds.

| Item | Value |
| --- | --- |
| Package | `com.cyclone-games.gameplay-abilities` |
| Unity | 2022.3 or newer |
| Core assembly | `CycloneGames.GameplayAbilities.Core` |
| Runtime assembly | `CycloneGames.GameplayAbilities.Runtime` |
| Required packages | DeterministicMath, Hash, GameplayTags, Logging, UniTask |
| Optional integrations | AssetManagement, DataTable, Networking, VContainer |

Detailed ownership, pooling, prediction, allocation and threading contracts are documented in
[Runtime contracts](Documentation~/RuntimeContracts.md).

## Features

| Area | Included |
| --- | --- |
| Abilities | Reusable definitions, per-actor or per-execution instances, activation checks, cancellation, input edges and automatic triggers |
| Attributes | Explicit registration, level scaling, clamping, post-processing and source or target capture |
| Effects | Instant, duration, infinite and periodic effects, modifiers, executions, stacking, overflow and removal tags |
| Tags | Ability requirements, blocking, cancellation, immunity, granted state, cooldowns and cue identity |
| Prediction | Local prediction windows, commit, rollback, prediction keys and bounded reconciliation buffers |
| Tasks and targeting | Delays, repeats, tag and event waits, target actors and one-shot `TargetData` leases |
| Presentation | GameplayCue events, cancellable asynchronous loading and bounded GameObject pooling |
| Runtime safety | Owner-thread checks, hard capacity limits, one-shot runtime leases and allocation diagnostics |

## Installation

Install `com.cyclone-games.gameplay-abilities` through Unity Package Manager. Package Manager resolves the required
CycloneGames packages. Optional integrations compile only when their matching package is installed and an application
assembly references the integration assembly explicitly.

The package includes a playable sample under `Samples/`. See [Samples](Samples/README.md) for the scene, controls and
recommended script walkthrough.

## Quick start

The example below creates a health attribute set, a reusable healing effect, one ability and a single
`AbilitySystemComponent`.

### 1. Create the runtime context

Create one context for a simulated world and pass it to every interacting ASC:

```csharp
using CycloneGames.GameplayAbilities.Runtime;

var context = new GASRuntimeContext(
    authorityMode: GASRuntimeAuthorityMode.Authority,
    threadPolicy: GASRuntimeThreadPolicy.Throw);

var asc = new AbilitySystemComponent(context);
asc.InitAbilityActorInfo(owner: playerModel, avatar: playerGameObject);
```

The parameterless `AbilitySystemComponent()` constructor remains valid for isolated actors, offline play and tests.
Actors that exchange effects should share one explicit context.

### 2. Define an attribute set

Attribute registration is explicit and does not scan properties with reflection:

```csharp
using CycloneGames.GameplayAbilities.Core;
using CycloneGames.GameplayAbilities.Runtime;

public sealed class CombatAttributes : AttributeSet
{
    public GameplayAttribute Health { get; } =
        new GameplayAttribute("Attribute.Vital.Health");

    public GameplayAttribute MaxHealth { get; } =
        new GameplayAttribute("Attribute.Vital.MaxHealth");

    protected override void RegisterAttributes()
    {
        RegisterAttribute(Health);
        RegisterAttribute(MaxHealth);
    }

    public override void PreAttributeChange(
        GameplayAttribute attribute,
        ref GASFixedValue newValue)
    {
        if (attribute == Health)
        {
            newValue = GASFixedValue.Clamp(
                newValue,
                GASFixedValue.Zero,
                MaxHealth.CurrentFixedValue);
        }
    }
}

var attributes = new CombatAttributes();
asc.AddAttributeSet(attributes);
attributes.MaxHealth.SetBaseValue(100f);
attributes.MaxHealth.SetCurrentValue(100f);
attributes.Health.SetBaseValue(50f);
attributes.Health.SetCurrentValue(50f);
```

Every attribute name must be non-empty and unique inside its set. Add the set before an effect or ability resolves its
attributes.

### 3. Define an effect

`GameplayEffect` is an immutable reusable definition:

```csharp
using System.Collections.Generic;

var healEffect = new GameplayEffect(
    name: "GE_Heal",
    durationPolicy: EDurationPolicy.Instant,
    modifiers: new List<ModifierInfo>
    {
        new ModifierInfo(
            "Attribute.Vital.Health",
            EAttributeModifierOperation.Add,
            new ScalableFloat(baseValue: 25f, scalingFactorPerLevel: 5f))
    });
```

| Duration policy | Behavior |
| --- | --- |
| `Instant` | Executes immediately and is consumed |
| `HasDuration` | Remains active for a positive duration |
| `Infinite` | Remains active until explicitly removed |

An instant effect cannot be periodic or grant abilities.

### 4. Implement an ability

Call `CommitAbility` before gameplay work. End every terminal path through `EndAbility` or `CancelAbility`:

```csharp
using CycloneGames.GameplayTags.Core;

public sealed class HealAbility : GameplayAbility
{
    private readonly GameplayEffect healEffect;

    public HealAbility(GameplayEffect healEffect)
    {
        this.healEffect = healEffect;

        Initialize(
            name: "GA_Heal",
            instancingPolicy: EGameplayAbilityInstancingPolicy.InstancedPerExecution,
            executionPolicy: EAbilityExecutionPolicy.LocalOnly,
            cost: null,
            cooldown: null,
            abilityTags: new GameplayTagContainer(),
            activationBlockedTags: new GameplayTagContainer(),
            activationRequiredTags: new GameplayTagContainer(),
            cancelAbilitiesWithTag: new GameplayTagContainer(),
            blockAbilitiesWithTag: new GameplayTagContainer());
    }

    public override void ActivateAbility(
        GameplayAbilityActorInfo actorInfo,
        GameplayAbilitySpec spec,
        GameplayAbilityActivationInfo activationInfo)
    {
        if (!CommitAbility(actorInfo, spec).Succeeded)
        {
            EndAbility();
            return;
        }

        ApplyGameplayEffectToOwner(healEffect, spec.Level);
        EndAbility();
    }

    public override GameplayAbility CreateRuntimeInstance()
    {
        return new HealAbility(healEffect);
    }
}
```

### 5. Grant and activate

```csharp
GameplayAbilitySpec spec = asc.GrantAbility(
    new HealAbility(healEffect),
    level: 1);

bool activationStarted = asc.TryActivateAbility(spec);
```

The ASC owns the granted spec. Call `ClearAbility(spec)` to revoke the grant. Do not retain a spec after it is cleared
or after its ASC is disposed.

### 6. Release

Dispose ASCs before their shared context:

```csharp
asc.Dispose();
context.Dispose();
```

For cue services and custom composition roots, follow the complete release order in
[Runtime contracts](Documentation~/RuntimeContracts.md).

## Core concepts

| Type | Responsibility |
| --- | --- |
| `GASRuntimeContext` | World-level composition root for authority role, services, registries, thread policy and runtime lease accounting |
| `AbilitySystemComponent` | Facade for one gameplay entity: attributes, abilities, effects, tags, prediction and events |
| `AttributeSet` | Explicitly registered numeric attributes and attribute-local processing |
| `GameplayAbility` | Immutable base ability definition plus per-instance execution state |
| `GameplayAbilitySpec` | ASC-local grant: handle, level, activation state, definition, instance and granting effect |
| `GameplayEffect` | Immutable reusable effect definition |
| `GameplayEffectSpec` | Leased per-application effect data |
| `ActiveGameplayEffect` | Target-owned duration or infinite effect |
| `AbilityTask` | Ability-owned asynchronous or multi-frame work |
| `TargetData` | One-shot targeting payload |
| `IGameplayCueManager` | Presentation-only cue boundary |

The ASC is a plain C# object rather than a `MonoBehaviour`. A Unity component can own it and forward lifecycle
events:

```csharp
public sealed class AbilitySystemHost : MonoBehaviour
{
    public AbilitySystemComponent ASC { get; private set; }

    private void Awake()
    {
        ASC = new AbilitySystemComponent();
        ASC.InitAbilityActorInfo(this, gameObject);
    }

    private void Update()
    {
        ASC.Tick(Time.deltaTime, isServer: true);
    }

    private void OnDestroy()
    {
        ASC?.Dispose();
    }
}
```

## Ability workflow

### Instancing

| Policy | Use |
| --- | --- |
| `InstancedPerActor` | One runtime instance for the lifetime of the grant |
| `InstancedPerExecution` | A new runtime instance for every activation |
| `NonInstanced` | Unity-free stateless Core simulation only; Unity Runtime grants reject it |

`Initialize` validates and publishes ability configuration once. It limits names to `256` characters, aggregate tags
to `256` and triggers to `64`. A second initialization throws. Runtime activation state belongs to an instance, not
to the shared definition.

### Activation checks

`TryActivateAbility` checks:

- ASC disposal, spec validity and active state;
- execution policy and local ownership;
- required and blocked ability tags;
- source and target tag requirements;
- blocking and cancellation relationships;
- cooldown tags and cost affordability;
- the optional `CanActivate` override.

`CanActivate` must be deterministic and free of externally visible side effects.

### Commit order

`CommitAbility` performs one preflight and may enter a compensation path:

1. Create cost and cooldown specs.
2. Validate definitions, requirements, cooldown and affordability.
3. Apply the cooldown.
4. Apply the instant cost.
5. Remove the cooldown if cost application is rejected.
6. Publish `OnAbilityCommitted` after success.

Cost definitions must be `Instant`. Cooldown definitions must be `HasDuration` or `Infinite`.

### Input and events

Map project input to granted specs and call `TryActivateAbility`, `InputPressed` or `InputReleased` on the simulation
owner thread. Gameplay events use `GameplayEventData` and tag-keyed callbacks. Event payloads must contain gameplay
intent rather than transport-specific objects.

## GameplayEffect workflow

### Definition, spec and active effect

| Type | Lifetime |
| --- | --- |
| `GameplayEffect` | Reusable immutable definition |
| `GameplayEffectSpec` | One application; caller-owned until submission |
| `ActiveGameplayEffect` | Target-owned state for duration and infinite effects |

Create a spec, configure caller-owned values, then transfer it to the target ASC:

```csharp
GameplayEffectSpec spec =
    GameplayEffectSpec.Create(damageEffect, sourceASC, level: 3);

spec.SetSetByCallerMagnitude(damageTag, 85f);

GameplayEffectApplicationResult result =
    targetASC.ApplyGameplayEffectSpecToSelf(spec);
```

After `ApplyGameplayEffectSpecToSelf`, the spec has been consumed. Do not mutate, discard or submit it again. If a
caller-owned spec is never submitted, call `Discard()` exactly once.

### Duration

A duration can come from:

- the definition's static `Duration`;
- a level-scaled `DurationMagnitude`;
- an attribute captured from source or target;
- a SetByCaller key;
- a caller-owned `GameplayEffectSpec.SetDuration` override.

`SetDuration` requires a positive finite value. `SetDurationRaw` also accepts zero, which expires on the first tick.
An explicit duration override wins over later SetByCaller-driven re-evaluation.

### Magnitudes

| Source | Use |
| --- | --- |
| `ScalableFloat` | Level-based fixed input |
| `AttributeBased` | Source or target capture with snapshot policy |
| `SetByCaller` | Per-application value supplied by the caller |
| `CustomCalculation` | Bounded project calculation |

Modifier operations are `Add`, `Multiply`, `Division` and `Override`. Evaluation channels provide ordered
aggregation for independent modifier lanes.

### Capture timing

| Policy | Source capture | Target capture |
| --- | --- | --- |
| `Snapshot` | Spec creation | Effect application |
| `NotSnapshot` | Every evaluation | Every evaluation |

Live captures settle dirty attributes before reading. This makes a base value written earlier in the same frame
visible before the next tick.

### Stacking

Effects can aggregate by source or target and support limited or unlimited stack counts. Duration refresh can reset,
preserve or extend the remaining time. Overflow effects and denial policies handle applications at the stack limit.

| Magnitude policy | Formula |
| --- | --- |
| `LinearBias` | `(magnitude - 1) * stackCount + 1` |
| `Exponential` | `magnitude ^ stackCount` |

Use `Exponential` only when every stack must compound. The definition validator rejects values that overflow the
Q32.32 range before the configured stack limit.

## GameplayTags

GameplayTags provide a shared vocabulary for activation, blocking, cancellation, immunity, effects, cooldowns,
events, cues and SetByCaller data.

```text
Ability.Attack.Primary
Ability.Movement.Dash
Cooldown.Ability.Dash
State.CrowdControl.Stunned
State.Immune.Fire
Effect.Damage.Fire
GameplayCue.Fire.Impact
Data.Damage
Attribute.Vital.Health
```

`CombinedTags` aggregates loose tags and tags granted by active effects. `CombinedTags` and `ImmunityTags` are
read-only live views. Loose tags are owned by project code, and every `AddLooseGameplayTag` call needs a matching
removal path. Effect-granted tags are removed with the effect.

## AbilityTasks and targeting

AbilityTasks cover delays, repeats, tag waits, attribute waits, gameplay-event waits, effect waits,
confirmation/cancellation and targeting. Create the task from its ability, subscribe, then activate it.

The ability owns cancellation and final release. A terminal callback does not own task teardown. One-shot,
cancellation, targeting and wait tasks close through guarded cleanup even when a project callback throws.

```csharp
AbilityTask_WaitDelay task =
    AbilityTask_WaitDelay.WaitDelay(this, 0.5f);

task.OnFinishDelay += HandleFinished;
task.Activate();
```

`ITargetActor.Configure` is a single-operation request/response boundary. It must invoke exactly one completion or
cancellation callback. `AbilityTask_WaitTargetData` owns the returned `TargetData` lease and releases it immediately
after `OnValidData` returns. Copy durable values inside the callback; do not retain `TargetData`, actor references or
mutable payload state.

See [Runtime contracts](Documentation~/RuntimeContracts.md) for lease ordering, failure paths, target validation and
prediction metadata.

## GameplayCues

GameplayCues are presentation events and must not decide damage, cost, cooldown or authority.

| Event | Meaning |
| --- | --- |
| `OnActive` | A persistent effect became active |
| `WhileActive` | Persistent presentation is active |
| `Executed` | An instant or periodic execution occurred |
| `Removed` | Persistent presentation ended |

`GameplayCueManager` supports static cue addresses, runtime handlers, prediction rollback, asynchronous loading and
bounded GameObject pooling:

```csharp
var cueManager = new GameplayCueManager(poolConfig);
cueManager.Initialize(hostProvidedResourceLocator);

var context = new GASRuntimeContext(cueManager: cueManager);
```

Use `NullGameplayCueManager.Instance` on dedicated servers and headless tests. Dispose every ASC before the context,
then dispose the cue manager.

## Prediction and networking

Execution policies determine where an ability runs:

| Policy | Runtime |
| --- | --- |
| `LocalOnly` | Current runtime only |
| `AuthorityOnly` | Authority context |
| `LocalPredicted` | Optimistic replica work followed by authority execution |

Prediction windows end through `CommitPredictionWindow` or `RollbackPredictionWindow`. Commit preserves accepted
local work and clears prediction bookkeeping. Rollback reverts tracked effects, attributes, tasks, cues and ability
activity.

The authority boundary is explicit:

```csharp
GASAuthorityActivationResult result =
    authorityASC.TryExecuteAuthorityAbility(resolvedLocalSpec);
```

Authentication, target ownership, replay/rate limits, reconnect policy and transport remain product
responsibilities. The optional `CycloneGames.GameplayAbilities.Networking` package supplies bounded wire contracts,
identity maps, state adapters, reconciliation and handshake validation.

## Composition and lifetime

Use one `GASRuntimeContext` for each simulated world or partition. Authority and replica roles are immutable for the
context lifetime.

| State mode | Use |
| --- | --- |
| `RuntimeOnly` | Default; omit the Core mirror when the project does not consume Core state |
| `MirrorRuntime` | Explicitly mirror runtime changes into `GASAbilitySystemState` for diagnostics and checksums |

Choose the state mode during composition and do not change ownership during a session. A reconciled receiver
requires project-specific parity tests before `MirrorRuntime` can be treated as complete Core state.

Dispose in ownership order:

1. Stop input and inbound transport delivery.
2. End abilities and tasks.
3. Release caller-owned target data and specs.
4. Dispose every ASC.
5. Dispose the context.
6. Dispose cue and transport services owned by composition.

`GASRuntimeContext.Dispose()` rejects disposal while ASCs remain registered.

## Performance and memory

Steady-state work is designed around fixed capacity, indexed lookup and reusable storage:

- attribute, handle and stacking lookups use maintained indexes;
- the ASC ticks only live specs through a reusable snapshot;
- ability task iteration compacts removals in place;
- only `GameplayEffectSpec` reuses internal backing storage;
- public runtime objects remain one-shot leases and are never reissued;
- `GASTrace` records successful hot-path events in a bounded ring instead of logging every success.

`GASRuntimeCacheProfile` controls the `GameplayEffectSpec` backing cache:

```csharp
var cacheProfile = new GASRuntimeCacheProfile(
    effectSpecBackingCapacity: 128); // 0..4096; default 64
```

`GASRuntimeLimits` controls gameplay and payload capacities, including active effects, prediction windows, targets,
modifiers and per-tick catch-up work. `MaxPeriodicEffectExecutionsPerTick` and
`MaxAbilityTaskRepeatExecutionsPerTick` default to `8`. Excess elapsed work remains queued as deterministic backlog.

Detailed allocation boundaries, live view guarantees, hard limits and complexity notes are in
[Runtime contracts](Documentation~/RuntimeContracts.md).

## Threading

`GASRuntimeContext` captures its owner managed-thread ID. ASC mutation, stable views, callbacks, capacity reservation
and memory controls use owner-thread confinement rather than broad locks.

| Thread policy | Behavior |
| --- | --- |
| `Throw` | Reject cross-thread access immediately |
| `LogWarning` | Log, then reject before mutation |
| `Disabled` | Skip only the ASC thread-ID check; no synchronization is added |

Unity objects, GameObject targeting, ScriptableObject authoring, cues and pools remain limited to the Unity main
thread. Network and file callbacks must marshal validated data before entering Runtime APIs.

## ScriptableObject authoring

`GameplayAbilitySO`, `GameplayEffectSO`, execution-calculation assets, cue assets and `GASOverlayConfig` are Unity
authoring bridges. Runtime rules remain in C# definitions.

Create an effect through:

```text
Assets > Create > CycloneGames > GameplayAbilities > Definitions > Gameplay Effect
```

The effect Inspector groups duration, modifiers, stacking, tags, granted abilities, cues and advanced policies.
`GameplayEffectSO` creates a reusable runtime definition on the Unity main thread and clears it after validation or
deserialization.

Custom `GameplayAbilitySO` assets implement `CreateGameplayAbility()`, construct the derived ability with immutable
inputs and call `InitializeAbility` once. `CreateRuntimeInstance()` reconstructs only activation-state inputs.

## Editor tools

| Menu | Use |
| --- | --- |
| `Tools/CycloneGames/GameplayAbilities/Debugger` | Inspect one selected ASC |
| `Tools/CycloneGames/GameplayAbilities/Debugger (Multi-Target)` | Compare selected ASCs |
| `Tools/CycloneGames/GameplayAbilities/Trace` | Inspect bounded GAS trace events |
| `Tools/CycloneGames/GameplayAbilities/Overlay/Select Or Create Config` | Select or create overlay configuration |
| `Tools/CycloneGames/GameplayAbilities/Overlay/Toggle In Play Mode` | Toggle diagnostics for selected ASCs |

The debugger uses selection or explicit refresh and does not scan the whole scene. The optional runtime overlay
accepts an explicitly registered, bounded set of ASCs and is not created automatically.

## Optional integrations

| Package | Purpose |
| --- | --- |
| `CycloneGames.GameplayAbilities.Networking` | Stable network protocol, replication, prediction control and reconciliation |
| `CycloneGames.GameplayAbilities.Runtime.Integrations.AssetManagement` | Adapts AssetManagement handles to `IResourceLocator` |
| `CycloneGames.GameplayAbilities.Runtime.Integrations.DataTable` | Attribute initialization, level values, modifier factories and magnitude calculations |
| `CycloneGames.GameplayAbilities.Sample.Integrations.VContainer` | Optional VContainer composition sample |

Runtime and Core do not depend on optional integration packages. Integration asmdefs are conditionally compiled and
must be referenced explicitly by the application composition assembly.

## Platform notes

| Platform | Package behavior | Project verification |
| --- | --- | --- |
| Windows, Linux, macOS | Core is Unity-free; Runtime uses managed Unity APIs and UniTask | Mono/IL2CPP, profiler captures and long-session tests |
| iOS | Explicit registration and IDs avoid runtime code generation | IL2CPP, stripping, memory warnings and suspend/resume |
| Android | Cache and cue retention are composition profiles | Low-memory tiers, lifecycle and thermal behavior |
| WebGL | Owner-thread confinement fits the single-thread runtime | Transport adapter, browser memory and tab suspension |
| Dedicated server | Core runs headless; cues can use the null manager | Headless build, transport, tick scheduling and recovery |
| Future consoles | Unsafe code and runtime code generation are not required by Core or Runtime | SDK, AOT, stripping, certification and memory limits |

## Samples and validation

Start with the playable [Samples](Samples/README.md) scene for Player, Enemy, Fireball, Poison Blade, Purify,
targeting, cue pooling and runtime diagnostics.

The package test assemblies cover:

```text
CycloneGames.GameplayAbilities.Tests.Editor
CycloneGames.GameplayAbilities.Tests.PlayMode
```

The optional integration packages contain their own EditMode and PlayMode assemblies. Platform-specific Player tests
remain a project responsibility.
