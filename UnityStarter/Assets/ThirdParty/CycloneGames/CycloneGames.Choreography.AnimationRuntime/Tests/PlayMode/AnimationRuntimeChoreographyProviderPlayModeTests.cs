using System.Collections.Generic;
using CycloneGames.AnimationRuntime;
using CycloneGames.Choreography.Core;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CycloneGames.Choreography.AnimationRuntime.Tests
{
    public sealed class AnimationRuntimeChoreographyProviderPlayModeTests
    {
        private sealed class Resolver : IUnityChoreographyResourceResolver
        {
            public readonly Dictionary<ChoreographyResourceReference, AnimationClip> Clips =
                new Dictionary<ChoreographyResourceReference, AnimationClip>();

            public bool TryGetAsset<TAsset>(
                in ChoreographyResourceReference reference,
                out TAsset asset)
                where TAsset : Object
            {
                if (Clips.TryGetValue(reference, out AnimationClip clip))
                {
                    asset = clip as TAsset;
                    return asset != null;
                }

                asset = null;
                return false;
            }
        }

        private sealed class Asset : IChoreographyAsset
        {
            public Asset(string id, params ChoreographySection[] sections)
            {
                Id = id;
                Sections = sections;
                double duration = 0d;
                for (int i = 0; i < sections.Length; i++)
                {
                    duration += sections[i].Duration;
                }

                TotalDuration = duration;
            }

            public string Id { get; }
            public double TotalDuration { get; }
            public IReadOnlyList<ChoreographySection> Sections { get; }
            public int CollectResourceReferences(List<ChoreographyResourceReference> results) => 0;
        }

        private sealed class ProviderSet : IChoreographyProviderSet
        {
            public ProviderSet(IAnimationProvider animation)
            {
                Animation = animation;
            }

            public IAnimationProvider Animation { get; }
            public IAudioProvider Audio => null;
            public IVfxProvider Vfx => null;
            public IResourceProvider Resources => null;
        }

        private readonly List<Object> _created = new List<Object>(8);
        private AnimationRuntimeChoreographyProvider _provider;

        [TearDown]
        public void TearDown()
        {
            _provider?.Dispose();
            _provider = null;
            for (int i = _created.Count - 1; i >= 0; i--)
            {
                if (_created[i] != null)
                {
                    Object.DestroyImmediate(_created[i]);
                }
            }

            _created.Clear();
        }

        [Test]
        public void SamplesCommitOnceAndCrossFadeWithoutReplacingVoices()
        {
            Animator animator = CreateActor("ProviderActor");
            AnimationClip firstClip = CreateClip("First", 1f);
            AnimationClip secondClip = CreateClip("Second", 2f);
            var resolver = new Resolver();
            ChoreographyPlaybackSample first = CreateSample(
                resolver,
                firstClip,
                "first",
                weight: 0.5f);
            ChoreographyPlaybackSample second = CreateSample(
                resolver,
                secondClip,
                "second",
                weight: 0.5f);
            _provider = CreateProvider(animator, resolver, capacity: 2, channels: new[] { 0 });
            var snapshots = new AnimationPlaybackSnapshot[2];

            _provider.BeginClip(in first);
            _provider.BeginClip(in second);
            Assert.AreEqual(0, _provider.GetStats().Commits);

            _provider.OnTickEnd(new ChoreographyTickEnd(0, 0.1d, ChoreographyClockKind.FixedTick));

            AnimationRuntimeChoreographyStats started = _provider.GetStats();
            Assert.AreEqual(1, started.Commits);
            Assert.AreEqual(2, started.ActivePlaybacks);
            Assert.AreEqual(2, _provider.CopyPlaybackSnapshots(0, snapshots));

            ChoreographyPlaybackSample firstHeavy = CreateSample(
                resolver,
                firstClip,
                "first",
                weight: 0.75f);
            ChoreographyPlaybackSample secondLight = CreateSample(
                resolver,
                secondClip,
                "second",
                weight: 0.25f);
            _provider.UpdateClip(in firstHeavy);
            _provider.UpdateClip(in secondLight);
            _provider.OnTickEnd(new ChoreographyTickEnd(1, 0.2d, ChoreographyClockKind.FixedTick));

            Assert.AreEqual(2, _provider.GetStats().Commits);
            Assert.AreEqual(2, _provider.CopyPlaybackSnapshots(0, snapshots));
            float firstWeight = WeightForLength(snapshots, 2, firstClip.length);
            float secondWeight = WeightForLength(snapshots, 2, secondClip.length);
            Assert.AreEqual(0.75f, firstWeight, 0.0001f);
            Assert.AreEqual(0.25f, secondWeight, 0.0001f);
        }

        [Test]
        public void EndClearsInactiveNativeCacheAndPreservesActivePlayback()
        {
            Animator animator = CreateActor("EndActor");
            AnimationClip firstClip = CreateClip("EndFirst", 1f);
            AnimationClip secondClip = CreateClip("EndSecond", 2f);
            var resolver = new Resolver();
            ChoreographyPlaybackSample first = CreateSample(resolver, firstClip, "first");
            ChoreographyPlaybackSample second = CreateSample(resolver, secondClip, "second");
            _provider = CreateProvider(animator, resolver, capacity: 2, channels: new[] { 0 });

            _provider.BeginClip(in first);
            _provider.BeginClip(in second);
            _provider.OnTickEnd(new ChoreographyTickEnd(0, 0.1d, ChoreographyClockKind.FixedTick));
            _provider.EndClip(new ChoreographyClipStop(
                first.InstanceId,
                ChoreographyTrackKind.Animation,
                first.Clip.Id,
                first.PlaybackChannel,
                completed: true,
                first.ClipChannel,
                timelineTime: 0.5d,
                ChoreographyClockKind.FixedTick,
                tickIndex: 1));

            long clearedBefore = _provider.GetStats().ClearedPlayableCount;
            _provider.OnTickEnd(new ChoreographyTickEnd(1, 0.5d, ChoreographyClockKind.FixedTick));

            AnimationRuntimeChoreographyStats stats = _provider.GetStats();
            Assert.AreEqual(1, stats.ActivePlaybacks);
            Assert.Greater(stats.ClearedPlayableCount, clearedBefore);
            Assert.AreEqual(1, stats.NativeCacheClearCount);
        }

        [Test]
        public void CapacityFailureIsObservableAndDoesNotReplaceExistingVoice()
        {
            Animator animator = CreateActor("CapacityActor");
            AnimationClip firstClip = CreateClip("CapacityFirst", 1f);
            AnimationClip secondClip = CreateClip("CapacitySecond", 1f);
            var resolver = new Resolver();
            ChoreographyPlaybackSample first = CreateSample(resolver, firstClip, "first");
            ChoreographyPlaybackSample second = CreateSample(resolver, secondClip, "second");
            _provider = CreateProvider(animator, resolver, capacity: 1, channels: new[] { 0 });

            _provider.BeginClip(in first);
            _provider.BeginClip(in second);
            AnimationRuntimeChoreographyStats stats = _provider.GetStats();

            Assert.AreEqual(1, stats.ActivePlaybacks);
            Assert.AreEqual(1, stats.CapacityRejectedCount);
            Assert.AreEqual(1, _provider.CopyPlaybackSnapshots(0, new AnimationPlaybackSnapshot[2]));
        }

        [Test]
        public void InvalidChannelAndMissingClipAreObservable()
        {
            Animator animator = CreateActor("InvalidActor");
            AnimationClip clip = CreateClip("InvalidClip", 1f);
            var resolver = new Resolver();
            ChoreographyPlaybackSample invalidChannel = CreateSample(
                resolver,
                clip,
                "channel",
                playbackChannel: 2);
            var missingClip = new ChoreographyClip(
                "missing",
                new ChoreographyResourceReference("missing", ChoreographyResourceKind.Animation),
                0d,
                1f);
            var missingSample = new ChoreographyPlaybackSample(
                1,
                ChoreographyTrackKind.Animation,
                missingClip,
                0d,
                0d,
                0d,
                1f,
                0);
            _provider = CreateProvider(animator, resolver, capacity: 2, channels: new[] { 0 });

            _provider.BeginClip(in invalidChannel);
            _provider.BeginClip(in missingSample);

            AnimationRuntimeChoreographyStats stats = _provider.GetStats();
            Assert.AreEqual(1, stats.InvalidChannelCount);
            Assert.AreEqual(1, stats.MissingClipCount);
            Assert.AreEqual(0, stats.ActivePlaybacks);
        }

        [Test]
        public void SchedulerInterruptionAndNaturalCompletionClearRuntimeVoices()
        {
            Animator animator = CreateActor("SchedulerActor");
            AnimationClip firstClip = CreateClip("SchedulerFirst", 2f);
            AnimationClip secondClip = CreateClip("SchedulerSecond", 2f);
            var resolver = new Resolver();
            var firstReference = new ChoreographyResourceReference(
                "first",
                ChoreographyResourceKind.Animation);
            var secondReference = new ChoreographyResourceReference(
                "second",
                ChoreographyResourceKind.Animation);
            resolver.Clips[firstReference] = firstClip;
            resolver.Clips[secondReference] = secondClip;
            _provider = CreateProvider(animator, resolver, capacity: 2, channels: new[] { 0 });
            var scheduler = new ChoreographyScheduler(new ProviderSet(_provider));
            Asset first = OneClipAsset("firstAsset", "first", firstReference, 2f);
            Asset second = OneClipAsset("secondAsset", "second", secondReference, 2f);
            var snapshots = new AnimationPlaybackSnapshot[1];

            scheduler.Play(first, new ChoreographyPlayRequest(0, 1, ChoreographyPlaybackMode.Priority));
            scheduler.Tick(0.1d);
            Assert.AreEqual(1, _provider.GetStats().ActivePlaybacks);

            scheduler.Play(second, new ChoreographyPlayRequest(0, 5, ChoreographyPlaybackMode.Priority));
            scheduler.Tick(0.1d);
            Assert.AreEqual(1, _provider.GetStats().ActivePlaybacks);
            Assert.AreEqual(1, _provider.CopyPlaybackSnapshots(0, snapshots));
            Assert.AreEqual(secondClip.length, snapshots[0].Length, 0.0001f);

            scheduler.Tick(2.1d);
            AnimationRuntimeChoreographyStats completed = _provider.GetStats();
            Assert.AreEqual(0, completed.ActivePlaybacks);
            Assert.Greater(completed.ClearedPlayableCount, 0);
        }

        [Test]
        public void SchedulerCommitsTwoAnimationSamplesOncePerTick()
        {
            Animator animator = CreateActor("PairedSchedulerActor");
            AnimationClip firstClip = CreateClip("PairedFirst", 1f);
            AnimationClip secondClip = CreateClip("PairedSecond", 1f);
            var resolver = new Resolver();
            var firstReference = new ChoreographyResourceReference(
                "paired-first",
                ChoreographyResourceKind.Animation);
            var secondReference = new ChoreographyResourceReference(
                "paired-second",
                ChoreographyResourceKind.Animation);
            resolver.Clips[firstReference] = firstClip;
            resolver.Clips[secondReference] = secondClip;
            var asset = new Asset(
                "pairedAsset",
                new ChoreographySection(
                    "section",
                    1f,
                    new[]
                    {
                        new ChoreographyTrack(
                            "track",
                            ChoreographyTrackKind.Animation,
                            new[]
                            {
                                new ChoreographyClip("first", firstReference, 0d, 1f),
                                new ChoreographyClip("second", secondReference, 0d, 1f)
                            })
                    }));
            _provider = CreateProvider(animator, resolver, capacity: 2, channels: new[] { 0 });
            var scheduler = new ChoreographyScheduler(new ProviderSet(_provider));

            scheduler.Play(asset, new ChoreographyPlayRequest(0, 0, ChoreographyPlaybackMode.Blend));
            Assert.AreEqual(0, _provider.GetStats().Commits);
            scheduler.Tick(0.1d);

            AnimationRuntimeChoreographyStats stats = _provider.GetStats();
            Assert.AreEqual(1, stats.Commits);
            Assert.AreEqual(2, stats.ActivePlaybacks);
        }

        [Test]
        public void UnspecifiedTickIndexGeneratesOneCommitPerTick()
        {
            Animator animator = CreateActor("GeneratedStepActor");
            AnimationClip clip = CreateClip("GeneratedStepClip", 1f);
            var resolver = new Resolver();
            ChoreographyPlaybackSample sample = CreateSample(resolver, clip, "clip", weight: 1f);
            _provider = CreateProvider(animator, resolver, capacity: 1, channels: new[] { 0 });

            _provider.BeginClip(in sample);
            _provider.OnTickEnd(new ChoreographyTickEnd(
                ChoreographyTimelineStep.UnspecifiedTickIndex,
                0.1d,
                ChoreographyClockKind.ManualDelta));
            ChoreographyPlaybackSample updated = CreateSample(resolver, clip, "clip", weight: 0.5f);
            _provider.UpdateClip(in updated);
            _provider.OnTickEnd(new ChoreographyTickEnd(
                ChoreographyTimelineStep.UnspecifiedTickIndex,
                0.2d,
                ChoreographyClockKind.ManualDelta));

            Assert.AreEqual(2, _provider.GetStats().Commits);
        }

        private AnimationRuntimeChoreographyProvider CreateProvider(
            Animator animator,
            Resolver resolver,
            byte capacity,
            int[] channels)
        {
            var layers = new[]
            {
                new AnimationLayerDescriptor(null, false, 1f, capacity)
            };
            return new AnimationRuntimeChoreographyProvider(
                animator,
                resolver,
                layers,
                channels);
        }

        private ChoreographyPlaybackSample CreateSample(
            Resolver resolver,
            AnimationClip animationClip,
            string id,
            float weight = 1f,
            int playbackChannel = 0)
        {
            var reference = new ChoreographyResourceReference(
                id,
                ChoreographyResourceKind.Animation,
                tag: "Animation.Test");
            resolver.Clips[reference] = animationClip;
            var clip = new ChoreographyClip(id, reference, 0d, animationClip.length);
            return new ChoreographyPlaybackSample(
                1,
                ChoreographyTrackKind.Animation,
                clip,
                0.1d,
                0.1d,
                0.1d,
                weight,
                playbackChannel,
                clipChannel: 0,
                ChoreographyClockKind.FixedTick,
                tickIndex: 0);
        }

        private static Asset OneClipAsset(
            string assetId,
            string clipId,
            in ChoreographyResourceReference reference,
            float duration)
        {
            return new Asset(
                assetId,
                new ChoreographySection(
                    "section",
                    duration,
                    new[]
                    {
                        new ChoreographyTrack(
                            "track",
                            ChoreographyTrackKind.Animation,
                            new[] { new ChoreographyClip(clipId, reference, 0d, duration) })
                    }));
        }

        private static float WeightForLength(
            AnimationPlaybackSnapshot[] snapshots,
            int count,
            float length)
        {
            for (int i = 0; i < count; i++)
            {
                if (Mathf.Abs(snapshots[i].Length - length) < 0.0001f)
                {
                    return snapshots[i].Weight;
                }
            }

            Assert.Fail("No playback snapshot matched clip length " + length + ".");
            return 0f;
        }

        private Animator CreateActor(string name)
        {
            var gameObject = new GameObject(name);
            _created.Add(gameObject);
            Animator animator = gameObject.AddComponent<Animator>();
            animator.fireEvents = false;
            return animator;
        }

        private AnimationClip CreateClip(string name, float length)
        {
            var clip = new AnimationClip { name = name };
            var curve = new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(length, 1f));
            clip.SetCurve(string.Empty, typeof(Transform), "localPosition.x", curve);
            _created.Add(clip);
            return clip;
        }
    }
}
