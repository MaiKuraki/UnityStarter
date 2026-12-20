# CycloneGames.InputSystem

English | [简体中文](README.SCH.md)

CycloneGames.InputSystem adds validated YAML authoring, per-player device ownership, context routing, binding overrides, and optional integrations on top of Unity Input System.

## Features and boundaries

- Strict YAML configuration with schema, identity, budget, and Input System registry validation.
- One `InputUser` and `InputActionAsset` per joined local player.
- Device-locked, shared-device, lobby, and multi-device join modes.
- Priority-based mapping contexts with blocking, capture scopes, and global input blocks.
- R3 action streams, synchronous reads, press buffering, long press, and chords.
- Rebinding operations and bounded per-player or manager profile JSON.
- Optional UGUI, VContainer, recording tools, and Editor authoring.

The package owns input configuration, local player routing, device ownership, overrides, and input diagnostics. It does not own gameplay actions, UI localization, account identity, cloud save policy, or platform SDK integration.

Runtime, Editor, UGUI, VContainer, Tools, and test code use separate assemblies. The opt-in sample assembly lives in the separate [CycloneGames.InputSystem.Sample](../CycloneGames.InputSystem.Sample/README.md) package.

## Installation

| Item | Value |
| --- | --- |
| Package | `com.cyclone-games.inputsystem` |
| Package version | `1.0.0` |
| Unity | `2022.3` or newer within the project's supported range |
| Project Unity version in this repository | `2022.3.62f3` |
| Declared dependencies | `com.unity.inputsystem` `1.7.0`, `com.cysharp.unitask` `2.5.0`, `com.cysharp.r3` `1.0.0`, `com.cyclone-games.hash` `1.0.0`, `com.cyclone-games.logging` `1.0.0`, `jp.hadashikick.vyaml` `1.4.0` |

This repository currently resolves Unity Input System `1.20.2` from `UnityStarter/Packages/manifest.json`. Add an asmdef reference to `CycloneGames.InputSystem.Runtime`. Reference `CycloneGames.InputSystem.Editor` only from Editor code. UGUI, VContainer, and Tools assemblies are opt-in.

## Quick start

Minimal Runtime configuration:

```yaml
schemaVersion: 1
playerSlots:
- playerId: 0
  contexts:
  - name: Gameplay
    actionMap: PlayerActions
    bindings:
    - type: vector2
      action: Move
      expectedControlType: Vector2
      deviceBindings:
      - "<Gamepad>/leftStick"
      compositeBindings:
      - name: 2DVector
        parameters: mode=2
        parts:
        - name: up
          path: <Keyboard>/w
        - name: down
          path: <Keyboard>/s
        - name: left
          path: <Keyboard>/a
        - name: right
          path: <Keyboard>/d
    - type: button
      action: Confirm
      deviceBindings:
      - "<Gamepad>/buttonSouth"
      - "<Keyboard>/enter"
```

A scene-owned `TextAsset` can initialize the manager directly:

```csharp
using CycloneGames.InputSystem.Runtime;
using CycloneGames.Logging;
using UnityEngine;

public sealed class PlayerInputBootstrap : MonoBehaviour
{
    private static readonly LogChannel Log = LogChannel.Create("Game.Input");

    [SerializeField] private TextAsset _configuration;

    private InputManager _manager;
    private InputContext _gameplay;
    private IInputContextLease _gameplayLease;

    private void Awake()
    {
        _manager = new InputManager();
        InputManagerInitializationResult initialized =
            _manager.InitializeWithResult(_configuration.text);

        if (!initialized.IsSuccess)
        {
            Log.Error($"Input initialization failed: {initialized.Status}: {initialized.Message}");
            enabled = false;
            return;
        }

        IInputPlayer player = _manager.JoinSinglePlayer(0);
        if (player == null)
        {
            Log.Error("No declared control scheme can be matched for player 0.");
            enabled = false;
            return;
        }

        _gameplay = new InputContext("PlayerActions", "Gameplay")
            .AddBinding(
                player.GetButtonObservable("Gameplay", "PlayerActions", "Confirm"),
                new ActionCommand(OnConfirm));
        _gameplayLease = player.AcquireContextLease(_gameplay, this);
    }

    private void OnConfirm()
    {
        // Forward the command to gameplay-owned code.
    }

    private void OnDestroy()
    {
        _gameplayLease?.Dispose();
        _gameplay?.Dispose();
        _manager?.Dispose();
    }
}
```

`InitializeWithResult` is transactional. It parses and validates the YAML on a clone, checks Input System registrations, builds temporary action graphs, and commits only after success. A disposed manager cannot be reused.

Composite binding fragment used by a context:

```yaml
- type: vector2
  action: Move
  expectedControlType: Vector2
  deviceBindings:
  - "<Gamepad>/leftStick"
  compositeBindings:
  - name: 2DVector
    parameters: mode=2
    parts:
    - name: up
      path: <Keyboard>/w
    - name: down
      path: <Keyboard>/s
    - name: left
      path: <Keyboard>/a
    - name: right
      path: <Keyboard>/d
```

## Core concepts

