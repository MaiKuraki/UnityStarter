# Prediction bridge contracts

`AnimationNetworkAbilityPredictionBridge` is a coordination seam. Prediction windows remain owned
by `GASNetworkPredictionController`; presentation remains owned by
`IAnimationNetworkPresentationControl`.

## Construction

The constructor requires:

- one `IAnimationNetworkPredictionController`;
- one `AnimationNetworkEndpoint` with role `Client`;
- one `AnimationNetworkRoleProjection` with role `OwnerPredicted`;
- one `IAnimationNetworkPresentationControl`.

The built-in `GASAnimationNetworkPredictionController` delegates directly to an existing
`GASNetworkPredictionController`.

## Predicted intent

`PublishPrediction` rejects an intent without `AnimationNetworkIntentFlags.Predicted` by returning
`NetworkSendStatus.InvalidPayload`. A failed endpoint send stops local presentation.

The bridge does not add a prediction key or graph-local handle to `AnimationNetworkIntent`.

## Terminal paths

| Event | Prediction action | Presentation action |
| --- | --- | --- |
| Send failure | `HandleSendFailure` | Stop |
| Timeout | `HandleTimeout` | Stop |
| Accepted result | `HandleResult` commits | Keep running |
| Rejected or other terminal result | `HandleResult` rolls back | Stop |

`HandleResult` delegates the exact `GASCommandResult`. The GAS controller validates epoch, entity,
grant and sequence before mutating its prediction window.

## Epoch replacement

`ResetEpoch` rejects zero and then calls:

1. `IAnimationNetworkPredictionController.ResetEpoch`;
2. `AnimationNetworkRoleProjection.ResetEpoch`;
3. `IAnimationNetworkPresentationControl.ResetEpoch`.

All three owners must use the same stream epoch. The bridge contains no transport lifecycle.

## Threading

The bridge is a direct-call object with no queue or lock. Callers must marshal transport results
to the GAS and AnimationRuntime owner thread.
