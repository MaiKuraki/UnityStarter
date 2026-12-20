using System;
using CycloneGames.AnimationRuntime;
using CycloneGames.AnimationRuntime.Core;

namespace CycloneGames.GameplayAbilities.AnimationRuntime
{
    /// <summary>Delegates ability presentation to an owned AnimationRuntimeBehaviour or graph.</summary>
    public sealed class AnimationRuntimeAbilityPresenter : IAbilityAnimationPresenter
    {
        private readonly AnimationRuntimeBehaviour _behaviour;
        private readonly AnimationRuntimeGraph _graph;

        public AnimationRuntimeAbilityPresenter(AnimationRuntimeBehaviour behaviour)
        {
            _behaviour = behaviour != null ? behaviour : throw new ArgumentNullException(nameof(behaviour));
        }

        public AnimationRuntimeAbilityPresenter(AnimationRuntimeGraph graph)
        {
            _graph = graph ?? throw new ArgumentNullException(nameof(graph));
        }

        public AnimationRuntimeGraph Graph => _behaviour != null ? _behaviour.Graph : _graph;

        public AnimationPlaybackResult BeginPlayback(in AnimationClipRequest request)
        {
            AnimationRuntimeGraph graph = Graph;
            return graph != null
                ? graph.BeginPlayback(in request)
                : new AnimationPlaybackResult(
                    AnimationOperationStatus.NotInitialized,
                    AnimationPlaybackHandle.Invalid);
        }

        public AnimationOperationStatus EndPlayback(
            in AnimationPlaybackKey key,
            in AnimationFade fade)
        {
            AnimationRuntimeGraph graph = Graph;
            return graph != null
                ? graph.EndPlayback(in key, in fade)
                : AnimationOperationStatus.NotInitialized;
        }
    }
}
