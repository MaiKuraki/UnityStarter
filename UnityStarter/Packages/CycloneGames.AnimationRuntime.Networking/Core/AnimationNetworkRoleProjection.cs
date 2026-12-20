using System;

namespace CycloneGames.AnimationRuntime.Networking
{
    public enum AnimationNetworkRole : byte
    {
        Invalid = 0,
        Authority = 1,
        OwnerPredicted = 2,
        RemoteReplica = 3,
        DedicatedServer = 4
    }

    public enum AnimationNetworkProjectionStatus : byte
    {
        Invalid = 0,
        Accepted = 1,
        Stopped = 2,
        Duplicate = 3,
        OutOfOrder = 4,
        StaleEpoch = 5,
        UnknownDefinition = 6,
        GenerationConflict = 7
    }

    /// <summary>Configuration for how one role turns authority or prediction intent into presentation.</summary>
    public readonly struct AnimationNetworkProjectionPolicy
    {
        public readonly bool Present;
        public readonly bool AllowRootMotion;
        public readonly bool AllowGameplayEvents;
        public readonly bool AcceptPrediction;

        public AnimationNetworkProjectionPolicy(
            bool present,
            bool allowRootMotion,
            bool allowGameplayEvents,
            bool acceptPrediction)
        {
            Present = present;
            AllowRootMotion = allowRootMotion;
            AllowGameplayEvents = allowGameplayEvents;
            AcceptPrediction = acceptPrediction;
        }

        public static AnimationNetworkProjectionPolicy DefaultFor(AnimationNetworkRole role)
        {
            switch (role)
            {
                case AnimationNetworkRole.Authority:
                    return new AnimationNetworkProjectionPolicy(true, true, true, false);
                case AnimationNetworkRole.OwnerPredicted:
                    return new AnimationNetworkProjectionPolicy(true, true, false, true);
                case AnimationNetworkRole.RemoteReplica:
                    return new AnimationNetworkProjectionPolicy(true, false, false, false);
                case AnimationNetworkRole.DedicatedServer:
                    return new AnimationNetworkProjectionPolicy(false, false, false, false);
                default:
                    return default;
            }
        }
    }

    /// <summary>Role-filtered presentation result for the locally resolved definition and authoritative time.</summary>
    public readonly struct AnimationNetworkProjectedIntent
    {
        internal AnimationNetworkProjectedIntent(
            in AnimationNetworkIntent intent,
            bool shouldPresent,
            bool isActive,
            bool allowRootMotion,
            bool dispatchEvents,
            bool isPredicted,
            bool isAuthority)
        {
            Intent = intent;
            ShouldPresent = shouldPresent && isActive;
            IsActive = isActive;
            AllowRootMotion = allowRootMotion;
            DispatchEvents = dispatchEvents;
            IsPredicted = isPredicted;
            IsAuthority = isAuthority;
        }

        public AnimationNetworkIntent Intent { get; }
        public bool ShouldPresent { get; }
        public bool IsActive { get; }
        public bool AllowRootMotion { get; }
        public bool DispatchEvents { get; }
        public bool IsPredicted { get; }
        public bool IsAuthority { get; }
    }

    /// <summary>
    /// Owner-thread projection state for one actor. Work is bounded by one catalog lookup and O(1) generation checks;
    /// no collection, lock, callback or managed allocation is used by <see cref="Apply"/>.
    /// </summary>
    public sealed class AnimationNetworkRoleProjection
    {
        private readonly AnimationNetworkContentCatalog _catalog;
        private readonly AnimationNetworkProjectionPolicy _policy;
        private AnimationNetworkIntent _currentIntent;
        private uint _currentEpoch;
        private uint _currentGeneration;
        private bool _active;

        public AnimationNetworkRoleProjection(
            AnimationNetworkContentCatalog catalog,
            AnimationNetworkRole role,
            AnimationNetworkProjectionPolicy? policy = null)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            if (role < AnimationNetworkRole.Authority || role > AnimationNetworkRole.DedicatedServer)
                throw new ArgumentOutOfRangeException(nameof(role));

