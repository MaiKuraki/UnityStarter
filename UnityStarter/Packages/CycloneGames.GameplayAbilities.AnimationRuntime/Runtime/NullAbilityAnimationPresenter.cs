using CycloneGames.AnimationRuntime;
using CycloneGames.AnimationRuntime.Core;

namespace CycloneGames.GameplayAbilities.AnimationRuntime
{
    /// <summary>No-op presenter for dedicated servers and headless gameplay simulation.</summary>
    public sealed class NullAbilityAnimationPresenter : IAbilityAnimationPresenter
    {
        public static readonly NullAbilityAnimationPresenter Instance = new NullAbilityAnimationPresenter();

        private NullAbilityAnimationPresenter()
        {
        }

        public AnimationPlaybackResult BeginPlayback(in AnimationClipRequest request)
        {
            return new AnimationPlaybackResult(
                AnimationOperationStatus.Success,
                new AnimationPlaybackHandle(1, request.Layer, 0, 1u));
        }

        public AnimationOperationStatus EndPlayback(
            in AnimationPlaybackKey key,
            in AnimationFade fade)
        {
            return AnimationOperationStatus.Success;
        }
    }
}
