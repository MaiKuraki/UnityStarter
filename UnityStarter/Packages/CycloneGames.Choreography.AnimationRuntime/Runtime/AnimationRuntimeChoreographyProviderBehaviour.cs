using System;
using CycloneGames.AnimationRuntime;
using CycloneGames.Choreography.Core;
using UnityEngine;

namespace CycloneGames.Choreography.AnimationRuntime
{
    /// <summary>
    /// Scene wrapper for <see cref="AnimationRuntimeChoreographyProvider"/>. The component can be auto-discovered
    /// by Choreography scheduler components.
    /// </summary>
    public sealed class AnimationRuntimeChoreographyProviderBehaviour :
        MonoBehaviour,
        IAnimationProvider,
        IChoreographyTickEndProvider
    {
        [Tooltip("Animator sampled by AnimationRuntime. Leave empty to use a child Animator.")]
        [SerializeField] private Animator TargetAnimator;

        [Tooltip("Optional layer profile. Empty uses AnimationLayerDescriptor.Default.")]
        [SerializeField] private AnimationLayerProfile Profile;

        [Tooltip("Optional resource resolver component. Leave empty to auto-discover one in children.")]
        [SerializeField] private MonoBehaviour ResourceResolver;

        [Tooltip("Playback channel to Runtime layer map. Index is the Choreography playback channel.")]
        [SerializeField] private int[] ChannelToLayer = { 0 };

        private AnimationRuntimeChoreographyProvider _provider;
        private IUnityChoreographyResourceResolver _resources;

        public bool IsInitialized => _provider != null && _provider.IsRuntimeInitialized;

        public void Initialize(IUnityChoreographyResourceResolver resources)
        {
            _resources = resources ?? throw new ArgumentNullException(nameof(resources));
            BuildProvider();
        }

        public void BeginClip(in ChoreographyPlaybackSample sample)
        {
            EnsureProvider();
            _provider?.BeginClip(in sample);
        }

        public void UpdateClip(in ChoreographyPlaybackSample sample)
        {
            _provider?.UpdateClip(in sample);
        }

        public void EndClip(in ChoreographyClipStop stop)
        {
            _provider?.EndClip(in stop);
        }

        public void OnTickEnd(in ChoreographyTickEnd tickEnd)
        {
            _provider?.OnTickEnd(in tickEnd);
        }

        public AnimationRuntimeChoreographyStats GetStats()
        {
            return _provider != null ? _provider.GetStats() : default;
        }

        public int CopyPlaybackSnapshots(int layerIndex, AnimationPlaybackSnapshot[] buffer)
        {
            return _provider != null ? _provider.CopyPlaybackSnapshots(layerIndex, buffer) : 0;
        }

        public void StopAll()
        {
            _provider?.StopAll();
        }

        private void OnDestroy()
        {
            _provider?.Dispose();
            _provider = null;
        }

        private void EnsureProvider()
        {
            if (_provider != null)
            {
                return;
            }

            if (_resources == null)
            {
                _resources = ResourceResolver as IUnityChoreographyResourceResolver
                    ?? GetComponentInChildren<IUnityChoreographyResourceResolver>(true);
            }

            BuildProvider();
        }

        private void BuildProvider()
        {
            if (_provider != null || _resources == null)
            {
                return;
            }

            Animator animator = TargetAnimator != null
                ? TargetAnimator
                : GetComponentInChildren<Animator>(true);
            if (animator == null)
            {
                return;
            }

            AnimationLayerDescriptor[] layers = Profile != null
                ? Profile.ToDescriptors()
                : new[] { AnimationLayerDescriptor.Default };
            _provider = new AnimationRuntimeChoreographyProvider(
                animator,
                _resources,
                layers,
                ChannelToLayer);
        }
    }
}
