using System;
using CycloneGames.AnimationRuntime.Networking;
using CycloneGames.GameplayFramework.AnimationRuntime;
using CycloneGames.GameplayFramework.Runtime;
using CycloneGames.Networking;
using UnityEngine;

namespace CycloneGames.GameplayFramework.AnimationRuntime.Networking
{
    public enum ActorAnimationNetworkLifecycleStatus : byte
    {
        Idle = 0,
        Success = 1,
        AlreadyPlaying = 2,
        AlreadyAtEpoch = 3,
        Ended = 4,
        NotPlaying = 5,
        MissingActor = 6,
        MissingRuntimeLifecycle = 7,
        MissingPresentation = 8,
        InvalidEpoch = 9,
        ActorNotInWorld = 10,
        WrongOwnerThread = 11,
        RuntimeLifecycleFailed = 12,
        Disposed = 13
    }

    /// <summary>
    /// Explicitly forwards Actor lifecycle and host-migration epoch changes to one network presentation controller.
    /// The product Actor subclass owns invocation order; this component adds no polling or observer.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ActorAnimationNetworkLifecycleAdapter : MonoBehaviour
    {
        [SerializeField] private Actor _actor;
        [SerializeField] private ActorAnimationLifecycleAdapter _runtimeLifecycle;

        private IAnimationNetworkPresentationControl _presentation;
        private AnimationNetworkEndpoint _endpoint;
        private INetConnection _peer;
        private uint _streamEpoch;
        private ActorAnimationNetworkLifecycleStatus _status = ActorAnimationNetworkLifecycleStatus.Idle;
        private bool _bound;
        private bool _playing;
        private bool _ended;
        private bool _destroyed;

        public ActorAnimationNetworkLifecycleStatus Status => _status;
        public Actor Actor => _actor;
        public uint StreamEpoch => _streamEpoch;

        public void Bind(
            Actor actor,
            ActorAnimationLifecycleAdapter runtimeLifecycle,
            IAnimationNetworkPresentationControl presentation,
            AnimationNetworkEndpoint endpoint = null,
            INetConnection peer = null,
            uint streamEpoch = 1u)
        {
            if (_bound)
                throw new InvalidOperationException("ActorAnimationNetworkLifecycleAdapter is already bound.");
            if (actor == null)
                throw new ArgumentNullException(nameof(actor));
            if (runtimeLifecycle == null)
                throw new ArgumentNullException(nameof(runtimeLifecycle));
            if (presentation == null)
                throw new ArgumentNullException(nameof(presentation));
            if (streamEpoch == 0u)
                throw new ArgumentOutOfRangeException(nameof(streamEpoch));

            _actor = actor;
            _runtimeLifecycle = runtimeLifecycle;
            _presentation = presentation;
            _endpoint = endpoint;
            _peer = peer;
            _streamEpoch = streamEpoch;
            _bound = true;
        }

        public ActorAnimationNetworkLifecycleStatus BeginPlay()
        {
            if (_destroyed)
                return _status = ActorAnimationNetworkLifecycleStatus.Disposed;
            if (_ended)
                return _status = ActorAnimationNetworkLifecycleStatus.Ended;
            if (_playing)
                return _status = ActorAnimationNetworkLifecycleStatus.AlreadyPlaying;
            EnsureBound();
            if (_actor == null)
                return _status = ActorAnimationNetworkLifecycleStatus.MissingActor;
            if (_runtimeLifecycle == null)
                return _status = ActorAnimationNetworkLifecycleStatus.MissingRuntimeLifecycle;
            if (_presentation == null)
                return _status = ActorAnimationNetworkLifecycleStatus.MissingPresentation;
            if (_streamEpoch == 0u)
                return _status = ActorAnimationNetworkLifecycleStatus.InvalidEpoch;
            if (!TryAssertWorldOwner())
                return _status;

            ActorAnimationLifecycleStatus runtimeStatus = _runtimeLifecycle.BeginPlay();
            if (runtimeStatus != ActorAnimationLifecycleStatus.Success)
            {
                if (runtimeStatus == ActorAnimationLifecycleStatus.ActorNotInWorld)
                    return _status = ActorAnimationNetworkLifecycleStatus.ActorNotInWorld;
                if (runtimeStatus == ActorAnimationLifecycleStatus.WrongOwnerThread)
                    return _status = ActorAnimationNetworkLifecycleStatus.WrongOwnerThread;
                return _status = ActorAnimationNetworkLifecycleStatus.RuntimeLifecycleFailed;
            }

            _presentation.ResetEpoch(_streamEpoch);
            _playing = true;
            return _status = ActorAnimationNetworkLifecycleStatus.Success;
        }

        public ActorAnimationNetworkLifecycleStatus ApplyAuthorityEpoch(uint streamEpoch)
        {
            if (_destroyed)
                return _status = ActorAnimationNetworkLifecycleStatus.Disposed;
            if (_ended)
                return _status = ActorAnimationNetworkLifecycleStatus.Ended;
            if (!_playing)
                return _status = ActorAnimationNetworkLifecycleStatus.NotPlaying;
            if (streamEpoch == 0u)
                return _status = ActorAnimationNetworkLifecycleStatus.InvalidEpoch;
            if (streamEpoch == _streamEpoch)
                return _status = ActorAnimationNetworkLifecycleStatus.AlreadyAtEpoch;
            if (!TryAssertWorldOwner())
                return _status;

            _endpoint?.ForgetPeer(_peer);
            _presentation.ResetEpoch(streamEpoch);
            _streamEpoch = streamEpoch;
            return _status = ActorAnimationNetworkLifecycleStatus.Success;
        }

        public void EndPlay(EndPlayReason reason)
        {
            if (_ended)
                return;
            _ended = true;
            _playing = false;
            Exception failure = null;

            try
            {
                _presentation?.Stop();
            }
            catch (Exception exception)
            {
                failure = exception;
            }

            try
            {
                _endpoint?.ForgetPeer(_peer);
            }
            catch (Exception exception)
            {
                failure ??= exception;
            }

            try
            {
                _runtimeLifecycle?.EndPlay(reason);
            }
            catch (Exception exception)
            {
                failure ??= exception;
            }

            _status = ActorAnimationNetworkLifecycleStatus.Ended;
            if (failure != null)
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        }

        public void Dispose()
        {
            EndPlay(EndPlayReason.Destroyed);
        }

        private void OnDestroy()
        {
            if (_destroyed)
                return;
            try
            {
                EndPlay(EndPlayReason.Destroyed);
            }
            finally
            {
                _destroyed = true;
                _status = ActorAnimationNetworkLifecycleStatus.Disposed;
            }
        }

        private void EnsureBound()
        {
            if (_bound)
                return;
            _actor = _actor != null ? _actor : GetComponent<Actor>();
            _runtimeLifecycle = _runtimeLifecycle != null
                ? _runtimeLifecycle
                : GetComponent<ActorAnimationLifecycleAdapter>();
            _bound = _actor != null || _runtimeLifecycle != null;
        }

        private bool TryAssertWorldOwner()
        {
            World world;
            try
            {
                world = _actor.World;
            }
            catch (InvalidOperationException)
            {
                _status = ActorAnimationNetworkLifecycleStatus.ActorNotInWorld;
                return false;
            }
            if (world == null)
            {
                _status = ActorAnimationNetworkLifecycleStatus.ActorNotInWorld;
                return false;
            }

            try
            {
                world.AssertOwnerThread();
                return true;
            }
            catch (InvalidOperationException)
            {
                _status = ActorAnimationNetworkLifecycleStatus.WrongOwnerThread;
                return false;
            }
        }
    }
}
