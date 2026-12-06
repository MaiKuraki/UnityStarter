using System;
using System.Collections.Generic;
using CycloneGames.Choreography.Core;
using CycloneGames.GameplayAbilities.Core;
using CycloneGames.GameplayAbilities.Runtime;
using NUnit.Framework;

namespace CycloneGames.GameplayAbilities.Choreography.Tests
{
    public sealed class AbilityTaskPlayChoreographyTests
    {
        [Test]
        public void PredictionCommitDoesNotRestartAndRepeatedCancelStopsOnce()
        {
            ChoreographyScheduler scheduler = CreateScheduler();
            GASRuntimeContext context = new GASRuntimeContext(GASRuntimeAuthorityMode.Replica);
            var asc = new AbilitySystemComponent(context, GASAbilitySystemRuntimeOptions.RuntimeOnly);
            var ability = new ChoreographyAbility(scheduler, new EmptyAsset());
            GameplayAbilitySpec spec = asc.GrantAbility(ability);
            ability = (ChoreographyAbility)spec.GetPrimaryInstance();
            try
            {
                Assert.That(asc.TryActivatePredictedAbility(spec, out GASPredictionKey key), Is.True);
                Assert.That(ability.Task.PredictionKey, Is.EqualTo(key));
                int instanceId = ability.Task.InstanceId;
                Assert.That(instanceId, Is.GreaterThan(0));
                Assert.That(scheduler.ActiveCount, Is.EqualTo(1));

                Assert.That(asc.CommitPredictionWindow(key), Is.True);
                Assert.That(ability.Task.InstanceId, Is.EqualTo(instanceId));
                Assert.That(scheduler.ActiveCount, Is.EqualTo(1));

                ability.Task.CancelTask();
                ability.Task.CancelTask();
                Assert.That(ability.InterruptedCount, Is.EqualTo(1));
                scheduler.Tick(0d);
                Assert.That(scheduler.ActiveCount, Is.Zero);
            }
            finally
            {
                asc.ClearAbility(spec);
                asc.Dispose();
                context.Dispose();
            }
        }

        [Test]
        public void ThrowingInterruptedCallbackStillTerminatesTheTask()
        {
            ChoreographyScheduler scheduler = CreateScheduler();
            GASRuntimeContext context = new GASRuntimeContext(GASRuntimeAuthorityMode.Replica);
            var asc = new AbilitySystemComponent(context, GASAbilitySystemRuntimeOptions.RuntimeOnly);
            var ability = new ChoreographyAbility(scheduler, new EmptyAsset());
            GameplayAbilitySpec spec = asc.GrantAbility(ability);
            ability = (ChoreographyAbility)spec.GetPrimaryInstance();
            try
            {
                Assert.That(asc.TryActivatePredictedAbility(spec, out _), Is.True);
                ability.Task.OnInterrupted = () => throw new InvalidOperationException("callback failure");

                Assert.DoesNotThrow(ability.Task.CancelTask);
                Assert.That(ability.Task.IsActive, Is.False);
                scheduler.Tick(0d);
                Assert.That(scheduler.ActiveCount, Is.Zero);
            }
            finally
            {
                asc.ClearAbility(spec);
                asc.Dispose();
                context.Dispose();
            }
        }

        private static ChoreographyScheduler CreateScheduler()
        {
            return new ChoreographyScheduler(new EmptyProviderSet());
        }

        private sealed class ChoreographyAbility : GameplayAbility
        {
            private readonly ChoreographyScheduler _scheduler;
            private readonly IChoreographyAsset _asset;

            public ChoreographyAbility(
                ChoreographyScheduler scheduler,
                IChoreographyAsset asset)
            {
                _scheduler = scheduler;
                _asset = asset;
                Initialize(
                    nameof(ChoreographyAbility),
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

            public AbilityTask_PlayChoreography Task { get; private set; }
            public int InterruptedCount { get; private set; }

            public override GameplayAbility CreateRuntimeInstance()
            {
                return new ChoreographyAbility(_scheduler, _asset);
            }

            public override void ActivateAbility(
                GameplayAbilityActorInfo actorInfo,
                GameplayAbilitySpec spec,
                GameplayAbilityActivationInfo activationInfo)
            {
                Task = AbilityTask_PlayChoreography.PlayChoreography(
                    this,
                    _scheduler,
                    _asset,
                    new ChoreographyPlayRequest(channel: 1));
                Task.OnInterrupted = () => InterruptedCount++;
                Task.Activate();
            }
        }

        private sealed class EmptyProviderSet : IChoreographyProviderSet
        {
            public IAnimationProvider Animation => null;
            public IAudioProvider Audio => null;
            public IVfxProvider Vfx => null;
            public IResourceProvider Resources => null;
        }

        private sealed class EmptyAsset : IChoreographyAsset
        {
            private static readonly ChoreographySection[] EmptySections =
                Array.Empty<ChoreographySection>();

            public string Id => "Empty";
            public double TotalDuration => 0d;
            public IReadOnlyList<ChoreographySection> Sections => EmptySections;

            public int CollectResourceReferences(List<ChoreographyResourceReference> results)
            {
                return 0;
            }
        }
    }
}
