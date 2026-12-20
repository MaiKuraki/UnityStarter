# CycloneGames.EventBus.Sample

English | [简体中文](README.SCH.md)

Sample package for `CycloneGames.EventBus`. Package ID: `com.cyclone-games.event-bus.sample`.

## Contents

- `Samples/CycloneGames.EventBus.Sample.asmdef` - runtime sample assembly (`autoReferenced: false`).
- `Samples/EventBusSampleBootstrap.cs` - demo component that builds an `EventBusContext`, registers containers, and publishes sample traffic.
- `Samples/EventBusSampleEvents.cs` - sample event types.
- `Samples/Editor/CycloneGames.EventBus.Sample.Editor.asmdef` - Editor sample assembly (`autoReferenced: false`).
- `Samples/Editor/EventBusSampleEditorBridge.cs` - registers the active sample context with `EventBusEditorDiagnostics`.

## Dependencies

- `com.cyclone-games.event-bus`

## Usage

Add an explicit reference to `CycloneGames.EventBus.Sample`. Add `EventBusSampleBootstrap` to a scene GameObject, open `Tools/CycloneGames/EventBus/Debugger`, and enter Play mode. See the [EventBus README](../CycloneGames.EventBus/README.md) for core API details.