            Role = role;
            _policy = policy ?? AnimationNetworkProjectionPolicy.DefaultFor(role);
        }

        public AnimationNetworkRole Role { get; }
        public uint CurrentEpoch => _currentEpoch;
        public uint CurrentGeneration => _currentGeneration;
        public AnimationNetworkIntent CurrentIntent => _currentIntent;
        public bool IsActive => _active;

        public void ResetEpoch(uint streamEpoch)
        {
            if (streamEpoch == 0u)
                throw new ArgumentOutOfRangeException(nameof(streamEpoch));

            _currentEpoch = streamEpoch;
            _currentGeneration = 0u;
            _currentIntent = default;
            _active = false;
        }

        public AnimationNetworkProjectionStatus Apply(
            in AnimationNetworkIntent intent,
            out AnimationNetworkProjectedIntent projection)
        {
            projection = default;
            if (AnimationNetworkMessageValidator.Validate(in intent) !=
                AnimationNetworkMessageValidationResult.Valid)
            {
                return AnimationNetworkProjectionStatus.Invalid;
            }
            if ((intent.Flags & AnimationNetworkIntentFlags.Predicted) != 0 &&
                !_policy.AcceptPrediction)
            {
                return AnimationNetworkProjectionStatus.Invalid;
            }
            if (_currentEpoch != 0u && intent.StreamEpoch != _currentEpoch)
                return AnimationNetworkProjectionStatus.StaleEpoch;

            if (intent.Operation != AnimationNetworkIntentOperation.Stop &&
                !_catalog.TryGet(intent.DefinitionId, out _))
            {
                return AnimationNetworkProjectionStatus.UnknownDefinition;
            }

            if (_currentGeneration != 0u)
            {
                if (intent.IntentGeneration == _currentGeneration)
                {
                    if (intent == _currentIntent)
                    {
                        projection = BuildProjection(in _currentIntent, false);
                        return AnimationNetworkProjectionStatus.Duplicate;
                    }

                    return AnimationNetworkProjectionStatus.GenerationConflict;
                }

                if (!IsGenerationAfter(intent.IntentGeneration, _currentGeneration))
                    return AnimationNetworkProjectionStatus.OutOfOrder;
            }

            _currentEpoch = intent.StreamEpoch;
            _currentGeneration = intent.IntentGeneration;
            _currentIntent = intent;
            _active = intent.Operation != AnimationNetworkIntentOperation.Stop;
            projection = BuildProjection(in intent);
            return _active
                ? AnimationNetworkProjectionStatus.Accepted
                : AnimationNetworkProjectionStatus.Stopped;
        }

        private AnimationNetworkProjectedIntent BuildProjection(
            in AnimationNetworkIntent intent,
            bool emitPresentation = true)
        {
            bool active = intent.Operation != AnimationNetworkIntentOperation.Stop;
            bool resync = intent.Operation == AnimationNetworkIntentOperation.Resync;
            bool predicted = (intent.Flags & AnimationNetworkIntentFlags.Predicted) != 0;
            bool rootMotionDisabled = (intent.Flags & AnimationNetworkIntentFlags.RootMotionDisabled) != 0;
            bool eventsSuppressed = (intent.Flags & AnimationNetworkIntentFlags.EventsSuppressed) != 0;
            return new AnimationNetworkProjectedIntent(
                in intent,
                emitPresentation && _policy.Present,
                active,
                _policy.AllowRootMotion && !rootMotionDisabled,
                _policy.AllowGameplayEvents && !eventsSuppressed && !resync,
                predicted,
                Role == AnimationNetworkRole.Authority);
        }

        private static bool IsGenerationAfter(uint candidate, uint current)
        {
            return unchecked((int)(candidate - current)) > 0;
        }
    }
}
