using CycloneGames.AnimationRuntime;
using CycloneGames.AnimationRuntime.Core;
using CycloneGames.GameplayAbilities.Core;
using CycloneGames.GameplayAbilities.Runtime;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CycloneGames.GameplayAbilities.AnimationRuntime.Tests
{
    public sealed class AbilityTaskPlayAnimationPlayModeTests
    {
        [Test]
        public void PredictionCommitPreservesOneGraphPlaybackAndCancelReleasesIt()
        {
            var actor = new GameObject("AbilityAnimationActor");
            AnimationClip clip = null;
            AnimationRuntimeGraph graph = null;
            GASRuntimeContext context = null;
            AbilitySystemComponent asc = null;
            GameplayAbilitySpec spec = default;
            try
            {
                Animator animator = actor.AddComponent<Animator>();
                clip = new AnimationClip { name = "AbilityAnimation" };
                clip.SetCurve(
                    string.Empty,
                    typeof(Transform),
                    "localPosition.x",
                    new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, 1f)));
                graph = new AnimationRuntimeGraph(
                    animator,
                    new[] { AnimationLayerDescriptor.Default },
                    diagnostics: null,
                    timePolicy: AnimationTimePolicy.External,
                    dispatchClipEvents: false);
                var presenter = new AnimationRuntimeAbilityPresenter(graph);
                context = new GASRuntimeContext(GASRuntimeAuthorityMode.Replica);
                asc = new AbilitySystemComponent(context, GASAbilitySystemRuntimeOptions.RuntimeOnly);
                var ability = new StreamingAnimationAbility(
                    presenter,
                    new AnimationClipRequest(301, 0, 0, clip, 0d, 1f),
                    default);
                spec = asc.GrantAbility(ability);
                ability = (StreamingAnimationAbility)spec.GetPrimaryInstance();

                Assert.That(asc.TryActivatePredictedAbility(spec, out GASPredictionKey key), Is.True);
                graph.Commit(new AnimationTick(0d, 0d, 1L, AnimationTimeSource.External));
                Assert.That(graph.GetStats().ActivePlaybacks, Is.EqualTo(1));

                Assert.That(asc.CommitPredictionWindow(key), Is.True);
                graph.Commit(new AnimationTick(0.1d, 0.1d, 2L, AnimationTimeSource.External));
                Assert.That(graph.GetStats().ActivePlaybacks, Is.EqualTo(1));
                Assert.That(ability.Task.PredictionKey.IsValid, Is.False);

                ability.Task.CancelTask();
                graph.Commit(new AnimationTick(0.2d, 0.2d, 3L, AnimationTimeSource.External));
                Assert.That(graph.GetStats().ActivePlaybacks, Is.Zero);
                Assert.That(ability.Task.HasPlayback, Is.False);
            }
            finally
            {
                if (asc != null)
                {
                    if (spec.IsActive)
                    {
                        asc.TryCancelAbility(spec);
                    }

                    asc.ClearAbility(spec);
                    asc.Dispose();
                }

                context?.Dispose();
                graph?.Dispose();
                if (clip != null)
                {
                    Object.DestroyImmediate(clip);
                }

                Object.DestroyImmediate(actor);
            }
        }

        [Test]
        public void CancellationFadeKeepsPlaybackUntilTheRampCompletes()
        {
            var actor = new GameObject("AbilityAnimationFadeActor");
            AnimationClip clip = null;
            AnimationRuntimeGraph graph = null;
            GASRuntimeContext context = null;
            AbilitySystemComponent asc = null;
            GameplayAbilitySpec spec = default;
            try
            {
                Animator animator = actor.AddComponent<Animator>();
                clip = new AnimationClip { name = "AbilityFadeAnimation" };
                clip.SetCurve(
                    string.Empty,
                    typeof(Transform),
                    "localPosition.x",
                    new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, 1f)));
                graph = new AnimationRuntimeGraph(
                    animator,
                    new[] { AnimationLayerDescriptor.Default },
                    diagnostics: null,
                    timePolicy: AnimationTimePolicy.External,
                    dispatchClipEvents: false);
                var presenter = new AnimationRuntimeAbilityPresenter(graph);
                context = new GASRuntimeContext(GASRuntimeAuthorityMode.Replica);
                asc = new AbilitySystemComponent(context, GASAbilitySystemRuntimeOptions.RuntimeOnly);
                var ability = new StreamingAnimationAbility(
                    presenter,
                    new AnimationClipRequest(302, 0, 0, clip, 0d, 1f),
                    new AnimationFade(0.1f, 0f, 0d));
                spec = asc.GrantAbility(ability);
                ability = (StreamingAnimationAbility)spec.GetPrimaryInstance();

                Assert.That(asc.TryActivatePredictedAbility(spec, out _), Is.True);
                graph.Commit(new AnimationTick(0d, 0d, 1L, AnimationTimeSource.External));
                Assert.That(graph.GetStats().ActivePlaybacks, Is.EqualTo(1));

                ability.Task.CancelTask();
                graph.Commit(new AnimationTick(0.05d, 0.05d, 2L, AnimationTimeSource.External));
                Assert.That(graph.GetStats().ActivePlaybacks, Is.EqualTo(1));

                graph.Commit(new AnimationTick(0.25d, 0.25d, 3L, AnimationTimeSource.External));
                Assert.That(graph.GetStats().ActivePlaybacks, Is.EqualTo(1));
                graph.Commit(new AnimationTick(0.3d, 0.3d, 4L, AnimationTimeSource.External));
                Assert.That(graph.GetStats().ActivePlaybacks, Is.Zero);
                Assert.That(ability.Task.EndStatus, Is.EqualTo(AnimationOperationStatus.Success));
            }
            finally
            {
                if (asc != null)
                {
                    if (spec.IsActive)
                    {
                        asc.TryCancelAbility(spec);
                    }

                    asc.ClearAbility(spec);
                    asc.Dispose();
                }

                context?.Dispose();
                graph?.Dispose();
                if (clip != null)
                {
                    Object.DestroyImmediate(clip);
                }

                Object.DestroyImmediate(actor);
            }
        }

        private sealed class StreamingAnimationAbility : GameplayAbility
        {
            private readonly IAbilityAnimationPresenter _presenter;
            private readonly AnimationClipRequest _request;
            private readonly AnimationFade _cancelFade;

            public StreamingAnimationAbility(
                IAbilityAnimationPresenter presenter,
                in AnimationClipRequest request,
                in AnimationFade cancelFade)
            {
                _presenter = presenter;
                _request = request;
                _cancelFade = cancelFade;
                Initialize(
                    nameof(StreamingAnimationAbility),
                    EGameplayAbilityInstancingPolicy.InstancedPerActor,
                    EAbilityExecutionPolicy.LocalPredicted,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null);
            }

            public AbilityTask_PlayAnimation Task { get; private set; }

            public override GameplayAbility CreateRuntimeInstance()
            {
                return new StreamingAnimationAbility(_presenter, in _request, in _cancelFade);
            }

            public override void ActivateAbility(
                GameplayAbilityActorInfo actorInfo,
                GameplayAbilitySpec spec,
                GameplayAbilityActivationInfo activationInfo)
            {
                Task = AbilityTask_PlayAnimation.CreateTask(
                    this,
                    _presenter,
                    in _request,
                    in _cancelFade);
            }
        }
    }
}
