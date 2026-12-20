# GameplayAbilities Samples

English | [简体中文](README.SCH.md)

Playable sample scene and assets for `CycloneGames.GameplayAbilities`: ability system components, attributes, tags, effects, abilities, cues, target actors, cue pooling, and startup composition.

## Contents

| Content | Path | Purpose |
| --- | --- | --- |
| Scene | `SampleScene.unity` | Scene with Player, Enemy, input, combat log, and sample assets. |
| Prefabs | `Prefabs/Player.prefab`, `Prefabs/Enemy.prefab` | Sample actors with character and ASC components. |
| Materials | `Materials/` | Sample actor material. |
| Ability and effect assets | `ScriptableObjects/` | Sample abilities, effects, cues, executions, DoT, poison, purify, passive, bounty, and level data. |
| Runtime scripts | `Scripts/` | Ability, attribute, target actor, setup, cue pooling, and UI logger samples. |
| Editor scripts | `Editor/` | Sample Inspector support and Play Mode diagnostics controls. |
| Previews | `../Documents~/DemoPreview_1.gif`, `../Documents~/DemoPreview_2.gif` | README previews. |

The scene creates one `GASRuntimeContext` and passes it to each sample `AbilitySystemComponent`. Sample `MonoBehaviour` components host plain C# ASCs. `SampleCombatManager` owns context and ASC disposal, temporary UI log-writer installation, and reverse-order shutdown.

## Quick Start

1. Open `UnityStarter/Packages/CycloneGames.GameplayAbilities.Sample/Samples/SampleScene.unity`.
2. Enter Play Mode.
3. Use the controls below.

| Input | Action |
| --- | --- |
| `1` | Player casts Fireball. |
| `2` | Player casts Purify, removing poison debuffs from valid targets. |
| `E` | Enemy casts Poison Blade. |
| `F` | Toggles runtime diagnostics panels for Player and Enemy. |
| `Space` | Grants debug experience to trigger attribute and level-up hooks. |

The UI log reports ability activation, effect application, damage, debuff removal, and level-up events. `F` shows `Player [ASC]` and `Enemy [ASC]` panels.

## Runtime Diagnostics Overlay

`SampleCombatManager` registers the Player and Enemy ASCs when `F` is pressed or the diagnostics panel is opened. In Play Mode, selecting an actor's `AbilitySystemComponentHolder` shows the **GAS Runtime Overlay** Inspector section. Multi-select both actors to add, update, or remove their ASCs together.

To use a custom overlay configuration, create a `GASOverlayConfig` asset (`Create > CycloneGames > GameplayAbilities > Diagnostics > GAS Overlay Config`), assign it to `GASDebugOverlay.ActiveConfiguration` before initialization, or pass it as the `configuration` argument to `GASDebugOverlay.Initialize`. `MaxPanels` defaults to 8 and is clamped to 1 through 32. The overlay clones the supplied asset. Runtime IMGUI diagnostics run on the Unity main thread.

## Sample Scripts

| Script | Purpose |
| --- | --- |
| `Scripts/AbilitySystemComponentHolder.cs` | Hosts a C# `AbilitySystemComponent` in a `MonoBehaviour`. |
| `Editor/AbilitySystemComponentHolderEditor.cs` | Multi-object Play Mode diagnostics commands. |
| `Scripts/Character.cs` | Actor initialization, attributes, passives, abilities, bounty effect, and ASC ticking. |
| `Scripts/CharacterAttributeSet.cs` | Primary, secondary, and meta attributes, clamping, damage conversion, death, and bounty hooks. |
| `Scripts/GASSampleTags.cs` | Sample tag constants and runtime tag registration. |
| `Scripts/SampleCombatManager.cs` | Scene-owned `GASRuntimeContext`, ASC initialization, UI log writer installation, and shutdown. |
| `Scripts/UILogWriter.cs` | Sample `ILogWriter` decorator that copies bounded messages to the UI. |
| `Scripts/Diagnostics/GameplayAbilitiesSampleLog.cs` | Runtime sample log channel. |
| `Editor/Diagnostics/GameplayAbilitiesSampleEditorLog.cs` | Editor sample log channel. |
| `Scripts/Integrate/Setup/GASManualSetup.cs` | Manual cue manager startup with a host-supplied `IResourceLocator`. |
| `Scripts/Integrate/Setup/ResourcesResourceLocator.cs` | `Resources`-backed sample locator. |
| `Scripts/Integrate/Setup/GASServerSetup.cs` | Server/headless startup with `NullGameplayCueManager`. |
| `Scripts/Integrate/DI/VContainer/GASLifetimeScope.cs` | Optional VContainer composition (requires `jp.hadashikick.vcontainer`). |

