# CycloneGames.InputSystem.Sample

English | [简体中文](README.SCH.md)

Sample package for `CycloneGames.InputSystem`. Package ID: `com.cyclone-games.inputsystem.sample`.

## Contents

- `Samples/CycloneGames.InputSystem.Sample.asmdef` - sample assembly (`autoReferenced: false`).
- `Samples/SampleScene.unity` - sample scene.
- `Samples/GameInitializer_Sample.cs` - initialization, join policy, subscriptions, player spawning, and shutdown.
- `Samples/SimplePlayerController.cs` - command receiver and player material owner.
- `Samples/TextAssetInputConfigurationSource.cs` - `TextAsset`-backed `IInputConfigurationSource`.
- `Samples/Generated/InputActions.cs` - generated constants for the sample configuration.
- `Samples/Fixtures/input_config.txt` - standard authoring fixture.
- `Samples/Fixtures/input_config_mixed.txt` - keyboard, mouse, and gamepad fixture.
- `Samples/Diagnostics/InputSystemSampleLog.cs` - sample log channel factory.
- `Samples/README.md` - setup and usage.
- `Tests/Editor/` - EditMode tests for the sample fixtures and generated constants.

## Dependencies

- `com.cyclone-games.inputsystem`
- `com.cyclone-games.logging`
- `com.cysharp.unitask`
- `com.cysharp.r3`
- `com.unity.inputsystem`
- `jp.hadashikick.vyaml`

## Usage

Add an explicit reference to `CycloneGames.InputSystem.Sample` and open `Samples/SampleScene.unity` in Play mode. See [Samples/README.md](Samples/README.md) for setup and the [InputSystem README](../CycloneGames.InputSystem/README.md) for core API details.
