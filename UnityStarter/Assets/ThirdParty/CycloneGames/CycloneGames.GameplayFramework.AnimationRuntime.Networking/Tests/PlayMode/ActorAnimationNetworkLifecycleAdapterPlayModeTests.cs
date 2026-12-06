using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using CycloneGames.AnimationRuntime;
using CycloneGames.AnimationRuntime.Networking;
using CycloneGames.GameplayFramework.AnimationRuntime;
using CycloneGames.GameplayFramework.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace CycloneGames.GameplayFramework.AnimationRuntime.Networking.Tests
{
    public sealed class ActorAnimationNetworkLifecycleAdapterPlayModeTests
    {
        [UnityTest]
        public IEnumerator WorldLifecycleCoordinatesEpochReplacementAndTeardown()
        {
            var created = new List<GameObject>(8);
            WorldSettings settings = ScriptableObject.CreateInstance<WorldSettings>();
            GameObject hostObject = null;
            try
            {
                SetField(settings, "gameModeClass", CreateActor<GameMode>("GameMode", created));
                SetField(settings, "playerControllerClass", CreateActor<PlayerController>("PlayerController", created));
                SetField(settings, "pawnClass", CreateActor<Pawn>("Pawn", created));
                SetField(settings, "playerStateClass", CreateActor<PlayerState>("PlayerState", created));

                var actorObject = new GameObject("NetworkAnimationActor");
                actorObject.SetActive(false);
                created.Add(actorObject);
                actorObject.AddComponent<Animator>();
                AnimationRuntimeBehaviour runtime = actorObject.AddComponent<AnimationRuntimeBehaviour>();
                runtime.InitializeOnAwake = false;
                ActorAnimationLifecycleAdapter runtimeLifecycle =
                    actorObject.AddComponent<ActorAnimationLifecycleAdapter>();
                ActorAnimationNetworkLifecycleAdapter networkLifecycle =
                    actorObject.AddComponent<ActorAnimationNetworkLifecycleAdapter>();
                NetworkLifecycleTestActor actor = actorObject.AddComponent<NetworkLifecycleTestActor>();
                var presentation = new RecordingPresentation();
                runtimeLifecycle.Bind(actor, runtime);
                networkLifecycle.Bind(
                    actor,
                    runtimeLifecycle,
                    presentation,
                    streamEpoch: 5u);
                actor.Bind(networkLifecycle);
                actorObject.SetActive(true);

                hostObject = new GameObject("NetworkAnimationWorldHost");
                GameplayWorldHost host = hostObject.AddComponent<GameplayWorldHost>();
                host.ConfigureTerminalCleanupOwner(new GameplayWorldTerminalCleanupRegistry(4));
                SetField(host, "worldSettings", settings);

                yield return null;

                Assert.That(
                    actor.BeginStatus,
                    Is.EqualTo(ActorAnimationNetworkLifecycleStatus.Success));
                Assert.That(presentation.ResetEpochValue, Is.EqualTo(5u));
                Assert.That(runtime.IsInitialized, Is.True);
                Assert.That(
                    networkLifecycle.ApplyAuthorityEpoch(6u),
                    Is.EqualTo(ActorAnimationNetworkLifecycleStatus.Success));
                Assert.That(presentation.ResetEpochValue, Is.EqualTo(6u));

                Object.Destroy(hostObject);
                hostObject = null;
                yield return null;

                Assert.That(presentation.StopCount, Is.EqualTo(1));
                Assert.That(runtime.IsInitialized, Is.False);
                Assert.That(
                    actor.EndReason,
                    Is.EqualTo(EndPlayReason.WorldShutdown).Or.EqualTo(EndPlayReason.ApplicationShutdown));
            }
            finally
            {
                if (hostObject != null)
                    Object.Destroy(hostObject);
                for (int i = created.Count - 1; i >= 0; i--)
                {
                    if (created[i] != null)
                        Object.Destroy(created[i]);
                }
                Object.Destroy(settings);
            }
        }

        private static T CreateActor<T>(string name, List<GameObject> created) where T : Actor
        {
            var gameObject = new GameObject(name);
            created.Add(gameObject);
            return gameObject.AddComponent<T>();
        }

        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo field = null;
            Type currentType = target.GetType();
            while (currentType != null && field == null)
            {
                field = currentType.GetField(
                    fieldName,
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                currentType = currentType.BaseType;
            }

            Assert.IsNotNull(field, fieldName);
            field.SetValue(target, value);
        }

        private sealed class RecordingPresentation : IAnimationNetworkPresentationControl
        {
            public int StopCount;
            public uint ResetEpochValue;

            public bool ResetEpoch(uint streamEpoch)
            {
                ResetEpochValue = streamEpoch;
                return true;
            }

            public void Stop()
            {
                StopCount++;
            }
        }
    }

    public sealed class NetworkLifecycleTestActor : Actor
    {
        private ActorAnimationNetworkLifecycleAdapter _adapter;

        public ActorAnimationNetworkLifecycleStatus BeginStatus { get; private set; }
        public EndPlayReason EndReason { get; private set; }

        public void Bind(ActorAnimationNetworkLifecycleAdapter adapter)
        {
            _adapter = adapter;
        }

        protected override void BeginPlay()
        {
            BeginStatus = _adapter.BeginPlay();
        }

        protected override void EndPlay(EndPlayReason reason)
        {
            EndReason = reason;
            _adapter.EndPlay(reason);
        }
    }
}
