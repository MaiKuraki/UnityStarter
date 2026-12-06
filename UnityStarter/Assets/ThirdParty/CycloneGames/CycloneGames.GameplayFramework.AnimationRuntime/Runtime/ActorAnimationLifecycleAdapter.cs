using System;
using System.Runtime.ExceptionServices;
using CycloneGames.AnimationRuntime;
using CycloneGames.GameplayFramework.Runtime;
using CycloneGames.Logging;
using UnityEngine;

namespace CycloneGames.GameplayFramework.AnimationRuntime
{
    /// <summary>
    /// Explicit Actor lifecycle bridge for one AnimationRuntimeBehaviour. The owning Actor subclass calls
    /// <see cref="BeginPlay"/> from BeginPlay and <see cref="EndPlay"/> from EndPlay or OnWorldUnbound.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ActorAnimationLifecycleAdapter : MonoBehaviour
    {
        private static readonly LogChannel Log = ActorAnimationRuntimeLog.Channel;

        [SerializeField] private Actor _actor;
        [SerializeField] private AnimationRuntimeBehaviour _runtime;

        private IDisposable _ownedResourceScope;
        private ActorAnimationLifecycleStatus _status = ActorAnimationLifecycleStatus.Idle;
        private bool _bound;
        private bool _playing;
        private bool _ended;
        private bool _destroyed;

        public ActorAnimationLifecycleStatus Status => _status;
        public Actor Actor => _actor;
        public AnimationRuntimeBehaviour Runtime => _runtime;

        /// <summary>
        /// Transfers ownership of one optional resource scope to this adapter. The scope is disposed after Runtime
        /// playback and native cache cleanup. Bind must run before BeginPlay and at most once.
        /// </summary>
        public void Bind(Actor actor, AnimationRuntimeBehaviour runtime, IDisposable ownedResourceScope = null)
        {
            if (_bound)
            {
                throw new InvalidOperationException("ActorAnimationLifecycleAdapter is already bound.");
            }

            _actor = actor != null ? actor : throw new ArgumentNullException(nameof(actor));
            _runtime = runtime != null ? runtime : throw new ArgumentNullException(nameof(runtime));
            _ownedResourceScope = ownedResourceScope;
            _bound = true;
        }

        /// <summary>Initializes the Runtime exactly once after the Actor has entered a live World.</summary>
        public ActorAnimationLifecycleStatus BeginPlay()
        {
            if (_destroyed)
            {
                return _status = ActorAnimationLifecycleStatus.Disposed;
            }

            if (_ended)
            {
                return _status = ActorAnimationLifecycleStatus.Ended;
            }

            if (_playing)
            {
                return _status = ActorAnimationLifecycleStatus.AlreadyPlaying;
            }

            if (!_bound)
            {
                _actor = _actor != null ? _actor : GetComponent<Actor>();
                _runtime = _runtime != null ? _runtime : GetComponent<AnimationRuntimeBehaviour>();
                _bound = _actor != null && _runtime != null;
            }

            if (_actor == null)
            {
                return _status = ActorAnimationLifecycleStatus.MissingActor;
            }

            if (_runtime == null)
            {
                return _status = ActorAnimationLifecycleStatus.MissingRuntime;
            }

            World world;
            try
            {
                world = _actor.World;
            }
            catch (InvalidOperationException)
            {
                return _status = ActorAnimationLifecycleStatus.ActorNotInWorld;
            }

            if (world == null)
            {
                return _status = ActorAnimationLifecycleStatus.ActorNotInWorld;
            }

            try
            {
                world.AssertOwnerThread();
            }
            catch (InvalidOperationException)
            {
                return _status = ActorAnimationLifecycleStatus.WrongOwnerThread;
            }

            _runtime.Initialize();
            if (!_runtime.IsInitialized)
            {
                return _status = ActorAnimationLifecycleStatus.RuntimeInitializationFailed;
            }

            _playing = true;
            return _status = ActorAnimationLifecycleStatus.Success;
        }

        /// <summary>Stops Runtime playback before releasing the owned resource scope. Safe to call repeatedly.</summary>
        public void EndPlay(EndPlayReason reason)
        {
            ShutdownRuntime();
        }

        public void Dispose()
        {
            ShutdownRuntime();
        }

        private void OnDestroy()
        {
            try
            {
                ShutdownRuntime();
            }
            catch (Exception exception)
            {
                Log.Error(exception, "Actor animation cleanup failed during component destruction.");
            }
            finally
            {
                _destroyed = true;
                _status = ActorAnimationLifecycleStatus.Disposed;
            }
        }

        private void ShutdownRuntime()
        {
            if (_ended)
            {
                return;
            }

            _ended = true;
            _playing = false;
            Exception failure = null;

            if (_runtime != null)
            {
                try
                {
                    _runtime.Shutdown();
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
            }

            IDisposable scope = _ownedResourceScope;
            _ownedResourceScope = null;
            if (scope != null)
            {
                try
                {
                    scope.Dispose();
                }
                catch (Exception exception)
                {
                    failure ??= exception;
                }
            }

            _status = ActorAnimationLifecycleStatus.Ended;
            if (failure != null)
            {
                ExceptionDispatchInfo.Capture(failure).Throw();
            }
        }
    }
}
