using System;
using CycloneGames.AnimationRuntime.Core;
using CycloneGames.AnimationRuntime.Networking;
using CycloneGames.GameplayAbilities.Networking;
using CycloneGames.Networking;

namespace CycloneGames.GameplayAbilities.AnimationRuntime.Networking
{
    /// <summary>Small prediction controller seam used by the animation bridge and deterministic tests.</summary>
    public interface IAnimationNetworkPredictionController
    {
        bool HandleSendFailure(uint commandSequence);
        bool HandleTimeout(uint commandSequence);
        bool HandleResult(in GASCommandResult result);
        void ResetEpoch(uint streamEpoch);
    }

    /// <summary>Adapter over the existing GAS prediction controller; it does not duplicate prediction ownership.</summary>
    public sealed class GASAnimationNetworkPredictionController :
        IAnimationNetworkPredictionController
    {
        private readonly GASNetworkPredictionController _controller;

        public GASAnimationNetworkPredictionController(GASNetworkPredictionController controller)
        {
            _controller = controller ?? throw new ArgumentNullException(nameof(controller));
        }

        public GASNetworkPredictionController Controller => _controller;
        public bool HandleSendFailure(uint commandSequence) => _controller.HandleSendFailure(commandSequence);
        public bool HandleTimeout(uint commandSequence) => _controller.HandleTimeout(commandSequence);
        public bool HandleResult(in GASCommandResult result) => _controller.HandleResult(in result);
        public void ResetEpoch(uint streamEpoch) => _controller.ResetEpoch(streamEpoch);
    }

    /// <summary>
    /// Coordinates predicted animation intent, authoritative terminal results and epoch replacement with the existing
    /// GAS prediction journal and one network presentation control.
    /// </summary>
    public sealed class AnimationNetworkAbilityPredictionBridge
    {
        private readonly IAnimationNetworkPredictionController _prediction;
        private readonly AnimationNetworkEndpoint _endpoint;
        private readonly AnimationNetworkRoleProjection _projection;
        private readonly IAnimationNetworkPresentationControl _presentation;

        public AnimationNetworkAbilityPredictionBridge(
            IAnimationNetworkPredictionController prediction,
            AnimationNetworkEndpoint endpoint,
            AnimationNetworkRoleProjection projection,
            IAnimationNetworkPresentationControl presentation)
        {
            _prediction = prediction ?? throw new ArgumentNullException(nameof(prediction));
            _endpoint = endpoint ?? throw new ArgumentNullException(nameof(endpoint));
            _projection = projection ?? throw new ArgumentNullException(nameof(projection));
            _presentation = presentation ?? throw new ArgumentNullException(nameof(presentation));
            if (endpoint.Role != AnimationNetworkEndpointRole.Client)
                throw new ArgumentException("Prediction intent requires a client endpoint.", nameof(endpoint));
            if (projection.Role != AnimationNetworkRole.OwnerPredicted)
                throw new ArgumentException("Prediction intent requires an OwnerPredicted projection.", nameof(projection));
        }

        public NetworkSendResult PublishPrediction(in AnimationNetworkIntent intent)
        {
            if ((intent.Flags & AnimationNetworkIntentFlags.Predicted) == 0)
                return NetworkSendResult.Fail(NetworkSendStatus.InvalidPayload);
            NetworkSendResult result = _endpoint.SendIntent(in intent);
            if (!result.Succeeded)
                _presentation.Stop();
            return result;
        }

        public bool HandleSendFailure(uint commandSequence)
        {
            bool handled = _prediction.HandleSendFailure(commandSequence);
            _presentation.Stop();
            return handled;
        }

        public bool HandleTimeout(uint commandSequence)
        {
            bool handled = _prediction.HandleTimeout(commandSequence);
            _presentation.Stop();
            return handled;
        }

        public bool HandleResult(in GASCommandResult result)
        {
            bool handled = _prediction.HandleResult(in result);
            if (result.Status != GASCommandStatus.Accepted)
                _presentation.Stop();
            return handled;
        }

        public void ResetEpoch(uint streamEpoch)
        {
            if (streamEpoch == 0u)
                throw new ArgumentOutOfRangeException(nameof(streamEpoch));
            _prediction.ResetEpoch(streamEpoch);
            _projection.ResetEpoch(streamEpoch);
            _presentation.ResetEpoch(streamEpoch);
        }
    }
}
