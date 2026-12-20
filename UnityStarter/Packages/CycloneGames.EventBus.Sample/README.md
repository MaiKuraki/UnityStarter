# CycloneGames.EventBus.Sample

English | [简体中文](README.SCH.md)

Sample package for `CycloneGames.EventBus`. The package ID is
`com.cyclone-games.event-bus.sample`; its version matches the core package.

## Contents

- `Samples/CycloneGames.EventBus.Sample.asmdef` - runtime sample assembly (`autoReferenced: false`).
- `Samples/EventBusSampleBootstrap.cs` - playground component that builds an `EventBusContext`, wires every container, and drives live traffic with opt-in fault injection.
- `Samples/EventBusSampleEvents.cs` - sample event structs used by the playground.
- `Samples/Editor/CycloneGames.EventBus.Sample.Editor.asmdef` - Editor bridge assembly (`autoReferenced: false`).
- `Samples/Editor/EventBusSampleEditorBridge.cs` - registers the active sample context with `EventBusEditorDiagnostics`.

## Dependencies

- `com.cyclone-games.event-bus`

The package declares no optional integration dependencies.

## Usage

The sample assemblies keep the names `CycloneGames.EventBus.Sample` and `CycloneGames.EventBus.Sample.Editor` and are not auto-referenced. Add an explicit reference to `CycloneGames.EventBus.Sample` from the consuming assembly. Add `EventBusSampleBootstrap` to any scene GameObject, open `Tools/CycloneGames/EventBus/Debugger`, and enter Play mode. See the [EventBus README](../CycloneGames.EventBus/README.md) for core API details.
