using CycloneGames.AnimationRuntime;
using CycloneGames.AnimationRuntime.Networking;
using CycloneGames.GameplayFramework.AnimationRuntime;
using CycloneGames.GameplayFramework.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace CycloneGames.GameplayFramework.AnimationRuntime.Networking.Tests
{
    public sealed class ActorAnimationNetworkLifecycleAdapterTests
    {
        [Test]
        public void ActorOutsideWorldFailsClosedAndEndPlayStopsPresentationOnce()
        {
            var actorObject = new GameObject("UnboundNetworkAnimationActor");
            actorObject.SetActive(false);
            actorObject.AddComponent<Animator>();
            AnimationRuntimeBehaviour runtime = actorObject.AddComponent<AnimationRuntimeBehaviour>();
            runtime.InitializeOnAwake = false;
            Actor actor = actorObject.AddComponent<UnboundNetworkAnimationActor>();
            ActorAnimationLifecycleAdapter runtimeLifecycle =
                actorObject.AddComponent<ActorAnimationLifecycleAdapter>();
            var networkLifecycle = actorObject.AddComponent<ActorAnimationNetworkLifecycleAdapter>();
            var presentation = new RecordingPresentation();
            runtimeLifecycle.Bind(actor, runtime);
            networkLifecycle.Bind(actor, runtimeLifecycle, presentation, streamEpoch: 3u);
            actorObject.SetActive(true);

            try
            {
                Assert.That(
                    networkLifecycle.BeginPlay(),
                    Is.EqualTo(ActorAnimationNetworkLifecycleStatus.ActorNotInWorld));
                Assert.That(
                    networkLifecycle.ApplyAuthorityEpoch(4u),
                    Is.EqualTo(ActorAnimationNetworkLifecycleStatus.NotPlaying));

                networkLifecycle.EndPlay(EndPlayReason.Destroyed);
                networkLifecycle.EndPlay(EndPlayReason.Destroyed);

                Assert.That(presentation.StopCount, Is.EqualTo(1));
                Assert.That(
                    networkLifecycle.Status,
                    Is.EqualTo(ActorAnimationNetworkLifecycleStatus.Ended));
                Assert.That(
                    networkLifecycle.BeginPlay(),
                    Is.EqualTo(ActorAnimationNetworkLifecycleStatus.Ended));
            }
            finally
            {
                Object.DestroyImmediate(actorObject);
            }
        }

        private sealed class RecordingPresentation : IAnimationNetworkPresentationControl
        {
            public int ResetCount;
            public int StopCount;
            public uint LastEpoch;

            public bool ResetEpoch(uint streamEpoch)
            {
                ResetCount++;
                LastEpoch = streamEpoch;
                return true;
            }

            public void Stop()
            {
                StopCount++;
            }
        }
    }

    public sealed class UnboundNetworkAnimationActor : Actor
    {
    }
}
