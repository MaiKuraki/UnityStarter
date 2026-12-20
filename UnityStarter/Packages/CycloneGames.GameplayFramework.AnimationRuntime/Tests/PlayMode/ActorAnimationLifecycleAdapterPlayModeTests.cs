using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using CycloneGames.AnimationRuntime;
using CycloneGames.GameplayFramework.AnimationRuntime;
using CycloneGames.GameplayFramework.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace CycloneGames.GameplayFramework.AnimationRuntime.Tests
{
    public sealed class ActorAnimationLifecycleAdapterPlayModeTests
    {
        [UnityTest]
        public IEnumerator WorldLifecycleStartsAndShutsDownRuntimeBeforeResourceScope()
        {
            var created = new List<GameObject>(8);
            WorldSettings settings = ScriptableObject.CreateInstance<WorldSettings>();
            GameObject hostObject = null;
            try
            {
                ConfigureWorldSettings(settings, created);

                var actorObject = new GameObject("AnimationLifecycleActor");
                actorObject.SetActive(false);
                created.Add(actorObject);
                actorObject.AddComponent<Animator>();
                AnimationRuntimeBehaviour runtime = actorObject.AddComponent<AnimationRuntimeBehaviour>();
                runtime.InitializeOnAwake = false;
                ActorAnimationLifecycleAdapter adapter =
                    actorObject.AddComponent<ActorAnimationLifecycleAdapter>();
                LifecycleTestActor actor = actorObject.AddComponent<LifecycleTestActor>();
                var resourceScope = new ObservedResourceScope(runtime);
                actor.Bind(adapter);
                adapter.Bind(actor, runtime, resourceScope);
                actorObject.SetActive(true);
                Assert.IsFalse(runtime.IsInitialized);

                hostObject = new GameObject("AnimationLifecycleHost");
                GameplayWorldHost host = hostObject.AddComponent<GameplayWorldHost>();
                host.ConfigureTerminalCleanupOwner(new GameplayWorldTerminalCleanupRegistry(4));
                SetField(host, "worldSettings", settings);

                yield return null;

                Assert.AreEqual(ActorAnimationLifecycleStatus.Success, actor.BeginStatus);
                Assert.AreEqual(
                    ActorAnimationLifecycleStatus.AlreadyPlaying,
                    adapter.BeginPlay());
                Assert.IsTrue(runtime.IsInitialized);
                Assert.AreEqual(0, resourceScope.DisposeCount);

                Object.Destroy(hostObject);
                hostObject = null;
                yield return null;

                Assert.That(
                    actor.EndReason,
                    Is.EqualTo(EndPlayReason.WorldShutdown).Or.EqualTo(EndPlayReason.ApplicationShutdown));
                Assert.IsFalse(runtime.IsInitialized);
                Assert.AreEqual(1, resourceScope.DisposeCount);
                Assert.IsFalse(resourceScope.RuntimeWasInitializedAtDispose);

                adapter.EndPlay(EndPlayReason.Destroyed);
                Assert.AreEqual(1, resourceScope.DisposeCount);
            }
            finally
            {
                if (hostObject != null)
                {
                    Object.Destroy(hostObject);
                }

                for (int i = created.Count - 1; i >= 0; i--)
                {
                    if (created[i] != null)
                    {
                        Object.Destroy(created[i]);
                    }
                }

                Object.Destroy(settings);
            }
        }

        private static void ConfigureWorldSettings(WorldSettings settings, List<GameObject> created)
        {
            SetField(settings, "gameModeClass", CreateActor<GameMode>("GameMode", created));
            SetField(settings, "playerControllerClass", CreateActor<PlayerController>("PlayerController", created));
            SetField(settings, "pawnClass", CreateActor<Pawn>("Pawn", created));
            SetField(settings, "playerStateClass", CreateActor<PlayerState>("PlayerState", created));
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

        private sealed class ObservedResourceScope : IDisposable
        {
            private readonly AnimationRuntimeBehaviour _runtime;

            public ObservedResourceScope(AnimationRuntimeBehaviour runtime)
            {
                _runtime = runtime;
            }

            public int DisposeCount { get; private set; }
            public bool RuntimeWasInitializedAtDispose { get; private set; }

            public void Dispose()
            {
                DisposeCount++;
                RuntimeWasInitializedAtDispose = _runtime != null && _runtime.IsInitialized;
            }
        }
    }

    public sealed class LifecycleTestActor : Actor
    {
        private ActorAnimationLifecycleAdapter _adapter;

        public ActorAnimationLifecycleStatus BeginStatus { get; private set; }
        public EndPlayReason EndReason { get; private set; }

        public void Bind(ActorAnimationLifecycleAdapter adapter)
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
