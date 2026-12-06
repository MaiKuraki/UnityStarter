using System;
using CycloneGames.AnimationRuntime;
using CycloneGames.AnimationRuntime.Core;
using CycloneGames.GameplayAbilities.Core;
using CycloneGames.GameplayAbilities.Runtime;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CycloneGames.GameplayAbilities.AnimationRuntime.Tests
{
    public sealed class AbilityTaskPlayAnimationTests
    {
        [Test]
        public void PredictionCommitKeepsOneAnimationIntentUntilCancel()
        {
            var presenter = new CountingPresenter();
            GASRuntimeContext context = new GASRuntimeContext(GASRuntimeAuthorityMode.Replica);
            var asc = new AbilitySystemComponent(context, GASAbilitySystemRuntimeOptions.RuntimeOnly);
            AnimationClip clip = CreateClip();
            var ability = new AnimationTaskAbility(presenter, CreateRequest(clip));
            GameplayAbilitySpec spec = asc.GrantAbility(ability);
            ability = (AnimationTaskAbility)spec.GetPrimaryInstance();
            try
            {
                Assert.That(asc.TryActivatePredictedAbility(spec, out GASPredictionKey key), Is.True);
                Assert.That(key.IsValid, Is.True);
                Assert.That(ability.Task, Is.Not.Null);
                Assert.That(ability.Task.PredictionKey, Is.EqualTo(key));
                Assert.That(ability.Task.HasPlayback, Is.True);
                Assert.That(presenter.BeginCount, Is.EqualTo(1));

                Assert.That(asc.CommitPredictionWindow(key), Is.True);
                Assert.That(ability.Task.PredictionKey.IsValid, Is.False);
                Assert.That(ability.Task.IsActive, Is.True);
                Assert.That(ability.Task.HasPlayback, Is.True);
                Assert.That(presenter.BeginCount, Is.EqualTo(1));
                Assert.That(presenter.EndCount, Is.Zero);

                ability.Task.CancelTask();
                ability.Task.CancelTask();
                Assert.That(presenter.EndCount, Is.EqualTo(1));
            }
            finally
            {
                asc.ClearAbility(spec);
                asc.Dispose();
                context.Dispose();
                Object.DestroyImmediate(clip);
            }
        }

        [Test]
        public void PredictionRollbackCancelsAnimationExactlyOnce()
        {
            var presenter = new CountingPresenter();
            GASRuntimeContext context = new GASRuntimeContext(GASRuntimeAuthorityMode.Replica);
            var asc = new AbilitySystemComponent(context, GASAbilitySystemRuntimeOptions.RuntimeOnly);
            AnimationClip clip = CreateClip();
            var ability = new AnimationTaskAbility(presenter, CreateRequest(clip));
            GameplayAbilitySpec spec = asc.GrantAbility(ability);
            ability = (AnimationTaskAbility)spec.GetPrimaryInstance();
            try
            {
                Assert.That(asc.TryActivatePredictedAbility(spec, out GASPredictionKey key), Is.True);
                Assert.That(presenter.BeginCount, Is.EqualTo(1));

                Assert.That(asc.RollbackPredictionWindow(key), Is.True);
                Assert.That(ability.Task.IsCancelled, Is.True);
                Assert.That(ability.Task.HasPlayback, Is.False);
                Assert.That(presenter.EndCount, Is.EqualTo(1));

                ability.Task.CancelTask();
                Assert.That(presenter.EndCount, Is.EqualTo(1));
            }
            finally
            {
                asc.ClearAbility(spec);
                asc.Dispose();
                context.Dispose();
                Object.DestroyImmediate(clip);
            }
        }

        [Test]
        public void NullPresenterSupportsHeadlessPredictionWithoutGraph()
        {
            GASRuntimeContext context = new GASRuntimeContext(GASRuntimeAuthorityMode.Replica);
            var asc = new AbilitySystemComponent(context, GASAbilitySystemRuntimeOptions.RuntimeOnly);
            AnimationClip clip = CreateClip();
            var ability = new AnimationTaskAbility(NullAbilityAnimationPresenter.Instance, CreateRequest(clip));
            GameplayAbilitySpec spec = asc.GrantAbility(ability);
            ability = (AnimationTaskAbility)spec.GetPrimaryInstance();
            try
            {
                Assert.That(asc.TryActivatePredictedAbility(spec, out GASPredictionKey key), Is.True);
                Assert.That(ability.Task.BeginResult.Status, Is.EqualTo(AnimationOperationStatus.Success));
                Assert.That(ability.Task.HasPlayback, Is.True);
                Assert.That(asc.CommitPredictionWindow(key), Is.True);

                ability.Task.CancelTask();
                Assert.That(ability.Task.HasPlayback, Is.False);
                Assert.That(ability.Task.EndStatus, Is.EqualTo(AnimationOperationStatus.Success));
            }
            finally
            {
                asc.ClearAbility(spec);
                asc.Dispose();
                context.Dispose();
                Object.DestroyImmediate(clip);
            }
        }

        [Test]
        public void ThrowingEndPresenterStillTerminatesTaskAndReleasesOnce()
        {
            var presenter = new ThrowingEndPresenter();
            GASRuntimeContext context = new GASRuntimeContext(GASRuntimeAuthorityMode.Replica);
            var asc = new AbilitySystemComponent(context, GASAbilitySystemRuntimeOptions.RuntimeOnly);
            AnimationClip clip = CreateClip();
            var ability = new AnimationTaskAbility(presenter, CreateRequest(clip));
            GameplayAbilitySpec spec = asc.GrantAbility(ability);
            ability = (AnimationTaskAbility)spec.GetPrimaryInstance();
            try
            {
                Assert.That(asc.TryActivatePredictedAbility(spec, out GASPredictionKey key), Is.True);
                Assert.That(ability.Task.HasPlayback, Is.True);

                Assert.Throws<InvalidOperationException>(ability.Task.CancelTask);
                Assert.That(ability.Task.IsActive, Is.False);
                Assert.That(ability.Task.HasPlayback, Is.False);
                Assert.That(presenter.EndCount, Is.EqualTo(1));

                Assert.DoesNotThrow(ability.Task.CancelTask);
                Assert.That(presenter.EndCount, Is.EqualTo(1));
            }
            finally
            {
                asc.ClearAbility(spec);
                asc.Dispose();
                context.Dispose();
                Object.DestroyImmediate(clip);
            }
        }

        private static AnimationClip CreateClip()
        {
            return new AnimationClip { name = "AbilityAnimation" };
        }

        private static AnimationClipRequest CreateRequest(AnimationClip clip)
        {
            return new AnimationClipRequest(
                101,
                playbackChannel: 0,
                layer: 0,
                clip,
                localTime: 0d,
                weight: 1f);
        }

        private sealed class AnimationTaskAbility : GameplayAbility
        {
            private readonly IAbilityAnimationPresenter _presenter;
            private readonly AnimationClipRequest _request;

            public AnimationTaskAbility(
                IAbilityAnimationPresenter presenter,
                in AnimationClipRequest request)
            {
                _presenter = presenter;
                _request = request;
                Initialize(
                    nameof(AnimationTaskAbility),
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
                return new AnimationTaskAbility(_presenter, in _request);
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
                    new AnimationFade(0.1f, 0f, 0d));
            }
        }

        private sealed class CountingPresenter : IAbilityAnimationPresenter
        {
            public int BeginCount { get; private set; }
            public int EndCount { get; private set; }

            public AnimationPlaybackResult BeginPlayback(in AnimationClipRequest request)
            {
                BeginCount++;
                return new AnimationPlaybackResult(
                    AnimationOperationStatus.Success,
                    new AnimationPlaybackHandle(1, request.Layer, 0, 1u));
            }

            public AnimationOperationStatus EndPlayback(
                in AnimationPlaybackKey key,
                in AnimationFade fade)
            {
                EndCount++;
                return AnimationOperationStatus.Success;
            }
        }

        private sealed class ThrowingEndPresenter : IAbilityAnimationPresenter
        {
            public int EndCount { get; private set; }

            public AnimationPlaybackResult BeginPlayback(in AnimationClipRequest request)
            {
                return new AnimationPlaybackResult(
                    AnimationOperationStatus.Success,
                    new AnimationPlaybackHandle(1, request.Layer, 0, 1u));
            }

            public AnimationOperationStatus EndPlayback(
                in AnimationPlaybackKey key,
                in AnimationFade fade)
            {
                EndCount++;
                throw new InvalidOperationException("End failed.");
            }
        }
    }
}