### Effect Assets

| Asset | Purpose |
| --- | --- |
| `ScriptableObjects/GE_BaseAttributes_Hero.asset`, `GE_BaseAttributes_Enemy.asset` | Initial attributes for the player and enemy. |
| `ScriptableObjects/Fireball/GE_Fireball_Impact.asset` | Instant damage for Fireball. |
| `ScriptableObjects/DoT/GE_DoT_Burn.asset`, `GE_DoT_Poison.asset` | Periodic damage effects. |
| `ScriptableObjects/GE_Passive_IncreaseDamage_10Percent.asset` | Passive attribute modifier. |

### Ability Scripts

Sample abilities use `InstancedPerActor`; sample runtime assets must not use `NonInstanced`. `CreateRuntimeInstance()` rebuilds each runtime instance from its immutable inputs, and `InitializeAbility(ability)` is called once per instance.

| Script | Purpose |
| --- | --- |
| `Scripts/GA_Fireball_SO.cs` | Cost, cooldown, instant damage, burn, SetByCaller magnitude, and target lookup. |
| `Scripts/GA_PoisonBlade_SO.cs` | Applies a debuff from an ability. |
| `Scripts/GA_Purify_SO.cs` | Removes active effects by tag with target filtering. |
| `Scripts/GA_ArmorStack_SO.cs` | Stack behavior. |
| `Scripts/GA_Berserk_SO.cs`, `Scripts/GA_Execute_SO.cs` | Granted ability examples. |
| `Scripts/GA_ShieldOfLight_SO.cs` | Defensive buff with ongoing requirements. |
| `Scripts/GA_ChainLightning_SO.cs` | Multi-target ability with falloff. |
| `Scripts/GA_Meteor_SO.cs` | Target actor and ground selection. |
| `Scripts/GA_Shockwave_SO.cs` | Area damage with faction tag filters. |

### Targeting Scripts

| Script | Purpose |
| --- | --- |
| `Scripts/AbilityTask_WaitTargetData_SpawnedActor.cs` | Spawns and binds a target actor from an ability task. |
| `Scripts/GameplayAbilityTargetActor_GroundSelect.cs` | Interactive ground targeting. |
| `Scripts/TargetActor/GameplayAbilityTargetActor_SingleLineTrace.cs` | Single line trace targeting. |
| `Scripts/TargetActor/GameplayAbilityTargetActor_SphereOverlap.cs` | Sphere overlap targeting. |
| `Scripts/TargetActor/GameplayAbilityTargetActor_ConeTrace.cs` | Cone trace targeting. |

Bounded EffectSpec backing-cache configuration for either setup helper:

```csharp
var cacheProfile = new GASRuntimeCacheProfile(
    effectSpecBackingCapacity: 32);

GASRuntimeContext clientContext = GASManualSetup.CreateContext(
    new ResourcesResourceLocator(),
    cuePoolConfig,
    out GameplayCueManager cueManager,
    cacheProfile: cacheProfile);

GASRuntimeContext serverContext = GASServerSetup.CreateContext(
    cacheProfile: cacheProfile);
```

## GameplayTag Layout

The sample tags are defined in `Scripts/GASSampleTags.cs` and registered through `[RegisterGameplayTagsFrom]`.

```csharp
"Attribute.Primary.Attack"
"Attribute.Secondary.Health"
"State.Burning"
"Buff.ArmorStack"
"Debuff.Poison"
"Cooldown.Skill.Fireball"
"Ability.Fireball"
"GameplayCue.Fireball.Impact"
"Faction.Player"
"Faction.NPC.Enemy"
```
