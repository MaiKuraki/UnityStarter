using System;
using CycloneGames.Choreography.Core;
using CycloneGames.GameplayAbilities.Runtime;
using CycloneGames.GameplayTags.Core;
using CycloneGames.Logging;

namespace CycloneGames.GameplayAbilities.Choreography
{
    /// <summary>
    /// Plays one ChoreographyScheduler instance for an ability and optionally bridges timeline events to
    /// GameplayEvents on the owning AbilitySystemComponent.
    /// </summary>
    public sealed class AbilityTask_PlayChoreography : AbilityTask
    {
        private static readonly LogChannel Log = GameplayAbilitiesChoreographyLog.Channel;

        public Action OnCompleted;
        public Action OnInterrupted;
        public Action<ChoreographyEventInvocation> OnChoreographyEvent;

        private ChoreographyScheduler _scheduler;
        private IChoreographyAsset _asset;
        private ChoreographyPlayRequest _request;
        private Func<string, GameplayTag> _eventTagResolver;
        private int _instanceId = ChoreographyScheduler.InvalidInstanceId;

        public int InstanceId => _instanceId;
        public bool HasInstance => _instanceId != ChoreographyScheduler.InvalidInstanceId;

        public static AbilityTask_PlayChoreography PlayChoreography(
            GameplayAbility ability,
            ChoreographyScheduler scheduler,
            IChoreographyAsset asset,
            ChoreographyPlayRequest request,
            Func<string, GameplayTag> eventTagResolver = null)
        {
            if (ability == null)
            {
                throw new ArgumentNullException(nameof(ability));
            }

            AbilityTask_PlayChoreography task =
                ability.CreateAbilityTask<AbilityTask_PlayChoreography>();
            task._scheduler = scheduler;
            task._asset = asset;
            task._request = request;
            task._eventTagResolver = eventTagResolver;
            return task;
        }

        public override void InitTask(GameplayAbility ability)
        {
            base.InitTask(ability);
            _scheduler = null;
            _asset = null;
            _request = default;
            _eventTagResolver = null;
            _instanceId = ChoreographyScheduler.InvalidInstanceId;
        }

        protected override void OnActivate()
        {
            if (_scheduler == null || _asset == null || Ability?.AbilitySystemComponent == null)
            {
                Log.Warning(
                    "AbilityTask_PlayChoreography requires a scheduler, asset and owning AbilitySystemComponent.");
                EndTask();
                return;
            }

            _scheduler.EventRaised += HandleChoreographyEvent;
            _scheduler.InstanceEnded += HandleInstanceEnded;
            _instanceId = _scheduler.Play(_asset, _request);
            if (!HasInstance)
            {
                EndTask();
            }
        }

        public override void CancelTask()
        {
            int instanceId = _instanceId;
            _instanceId = ChoreographyScheduler.InvalidInstanceId;
            if (_scheduler != null && instanceId != ChoreographyScheduler.InvalidInstanceId)
            {
                _scheduler.Stop(instanceId);
            }

            try
            {
                OnInterrupted?.Invoke();
            }
            catch (Exception exception)
            {
                Log.Error(exception, "A choreography interruption callback failed.");
            }
            finally
            {
                base.CancelTask();
            }
        }

        protected override void OnDestroy()
        {
            if (_scheduler != null)
            {
                _scheduler.EventRaised -= HandleChoreographyEvent;
                _scheduler.InstanceEnded -= HandleInstanceEnded;
            }

            OnCompleted = null;
            OnInterrupted = null;
            OnChoreographyEvent = null;
            _scheduler = null;
            _asset = null;
            _eventTagResolver = null;
            _instanceId = ChoreographyScheduler.InvalidInstanceId;
            base.OnDestroy();
        }

        private void HandleChoreographyEvent(ChoreographyEventInvocation invocation)
        {
            if (invocation.InstanceId != _instanceId || !IsActive)
            {
                return;
            }

            try
            {
                OnChoreographyEvent?.Invoke(invocation);
            }
            catch (Exception exception)
            {
                Log.Error(exception, "A choreography event callback failed.");
            }

            if (!IsActive || _eventTagResolver == null)
            {
                return;
            }

            GameplayTag tag = _eventTagResolver(invocation.Event.EventId);
            if (tag.IsNone)
            {
                return;
            }

            AbilitySystemComponent asc = Ability?.AbilitySystemComponent;
            if (asc == null)
            {
                return;
            }

            try
            {
                asc.HandleGameplayEvent(new GameplayEventData
                {
                    EventTag = tag,
                    Instigator = asc,
                    Target = asc,
                    EventMagnitude = invocation.Event.Magnitude,
                    OptionalObject = invocation.Event.StringPayload
                });
            }
            catch (Exception exception)
            {
                Log.Error(exception, "Forwarding a choreography event to the ability system failed.");
            }
        }

        private void HandleInstanceEnded(int instanceId)
        {
            if (instanceId != _instanceId || !IsActive)
            {
                return;
            }

            _instanceId = ChoreographyScheduler.InvalidInstanceId;
            try
            {
                OnCompleted?.Invoke();
            }
            catch (Exception exception)
            {
                Log.Error(exception, "A choreography completion callback failed.");
            }
            finally
            {
                EndTask();
            }
        }
    }
}
