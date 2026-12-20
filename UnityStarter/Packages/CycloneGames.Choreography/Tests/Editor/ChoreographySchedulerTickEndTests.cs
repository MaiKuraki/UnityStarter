using System.Collections.Generic;
using CycloneGames.Choreography.Core;
using NUnit.Framework;

namespace CycloneGames.Choreography.Tests
{
    public sealed class ChoreographySchedulerTickEndTests
    {
        private sealed class TickEndProvider : IAnimationProvider, IAudioProvider, IChoreographyTickEndProvider
        {
            public ChoreographyScheduler Scheduler;
            public readonly List<string> Calls = new List<string>(8);
            public int TickEndCount;
            public ChoreographyTickEnd LastTickEnd;
            public int ObservedQueuedCount = -1;

            public void BeginClip(in ChoreographyPlaybackSample sample)
            {
                Calls.Add("begin:" + sample.Clip.Id);
            }

            public void UpdateClip(in ChoreographyPlaybackSample sample)
            {
                Calls.Add("update:" + sample.Clip.Id);
            }

            public void EndClip(in ChoreographyClipStop stop)
            {
                Calls.Add("end:" + stop.ClipId);
            }

            public void OnTickEnd(in ChoreographyTickEnd tickEnd)
            {
                TickEndCount++;
                LastTickEnd = tickEnd;
                ObservedQueuedCount = Scheduler != null ? Scheduler.QueuedCount : -1;
                Calls.Add("tick-end");
            }

            public void ResetObservations()
            {
                Calls.Clear();
                TickEndCount = 0;
                ObservedQueuedCount = -1;
            }
        }

        private sealed class ProviderSet : IChoreographyProviderSet
        {
            public ProviderSet(TickEndProvider provider)
            {
                Animation = provider;
                Audio = provider;
            }

            public IAnimationProvider Animation { get; }
            public IAudioProvider Audio { get; }
            public IVfxProvider Vfx => null;
            public IResourceProvider Resources => null;
        }

        [Test]
        public void ResolvedSamplesDispatchBeforeOneTickEnd()
        {
            var provider = new TickEndProvider();
            var scheduler = new ChoreographyScheduler(new ProviderSet(provider));
            provider.Scheduler = scheduler;
            var asset = new TestChoreographyAsset(
                "paired",
                TestFactory.Section(
                    "section",
                    1f,
                    new[]
                    {
                        TestFactory.Track(
                            ChoreographyTrackKind.Animation,
                            TestFactory.Clip("a", 0f, 1f),
                            TestFactory.Clip("b", 0f, 1f))
                    }));

            scheduler.Play(asset, new ChoreographyPlayRequest(0, 0, ChoreographyPlaybackMode.Blend));
            scheduler.Tick(ChoreographyTimelineStep.FromDelta(
                0.1d,
                ChoreographyClockKind.FixedTick,
                tickIndex: 42,
                tickRate: 120d,
                sourceTime: 9d));

            Assert.AreEqual(2, provider.Calls.FindAll(call => call.StartsWith("begin:")).Count);
            Assert.AreEqual(1, provider.TickEndCount, "one provider instance must receive one tick end");
            Assert.AreEqual("tick-end", provider.Calls[provider.Calls.Count - 1]);
            Assert.AreEqual(42, provider.LastTickEnd.TickIndex);
            Assert.AreEqual(0.1d, provider.LastTickEnd.TimelineTime, 0.000000001d);
            Assert.AreEqual(ChoreographyClockKind.FixedTick, provider.LastTickEnd.ClockKind);
        }

        [Test]
        public void TickEndRunsBeforeQueuedPromotion()
        {
            var provider = new TickEndProvider();
            var scheduler = new ChoreographyScheduler(new ProviderSet(provider));
            provider.Scheduler = scheduler;
            ChoreographySection lockedSection = TestFactory.Section(
                "locked",
                1f,
                new[]
                {
                    TestFactory.Track(
                        ChoreographyTrackKind.Animation,
                        TestFactory.Clip("locked", 0f, 1f))
                },
                interruptible: false);
            var first = new TestChoreographyAsset("first", lockedSection);
            var second = new TestChoreographyAsset(
                "second",
                TestFactory.Section(
                    "next",
                    1f,
                    new[]
                    {
                        TestFactory.Track(
                            ChoreographyTrackKind.Animation,
                            TestFactory.Clip("next", 0f, 1f))
                    }));

            scheduler.Play(first, new ChoreographyPlayRequest(0, 1, ChoreographyPlaybackMode.Priority));
            scheduler.Tick(0.1d);
            scheduler.Play(second, new ChoreographyPlayRequest(0, 5, ChoreographyPlaybackMode.Priority));
            Assert.AreEqual(1, scheduler.QueuedCount);

            provider.ResetObservations();
            scheduler.Tick(1.1d);

            Assert.AreEqual(1, provider.TickEndCount);
            Assert.AreEqual(1, provider.ObservedQueuedCount, "tick end must run before queue promotion");
            Assert.AreEqual(0, scheduler.QueuedCount);
        }

        [Test]
        public void TickEndRunsWhenNoSamplesWereDispatched()
        {
            var provider = new TickEndProvider();
            var scheduler = new ChoreographyScheduler(new ProviderSet(provider));
            provider.Scheduler = scheduler;

            scheduler.Tick(ChoreographyTimelineStep.FromAbsolute(
                2.5d,
                ChoreographyClockKind.ExternalAbsolute,
                tickIndex: 7));

            Assert.AreEqual(1, provider.TickEndCount);
            Assert.AreEqual(2.5d, provider.LastTickEnd.TimelineTime, 0.000000001d);
            Assert.AreEqual(ChoreographyClockKind.ExternalAbsolute, provider.LastTickEnd.ClockKind);
        }

        [Test]
        public void BackwardScrubDoesNotRedispatchGameplayEvents()
        {
            var provider = new TickEndProvider();
            var scheduler = new ChoreographyScheduler(new ProviderSet(provider));
            provider.Scheduler = scheduler;
            var asset = new TestChoreographyAsset(
                "scrub",
                TestFactory.Section(
                    "section",
                    2f,
                    new[]
                    {
                        TestFactory.Track(
                            ChoreographyTrackKind.Animation,
                            TestFactory.Clip("clip", 0f, 2f))
                    },
                    new[] { new ChoreographyEvent("hit", 0.5f) }));
            int eventCount = 0;
            scheduler.EventRaised += _ => eventCount++;

            scheduler.Play(asset, new ChoreographyPlayRequest());
            scheduler.Tick(ChoreographyTimelineStep.FromAbsolute(
                0.6d,
                ChoreographyClockKind.ExternalAbsolute,
                tickIndex: 1));
            Assert.AreEqual(1, eventCount);

            scheduler.Tick(ChoreographyTimelineStep.FromAbsolute(
                0.2d,
                ChoreographyClockKind.ExternalAbsolute,
                tickIndex: 2));
            Assert.AreEqual(1, eventCount, "backward scrub must not redispatch a crossed event");
        }
    }
}
