# InputSystem sample

English | [简体中文](README.SCH.md) | [Getting started](../../CycloneGames.InputSystem/Documentation~/GettingStarted.md) | [Configuration](../../CycloneGames.InputSystem/Documentation~/Configuration.md) | [Runtime](../../CycloneGames.InputSystem/Documentation~/RuntimeGuide.md)

The sample shows a complete local-input session: load a validated configuration, join local players, push gameplay contexts, observe active devices, and release every owned resource.

## Features and boundaries

The sample covers:

- One player with a locked keyboard/mouse or gamepad scheme.
- Two players on a shared keyboard.
- Lobby joins with or without device locking.
- One player switching among paired keyboard, mouse, and gamepad devices.
- Keyboard/mouse versus gamepad local multiplayer.
- Context binding, long press, device presentation, cancellation, and shutdown.

The sample assembly is opt-in, the scene is not in Build Settings, and the fixture is not copied into `StreamingAssets` automatically.

## Installation

The sample package requirements are described in the [sample package entry](../README.md), and the runtime package and Unity Input System requirements are the same as the [core package entry](../../CycloneGames.InputSystem/README.md). Add the sample package through Package Manager or open it directly from this repository.

The sample uses:

| File | Responsibility |
| --- | --- |
| `SampleScene.unity` | Bootstrap, spawn points, and player prefab |
| `GameInitializer_Sample.cs` | Initialization, join policy, subscriptions, spawned players, and shutdown |
| `SimplePlayerController.cs` | Command receiver and player material owner |
| `Generated/InputActions.cs` | Generated constants for the sample configuration |
| `Fixtures/input_config.txt` | Standard authoring fixture |
| `Fixtures/input_config_mixed.txt` | Mixed keyboard, mouse, and gamepad fixture |

## Quick start

1. Open `Samples/SampleScene.unity`.
2. Select `InputManagerSample`.
3. Confirm `Configuration` and `Mixed Configuration` reference the fixtures.
4. Choose a `Startup Mode`.
5. Enter Play Mode with the devices required by that mode.

The scene keeps configurations as serialized `TextAsset` references. A product may instead use `StreamingAssets`, Addressables, a remote source, or another bounded `IInputConfigurationSource`.

## Core concepts

`GameInitializer_Sample` creates one `InputManager`, loads configuration and user overrides, and keeps the manager alive until scene teardown:

```csharp
var userStore = new FileInputConfigurationStore(
    Application.persistentDataPath);

InputSystemLoadResult result = await InputSystemLoader.LoadAndInitializeAsync(
    new TextAssetInputConfigurationSource(_configuration),
    _configuration.name,
    userStore,
    "user_input_settings.yaml",
    _inputManager,
    false,
    cancellationToken);

if (!result.IsSuccess)
{
    throw new InvalidOperationException(result.Error);
}
```

The cancellation token belongs to the bootstrap GameObject. Destroying the scene cancels pending work.

Startup modes:

| Mode | Result |
| --- | --- |
| `AutoJoinLockedSinglePlayer` | Player `0` with a selected scheme |
| `AutoJoinSharedKeyboard` | Players `0` and `1` on shared devices |
| `LobbyWithDeviceLocking` | Join listening with exclusive device claims |
| `LobbyWithSharedDevices` | Join listening while shared devices remain possible |
| `AutoJoinMixedDevices` | Player `0` with one device per referenced layout and no active scheme |
| `AutoJoinKeyboardMouseVsGamepad` | Keyboard/mouse player and spare-gamepad player |

Each mode uses its own user key and keeps the selected `TextAsset` as the active default.

## First workflow

The manager raises `OnPlayerInputReady` after a player owns an action asset:

```csharp
_inputManager.OnPlayerInputReady += HandlePlayerInputReady;

private void HandlePlayerInputReady(IInputPlayer inputPlayer)
{
    int playerId = inputPlayer.PlayerId;
    // Validate references, instantiate once, then create the context.
}
```

The sample creates a gameplay context per player:

```csharp
var gameplayContext = new InputContext(
        InputActions.ActionMaps.PlayerActions,
        InputActions.Contexts.Gameplay)
    .AddBinding(
        inputPlayer.GetVector2Observable(InputActions.Actions.Gameplay_Move),
        new MoveCommand(controller.OnMove))
    .AddBinding(
        inputPlayer.GetButtonObservable(InputActions.Actions.Gameplay_Confirm),
        new ActionCommand(controller.OnConfirm));

gameplayContext.AddTo(controller.destroyCancellationToken);
inputPlayer.AcquireContextLease(gameplayContext, controller);
```

`MoveCommand`, `ActionCommand`, and the controller methods are product code. The context decides when the bindings are active; the player owns live subscriptions while the context is active.

## Lifecycle and threading

Shutdown follows reverse ownership order:

1. Unsubscribe from `OnPlayerInputReady`.
2. Stop join listening.
3. Destroy spawned player objects, disposing their contexts and subscriptions through cancellation.
4. Dispose the manager.
5. Clear static sample state.

`SubsystemRegistration` resets static sample state when a new Play session begins, including sessions without Domain Reload. Input System and scene mutation stay on the Unity main thread.

The user store writes `user_input_settings_<Mode>.yaml` under `Application.persistentDataPath`. Invalid user content is preserved for diagnostics while the selected fixture remains available.

## Diagnostics and limits

The sample logs the selected startup mode, fixture name, user key, and `InputSystemLoadResult.Status`. A join failure is treated as initialization failure. Products can replace this with bounded retry UI, device selection, or cancellation.

`ActiveDeviceKind` is a presentation hint. `InputPlayer.DeviceActivity` reports richer device identity. A locked scheme masks bindings outside that scheme. A `pairAllMatchingDevices` slot leaves the scheme unset and limits device claims through `maxDevicesPerLayout`.

## Validation

1. Run `CycloneGames.InputSystem.Tests.Editor`.
2. Run the scene with Domain Reload enabled and disabled.
3. Exercise every startup mode with its required devices.
4. Confirm one scene object per player ID.
5. Destroy the bootstrap during loading and confirm that no player or subscription remains.
6. Validate keyboard, mouse, and gamepad paths in the Input Debugger.
7. Compare `AutoJoinLockedSinglePlayer` with `AutoJoinMixedDevices`.
8. Run `AutoJoinKeyboardMouseVsGamepad` and confirm disjoint device sets.

## Documentation

- [Sample package entry](../README.md)
- [Core package entry](../../CycloneGames.InputSystem/README.md)
- [Getting started](../../CycloneGames.InputSystem/Documentation~/GettingStarted.md)
- [Configuration](../../CycloneGames.InputSystem/Documentation~/Configuration.md)
- [Runtime guide](../../CycloneGames.InputSystem/Documentation~/RuntimeGuide.md)
