using CycloneGames.AnimationRuntime;
using CycloneGames.AnimationRuntime.Core;

namespace CycloneGames.GameplayAbilities.AnimationRuntime
{
    /// <summary>
    /// Cold-path presentation seam used by <see cref="AbilityTask_PlayAnimation"/>. Implementations may drive a
    /// Playable graph or do no work on dedicated servers.
    /// </summary>
    public interface IAbilityAnimationPresenter
    {
        AnimationPlaybackResult BeginPlayback(in AnimationClipRequest request);

        AnimationOperationStatus EndPlayback(in AnimationPlaybackKey key, in AnimationFade fade);
    }
}