| Concept | Runtime representation | Responsibility |
| --- | --- | --- |
| Action | `ActionBindingConfig` and a Unity `InputAction` | Logical action name, value type, bindings, interactions, and processors |
| Mapping context | YAML definition plus `InputContext` | Groups commands under a priority and blocking policy |
| Control scheme | `ControlSchemeConfig` | Declares a binding group and required, optional, or alternative device layouts |
| Player | `IInputPlayer` backed by `InputUser` | Owns paired devices, action asset, contexts, streams, and overrides |
| Configuration store | `IInputConfigurationStore` | Owns save and delete policy |
| Binding profile | `InputBindingOverrideProfile` or JSON | Persists selectors and accepted binding overrides |

Action identity is `context/actionMap/action`. Generated IDs are deterministic FNV-1a hashes of that identity. Names are ordinal and case-sensitive.

Contexts are sorted by descending priority. Equal priorities keep stack order. A blocking context stops lower-priority dispatch. A capture scope temporarily exposes only its top capture. `BlockInputScope` disables every map with a depth-counted block.

## First workflow

Add a menu context above gameplay:

```csharp
InputContext menu = new InputContext(
        "UIActions",
        "Menu",
        priority: 100,
        blocksLowerPriority: true)
    .AddBinding(
        player.GetButtonObservable("Menu", "UIActions", "Submit"),
        new ActionCommand(SubmitMenu));

IInputContextLease menuLease = player.AcquireContextLease(menu, this);

// Gameplay resumes when the menu context is removed or disposed.
menuLease.Dispose();
menu.Dispose();
```

Bind commands before calling `AcquireContextLease`. The returned lease owns one player registration and never disposes the context. The component overload releases the lease when the component is destroyed.

For generated constants, open `Tools > CycloneGames > Input System Editor`, select a code output folder and namespace, then generate `InputActions.cs`. Regenerate after changing any context, map, or action identity.

## Lifecycle and threading

The composition root owns one `InputManager` for one input session, creates and removes players, tracks `OnPlayerInputReady`, disposes feature contexts, and releases the manager during shutdown.

Unity Input System objects and `InputPlayer` operations are main-thread confined. Async file and URL reads can run asynchronously, but return to the Unity main thread before manager mutation. Carry the product cancellation token through loading and joins.

`SetActive(false)` calls `OnDisable`, not `OnDestroy`, so a component-bound lease remains active. See [component activation lifecycle](Documentation~/RuntimeGuide.md#component-activation-lifecycle).

`ReinitializeWithResult` is a session boundary. Stop lobby listening, remove players, dispose contexts, apply validated content, recreate players, then restore an accepted binding profile. A failed replacement leaves the committed configuration unchanged.

Subsystem registration invalidates active managers when Domain Reload is disabled. Dispose the manager explicitly and construct a new one for the next Play session.

## Diagnostics and limits

Initialization results expose `Status`, `Message`, `Validation.Issues`, and `Preflight.Issues`. The default configuration limits are 8 players, 32 contexts per player, 128 actions per context, 1,024 total actions per player, 16 direct or composite-part binding entries per action, 16 composites per action, 16 parts per composite, 16 schemes per player, and 16 device requirements per scheme.

YAML input is limited to 1 MiB of strict UTF-8, 16,384 lines, 4,096 characters per line, 64 indentation spaces, 65,536 structural tokens, and nesting depth 64. YAML anchors, aliases, explicit tags, directives, document markers, block scalars, tab indentation, forbidden control characters, and non-CR/LF separators are rejected.

Per-player binding JSON is limited to 128 records and 1 MiB. Manager profiles aggregate under a 4 MiB budget. Capture scopes are limited by `InputPlayer.MaximumContextCaptureDepth`, currently `1024`.

## Validation

Run EditMode and PlayMode suites from the repository root:

```powershell
& '.scratch/cyclonegames-quality-review/scripts/run-unity-tests.ps1' `
  -Platform EditMode `
  -AssemblyName 'CycloneGames.InputSystem.Tests.Editor' `
  -WaveDirectory '.scratch/cyclonegames-quality-review/validation/wave-03/inputsystem-editmode'

& '.scratch/cyclonegames-quality-review/scripts/run-unity-tests.ps1' `
  -Platform PlayMode `
  -AssemblyName 'CycloneGames.InputSystem.Tests.PlayMode' `
  -WaveDirectory '.scratch/cyclonegames-quality-review/validation/wave-03/inputsystem-playmode'
```

The PlayMode suite is the coverage that observes real Input System `performed` callbacks. EditMode tests validate graph shape and contracts. Also compile the sample assembly and test the target Player with Domain Reload enabled and disabled.

## Optional integrations

- UGUI: `CycloneGames.InputSystem.Runtime.Integrations.UGUI`
- VContainer: `CycloneGames.InputSystem.Runtime.Integrations.VContainer`
- Recording and replay: `CycloneGames.InputSystem.Tools.Runtime`

## Documentation

- [Getting started](Documentation~/GettingStarted.md)
- [Configuration](Documentation~/Configuration.md)
- [Runtime guide](Documentation~/RuntimeGuide.md)
- [CycloneGames.InputSystem.Sample](../CycloneGames.InputSystem.Sample/README.md)
- [Sample workflow guide](../CycloneGames.InputSystem.Sample/Samples/README.md)
- [Unity Input System manual](https://docs.unity3d.com/Manual/com.unity.inputsystem.html)
