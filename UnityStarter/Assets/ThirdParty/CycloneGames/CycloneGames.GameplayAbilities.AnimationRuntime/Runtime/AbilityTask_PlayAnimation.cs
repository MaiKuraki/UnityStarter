using System;
using CycloneGames.AnimationRuntime;
using CycloneGames.AnimationRuntime.Core;
using CycloneGames.GameplayAbilities.Runtime;

namespace CycloneGames.GameplayAbilities.AnimationRuntime
{
    /// <summary>
    /// Prediction-aware task that owns one AnimationRuntime playback intent. Graph evaluation remains the host's
    /// responsibility; this task only enqueues begin/end commands and never commits a frame.
    /// </summary>
    public sealed class AbilityTask_PlayAnimation : AbilityTask
    {
        private IAbilityAnimationPresenter _presenter;
        private AnimationClipRequest _request;
        private AnimationFade _cancelFade;
        private AnimationPlaybackResult _beginResult;
        private AnimationOperationStatus _endStatus;
        private bool _hasPlayback;

        public AnimationPlaybackResult BeginResult => _beginResult;
        public AnimationOperationStatus EndStatus => _endStatus;
        public bool HasPlayback => _hasPlayback;

        public static AbilityTask_PlayAnimation CreateTask(
            GameplayAbility ability,
            IAbilityAnimationPresenter presenter,
            in AnimationClipRequest request)
        {
            return CreateTask(ability, presenter, in request, default);
        }

        public static AbilityTask_PlayAnimation CreateTask(
            GameplayAbility ability,
            IAbilityAnimationPresenter presenter,
            in AnimationClipRequest request,
            in AnimationFade cancelFade)
        {
            if (ability == null)
            {
                throw new ArgumentNullException(nameof(ability));
            }

            if (presenter == null)
            {
                throw new ArgumentNullException(nameof(presenter));
            }

            AbilityTask_PlayAnimation task = ability.CreateAbilityTask<AbilityTask_PlayAnimation>();
            task._presenter = presenter;
            task._request = request;
            task._cancelFade = cancelFade;
            task.Activate();
            return task;
        }

        public override void InitTask(GameplayAbility ability)
        {
            base.InitTask(ability);
            _presenter = null;
            _request = default;
            _cancelFade = default;
            _beginResult = default;
            _endStatus = default;
            _hasPlayback = false;
        }

        protected override void OnActivate()
        {
            _beginResult = _presenter != null
                ? _presenter.BeginPlayback(in _request)
                : new AnimationPlaybackResult(
                    AnimationOperationStatus.NotInitialized,
                    AnimationPlaybackHandle.Invalid);
            _hasPlayback = _beginResult.Succeeded;

            if (!_hasPlayback)
            {
                EndTask();
            }
        }

        public void StopPlayback(in AnimationFade fade)
        {
            ReleasePlayback(in fade);
        }

        public override void CancelTask()
        {
            try
            {
                ReleasePlayback(in _cancelFade);
            }
            finally
            {
                base.CancelTask();
            }
        }

        protected override void OnDestroy()
        {
            try
            {
                ReleasePlayback(in _cancelFade);
            }
            finally
            {
                _presenter = null;
                _request = default;
                _cancelFade = default;
                _hasPlayback = false;
                base.OnDestroy();
            }
        }

        private void ReleasePlayback(in AnimationFade fade)
        {
            if (!_hasPlayback)
            {
                return;
            }

            _hasPlayback = false;
            _endStatus = _presenter != null
                ? _presenter.EndPlayback(_request.Key, in fade)
                : AnimationOperationStatus.NotInitialized;
        }
    }
}
