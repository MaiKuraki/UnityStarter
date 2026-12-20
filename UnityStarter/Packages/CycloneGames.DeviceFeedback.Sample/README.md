# CycloneGames.DeviceFeedback.Sample

English | [简体中文](README.SCH.md)

Sample package for `CycloneGames.DeviceFeedback`. The package ID is
`com.cyclone-games.device-feedback.sample`; its version matches the core package.

## Contents

- `Samples/CycloneGames.DeviceFeedback.Sample.asmdef` - sample assembly (`autoReferenced: false`).
- `Samples/MobileVibrationExample/MobileVibrationExample.cs` - UI sample driving presets, custom vibration, patterns, curve playback, HapticClip, continuous modulation, and the master switch.
- `Samples/MobileVibrationExample/VibrationExample.unity` - runnable mobile vibration example scene.

## Dependencies

- `com.cyclone-games.device-feedback`

The package declares no optional integration dependencies.

## Usage

The sample assembly keeps the name `CycloneGames.DeviceFeedback.Sample` and is not auto-referenced. Add an explicit
reference to it from the consuming assembly and open `Samples/MobileVibrationExample/VibrationExample.unity` in Play
mode. See the [DeviceFeedback README](../CycloneGames.DeviceFeedback/README.md) for core API details.
