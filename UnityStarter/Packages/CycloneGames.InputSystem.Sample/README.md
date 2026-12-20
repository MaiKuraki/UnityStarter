# CycloneGames.InputSystem.Sample

English | [简体中文](README.SCH.md)

Sample package for `CycloneGames.InputSystem`. The package ID is
`com.cyclone-games.inputsystem.sample`; its version matches the core package.

## Contents

- `Samples/CycloneGames.InputSystem.Sample.asmdef` - sample assembly (`autoReferenced: false`).
- `Samples/SampleScene.unity` - runnable scene hosting the example components.
- `Samples/GameInitializer_Sample.cs` - initialization, join policy, subscriptions, spawned players, and shutdown.
- `Samples/SimplePlayerController.cs` - command receiver and player material owner.
- `Samples/TextAssetInputConfigurationSource.cs` - bounded `IInputConfigurationSource` over a `TextAsset`.
- `Samples/Generated/InputActions.cs` - generated constants for the sample configuration.
- `Samples/Fixtures/input_config.txt` - standard authoring fixture.
- `Samples/Fixtures/input_config_mixed.txt` - mixed keyboard, mouse, and gamepad fixture.
- `Samples/Diagnostics/InputSystemSampleLog.cs` - sample log channel factory.
- `Samples/README.md` - setup steps, workflow, ownership, and validation.
- `Tests/Editor/` - EditMode tests validating the sample fixtures and generated constants against the core package.

## Dependencies

- `com.cyclone-games.inputsystem`
- `com.cyclone-games.logging`
- `com.cysharp.unitask`
- `com.cysharp.r3`
- `com.unity.inputsystem`

The package declares no optional integration dependencies.

## Usage

The sample assembly keeps the name `CycloneGames.InputSystem.Sample` and is not auto-referenced. Add an explicit
reference to it from the consuming assembly and open `Samples/SampleScene.unity` in Play mode. See
[Samples/README.md](Samples/README.md) for setup steps and the
[InputSystem README](../CycloneGames.InputSystem/README.md) for core API details.
