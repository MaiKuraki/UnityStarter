using System;
using CycloneGames.AnimationRuntime.Core;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace CycloneGames.AnimationRuntime.Timeline
{
    /// <summary>
    /// Data-only Timeline clip consumed by <see cref="AnimationRuntimeTrack"/>. Timeline owns scheduling and weight
    /// curves; this asset intentionally creates no Playable node.
    /// </summary>
    [Serializable]
    public sealed class AnimationRuntimeClipPlayableAsset : PlayableAsset, ITimelineClipAsset
    {
        [SerializeField] private AnimationClip _clip;
        [SerializeField] private int _layer;
        [SerializeField] private int _playbackChannel;
        [Range(0f, 1f)]
        [SerializeField] private float _weight = 1f;
        [SerializeField] private bool _loop;

        public AnimationClip Clip
        {
            get => _clip;
            set => _clip = value;
        }

        public int Layer
        {
            get => _layer;
            set => _layer = value;
        }

        public int PlaybackChannel
        {
            get => _playbackChannel;
            set => _playbackChannel = value;
        }

        public float Weight
        {
            get => _weight;
            set => _weight = AnimationWeightMath.SanitizeWeight01(value);
        }

        public bool Loop
        {
            get => _loop;
            set => _loop = value;
        }

        public ClipCaps clipCaps =>
            ClipCaps.Blending
            | ClipCaps.ClipIn
            | ClipCaps.SpeedMultiplier
            | ClipCaps.Looping;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject go)
        {
            return Playable.Null;
        }

        private void OnValidate()
        {
            _layer = _layer < 0 ? 0 : _layer;
            _weight = AnimationWeightMath.SanitizeWeight01(_weight);
        }
    }
}
