using System;
using CycloneGames.AnimationRuntime;
using CycloneGames.GameplayFramework.AnimationRuntime;
using CycloneGames.GameplayFramework.Runtime;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CycloneGames.GameplayFramework.AnimationRuntime.Tests
{
    public sealed class ActorAnimationLifecycleAdapterTests
    {
        [Test]
        public void BeginBeforeWorldFailsClosedAndRepeatedEndDisposesScopeOnce()
        {
            var actorObject = new GameObject("UnboundAnimationActor");
            actorObject.SetActive(false);
            AnimationRuntimeBehaviour runtime = actorObject.AddComponent<AnimationRuntimeBehaviour>();
            runtime.InitializeOnAwake = false;
            Actor actor = actorObject.AddComponent<UnboundAnimationTestActor>();
            ActorAnimationLifecycleAdapter adapter =
                actorObject.AddComponent<ActorAnimationLifecycleAdapter>();
            var scope = new CountingScope();
            adapter.Bind(actor, runtime, scope);
            actorObject.SetActive(true);
            try
            {
                Assert.That(adapter.BeginPlay(), Is.EqualTo(ActorAnimationLifecycleStatus.ActorNotInWorld));
                Assert.That(adapter.BeginPlay(), Is.EqualTo(ActorAnimationLifecycleStatus.ActorNotInWorld));
                Assert.That(runtime.IsInitialized, Is.False);

                adapter.EndPlay(EndPlayReason.Destroyed);
                adapter.EndPlay(EndPlayReason.Destroyed);
                Assert.That(scope.DisposeCount, Is.EqualTo(1));
                Assert.That(adapter.Status, Is.EqualTo(ActorAnimationLifecycleStatus.Ended));
                Assert.That(adapter.BeginPlay(), Is.EqualTo(ActorAnimationLifecycleStatus.Ended));
            }
            finally
            {
                Object.DestroyImmediate(actorObject);
            }
        }

        private sealed class CountingScope : IDisposable
        {
            public int DisposeCount { get; private set; }

            public void Dispose()
            {
                DisposeCount++;
            }
        }
    }

    public sealed class UnboundAnimationTestActor : Actor
    {
    }
}
