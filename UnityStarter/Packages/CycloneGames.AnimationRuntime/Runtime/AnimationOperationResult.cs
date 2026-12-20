using CycloneGames.AnimationRuntime.Core;

namespace CycloneGames.AnimationRuntime
{
    /// <summary>Allocation-free outcome for a playback or topology operation.</summary>
    public enum AnimationOperationStatus : byte
    {
        Success = 0,
        NotInitialized = 1,
        InvalidClip = 2,
        LayerOutOfRange = 3,
        CapacityExceeded = 4,
        ExternallySourced = 5,
        StaleHandle = 6,
        InvalidPlayable = 7,
        GraphMismatch = 8,
        RangeMismatch = 9
    }

    public static class AnimationOperationStatusExtensions
    {
        public static bool Succeeded(this AnimationOperationStatus status)
        {
            return status == AnimationOperationStatus.Success;
        }
    }

    /// <summary>Result of starting or replacing a playback.</summary>
    public readonly struct AnimationPlaybackResult
    {
        public readonly AnimationOperationStatus Status;
        public readonly AnimationPlaybackHandle Handle;

        public AnimationPlaybackResult(AnimationOperationStatus status, AnimationPlaybackHandle handle)
        {
            Status = status;
            Handle = handle;
        }

        public bool Succeeded => Status == AnimationOperationStatus.Success && Handle.IsValid;
        public bool IsValid => Succeeded;
    }
}
