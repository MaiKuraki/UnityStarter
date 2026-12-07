# CycloneGames.GameplayAbilities.AnimationRuntime.Networking

English | [简体中文](README.SCH.md)

## Features and Boundaries

This package connects GameplayAbilities prediction results to AnimationRuntime network intent and
presentation. `AnimationNetworkAbilityPredictionBridge` sends predicted intent through a client
`AnimationNetworkEndpoint` and coordinates send failure, timeout, terminal results and stream epoch
replacement with the GAS prediction controller.

The bridge does not own the transport, GAS prediction journal, graph or clip resources.

## Installation

Install `com.cyclone-games.gameplay-abilities-animation-runtime-networking` in Unity
`2022.3.0f1` or newer. The current project uses Unity `2022.3.62f3`.

| Item | Value |
| --- | --- |
| UPM package | `com.cyclone-games.gameplay-abilities-animation-runtime-networking` |
| Runtime assembly | `CycloneGames.GameplayAbilities.AnimationRuntime.Networking` |
| Direct dependencies | `com.cyclone-games.animation-runtime-networking`, `com.cyclone-games.gameplay-abilities-networking` |
| Runtime namespace | `CycloneGames.GameplayAbilities.AnimationRuntime.Networking` |

The assembly also references AnimationRuntime, GameplayAbilities and Networking core/runtime
assemblies required by those two package dependencies.

## Quick Start

Create the bridge after the GAS prediction controller, client endpoint, owner-predicted projection
and presentation controller are available. The following code runs in the Runtime context:

```csharp
using CycloneGames.AnimationRuntime.Networking;
using CycloneGames.GameplayAbilities.AnimationRuntime.Networking;
using CycloneGames.GameplayAbilities.Networking;
using CycloneGames.Networking;

var prediction = new GASAnimationNetworkPredictionController(gasPredictionController);
var bridge = new AnimationNetworkAbilityPredictionBridge(
    prediction,
    clientEndpoint,
    ownerPredictedProjection,
    presentation);

NetworkSendResult sendResult = bridge.PublishPrediction(in intent);
```

The endpoint must have role `Client`. The projection must have role `OwnerPredicted`. The bridge
throws during construction when either role is wrong.

## Core Concepts

`PublishPrediction` accepts only an intent with `AnimationNetworkIntentFlags.Predicted`. A failed
endpoint send stops local presentation and returns the endpoint result.

`HandleSendFailure`, `HandleTimeout` and `HandleResult` delegate prediction ownership to
`IAnimationNetworkPredictionController`. Presentation stops for send failure, timeout and any
authoritative result other than `GASCommandStatus.Accepted`.

`ResetEpoch` requires a non-zero epoch and updates GAS prediction, role projection and presentation
to the same stream epoch.

## First Workflow

1. Build the GAS prediction controller for the local entity and current stream epoch.
2. Create the client `AnimationNetworkEndpoint` and `OwnerPredicted`
   `AnimationNetworkRoleProjection`.
3. Supply the presentation controller that owns graph-local playback.
4. Construct `AnimationNetworkAbilityPredictionBridge`.
5. Publish an intent with the `Predicted` flag.
6. Route transport failure or timeout to the matching bridge method.
7. Route terminal GAS results to `HandleResult`.
8. Replace the epoch on host migration or stream restart.

See [Prediction bridge contracts](Documentation~/PredictionBridge.md) for the complete ownership
matrix.

## Lifecycle and Threading

The bridge has no frame tick, timer or transport callback registration. Callers must invoke its
methods on the GAS and AnimationRuntime owner flow. The transport must marshal callbacks to that
thread before calling the bridge.

## Performance and Capacity

The bridge stores four object references and performs direct method calls. It adds no per-frame
allocation or collection. Protocol framing, prediction storage and graph playback retain their
own package costs.

## Diagnostics and Limitations

The bridge returns the endpoint `NetworkSendResult` and prediction handler result. It does not
create a separate log or inspect wire payloads.

No prediction handle, entity identity or graph-local playback key is added to animation wire
payloads.

## Validation

`CycloneGames.GameplayAbilities.AnimationRuntime.Networking.Tests.Editor` covers send failure,
timeout, rejected results and epoch replacement across the three owners.
