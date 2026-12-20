using System;
using CycloneGames.AnimationRuntime.Core;
using CycloneGames.Networking;

namespace CycloneGames.AnimationRuntime.Networking
{
    public enum AnimationNetworkIntentOperation : byte
    {
        Invalid = 0,
        Begin = 1,
        Update = 2,
        Stop = 3,
        Resync = 4
    }

    [Flags]
    public enum AnimationNetworkIntentFlags : byte
    {
        None = 0,
        Predicted = 1 << 0,
        RootMotionDisabled = 1 << 1,
        EventsSuppressed = 1 << 2,
        Resynchronization = 1 << 3,
        All = Predicted | RootMotionDisabled | EventsSuppressed | Resynchronization
    }

    public enum AnimationNetworkAcknowledgementStatus : byte
    {
        Invalid = 0,
        Accepted = 1,
        Rejected = 2,
        UnknownDefinition = 3,
        StaleEpoch = 4,
        GenerationConflict = 5,
        ResyncRequired = 6
    }

    [Flags]
    public enum AnimationNetworkAcknowledgementFlags : byte
    {
        None = 0,
        Authoritative = 1 << 0,
        Correction = 1 << 1,
        Resynchronization = 1 << 2,
        All = Authoritative | Correction | Resynchronization
    }

    public enum AnimationNetworkResyncReason : byte
    {
        Invalid = 0,
        MissingIntent = 1,
        EpochMismatch = 2,
        GenerationGap = 3,
        ContentMismatch = 4,
        PredictionTimeout = 5,
        HostMigration = 6
    }

    /// <summary>Authoritative network time on a 32-bit modular tick plus a Q16 fraction within that tick.</summary>
    public readonly struct AnimationNetworkTimeSnapshot
    {
        public readonly int Tick;
        public readonly ushort FractionQ16;

        public AnimationNetworkTimeSnapshot(int tick, ushort fractionQ16)
        {
            Tick = tick;
            FractionQ16 = fractionQ16;
        }
    }

    /// <summary>
    /// Compact network presentation intent. Time and speed use integer canonical units so every platform decodes the
    /// same values. It contains no Playable, Unity object or bone identity.
    /// </summary>
    public readonly struct AnimationNetworkIntent : IEquatable<AnimationNetworkIntent>
    {
        public readonly uint StreamEpoch;
        public readonly uint IntentGeneration;
        public readonly ulong EntityId;
        public readonly AnimationDefinitionId DefinitionId;
        public readonly int AuthoritativeStartTick;
        public readonly ushort StartTickFractionQ16;
        public readonly uint SpeedQ16;
        public readonly uint SourceCommandId;
        public readonly ushort SectionId;
        public readonly byte WeightQ8;
        public readonly AnimationNetworkIntentOperation Operation;
        public readonly AnimationLoopMode Loop;
        public readonly AnimationNetworkIntentFlags Flags;

        public AnimationNetworkIntent(
            uint streamEpoch,
            uint intentGeneration,
            ulong entityId,
            AnimationDefinitionId definitionId,
            int authoritativeStartTick,
            ushort startTickFractionQ16,
            uint speedQ16,
            uint sourceCommandId,
            ushort sectionId,
            byte weightQ8,
            AnimationNetworkIntentOperation operation,
            AnimationLoopMode loop,
            AnimationNetworkIntentFlags flags)
        {
            StreamEpoch = streamEpoch;
            IntentGeneration = intentGeneration;
            EntityId = entityId;
            DefinitionId = definitionId;
            AuthoritativeStartTick = authoritativeStartTick;
            StartTickFractionQ16 = startTickFractionQ16;
            SpeedQ16 = speedQ16;
            SourceCommandId = sourceCommandId;
            SectionId = sectionId;
            WeightQ8 = weightQ8;
            Operation = operation;
            Loop = loop;
            Flags = flags;
        }

        public bool IsWellFormed => AnimationNetworkMessageValidator.Validate(in this) ==
                                    AnimationNetworkMessageValidationResult.Valid;

        public bool Equals(AnimationNetworkIntent other)
        {
            return StreamEpoch == other.StreamEpoch &&
                   IntentGeneration == other.IntentGeneration &&
                   EntityId == other.EntityId &&
                   DefinitionId == other.DefinitionId &&
                   AuthoritativeStartTick == other.AuthoritativeStartTick &&
                   StartTickFractionQ16 == other.StartTickFractionQ16 &&
                   SpeedQ16 == other.SpeedQ16 &&
                   SourceCommandId == other.SourceCommandId &&
                   SectionId == other.SectionId &&
                   WeightQ8 == other.WeightQ8 &&
                   Operation == other.Operation &&
                   Loop == other.Loop &&
                   Flags == other.Flags;
        }

        public override bool Equals(object obj) => obj is AnimationNetworkIntent other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = (int)StreamEpoch;
                hash = (hash * 397) ^ (int)IntentGeneration;
                hash = (hash * 397) ^ EntityId.GetHashCode();
                hash = (hash * 397) ^ DefinitionId.GetHashCode();
                hash = (hash * 397) ^ AuthoritativeStartTick;
                hash = (hash * 397) ^ StartTickFractionQ16;
                hash = (hash * 397) ^ (int)SpeedQ16;
                hash = (hash * 397) ^ (int)SourceCommandId;
                hash = (hash * 397) ^ SectionId;
                hash = (hash * 397) ^ WeightQ8;
                hash = (hash * 397) ^ (byte)Operation;
                hash = (hash * 397) ^ (byte)Loop;
                hash = (hash * 397) ^ (byte)Flags;
                return hash;
            }
        }

        public static bool operator ==(AnimationNetworkIntent left, AnimationNetworkIntent right) =>
            left.Equals(right);

        public static bool operator !=(AnimationNetworkIntent left, AnimationNetworkIntent right) =>
            !left.Equals(right);
    }

    public readonly struct AnimationNetworkIntentAcknowledgement : IEquatable<AnimationNetworkIntentAcknowledgement>
    {
        public readonly uint StreamEpoch;
        public readonly uint IntentGeneration;
        public readonly ulong EntityId;
        public readonly uint SourceCommandId;
        public readonly int AuthoritativeTick;
        public readonly AnimationNetworkAcknowledgementStatus Status;
        public readonly AnimationNetworkAcknowledgementFlags Flags;

        public AnimationNetworkIntentAcknowledgement(
            uint streamEpoch,
            uint intentGeneration,
            ulong entityId,
            uint sourceCommandId,
            int authoritativeTick,
            AnimationNetworkAcknowledgementStatus status,
            AnimationNetworkAcknowledgementFlags flags)
        {
            StreamEpoch = streamEpoch;
            IntentGeneration = intentGeneration;
            EntityId = entityId;
            SourceCommandId = sourceCommandId;
            AuthoritativeTick = authoritativeTick;
            Status = status;
            Flags = flags;
        }

        public bool IsWellFormed => AnimationNetworkMessageValidator.Validate(in this) ==
                                    AnimationNetworkMessageValidationResult.Valid;

        public bool Equals(AnimationNetworkIntentAcknowledgement other)
        {
            return StreamEpoch == other.StreamEpoch &&
                   IntentGeneration == other.IntentGeneration &&
                   EntityId == other.EntityId &&
                   SourceCommandId == other.SourceCommandId &&
                   AuthoritativeTick == other.AuthoritativeTick &&
                   Status == other.Status &&
                   Flags == other.Flags;
        }

        public override bool Equals(object obj) =>
            obj is AnimationNetworkIntentAcknowledgement other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = (int)StreamEpoch;
                hash = (hash * 397) ^ (int)IntentGeneration;
                hash = (hash * 397) ^ EntityId.GetHashCode();
                hash = (hash * 397) ^ (int)SourceCommandId;
                hash = (hash * 397) ^ AuthoritativeTick;
                hash = (hash * 397) ^ (byte)Status;
                hash = (hash * 397) ^ (byte)Flags;
                return hash;
            }
        }

        public static bool operator ==(
            AnimationNetworkIntentAcknowledgement left,
            AnimationNetworkIntentAcknowledgement right) => left.Equals(right);

        public static bool operator !=(
            AnimationNetworkIntentAcknowledgement left,
            AnimationNetworkIntentAcknowledgement right) => !left.Equals(right);
    }

    public readonly struct AnimationNetworkResyncRequest : IEquatable<AnimationNetworkResyncRequest>
    {
        public readonly uint StreamEpoch;
        public readonly uint RequestSequence;
        public readonly ulong EntityId;
        public readonly uint ObservedIntentGeneration;
        public readonly int ObservedTick;
        public readonly AnimationNetworkResyncReason Reason;

        public AnimationNetworkResyncRequest(
            uint streamEpoch,
            uint requestSequence,
            ulong entityId,
            uint observedIntentGeneration,
            int observedTick,
            AnimationNetworkResyncReason reason)
        {
            StreamEpoch = streamEpoch;
            RequestSequence = requestSequence;
            EntityId = entityId;
            ObservedIntentGeneration = observedIntentGeneration;
            ObservedTick = observedTick;
            Reason = reason;
        }

        public bool IsWellFormed => AnimationNetworkMessageValidator.Validate(in this) ==
                                    AnimationNetworkMessageValidationResult.Valid;

        public bool Equals(AnimationNetworkResyncRequest other)
        {
            return StreamEpoch == other.StreamEpoch &&
                   RequestSequence == other.RequestSequence &&
                   EntityId == other.EntityId &&
                   ObservedIntentGeneration == other.ObservedIntentGeneration &&
                   ObservedTick == other.ObservedTick &&
                   Reason == other.Reason;
        }

        public override bool Equals(object obj) => obj is AnimationNetworkResyncRequest other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = (int)StreamEpoch;
                hash = (hash * 397) ^ (int)RequestSequence;
                hash = (hash * 397) ^ EntityId.GetHashCode();
                hash = (hash * 397) ^ (int)ObservedIntentGeneration;
                hash = (hash * 397) ^ ObservedTick;
                hash = (hash * 397) ^ (byte)Reason;
                return hash;
            }
        }

        public static bool operator ==(AnimationNetworkResyncRequest left, AnimationNetworkResyncRequest right) =>
            left.Equals(right);

        public static bool operator !=(AnimationNetworkResyncRequest left, AnimationNetworkResyncRequest right) =>
            !left.Equals(right);
    }

    public enum AnimationNetworkMessageValidationResult : byte
    {
        Invalid = 0,
        Valid = 1,
        InvalidEpoch = 2,
        InvalidGeneration = 3,
        InvalidEntity = 4,
        InvalidOperation = 5,
        InvalidDefinition = 6,
        InvalidSpeed = 7,
        InvalidWeight = 8,
        InvalidLoop = 9,
        InvalidFlags = 10,
        InvalidCommandCorrelation = 11,
        InvalidStatus = 12,
        InvalidReason = 13
    }

    public static class AnimationNetworkMessageValidator
    {
        private const AnimationNetworkIntentFlags IntentFlagMask = AnimationNetworkIntentFlags.All;
        private const AnimationNetworkAcknowledgementFlags AcknowledgementFlagMask =
            AnimationNetworkAcknowledgementFlags.All;

        public static AnimationNetworkMessageValidationResult Validate(in AnimationNetworkIntent intent)
        {
            if (intent.StreamEpoch == 0u)
                return AnimationNetworkMessageValidationResult.InvalidEpoch;
            if (intent.IntentGeneration == 0u)
                return AnimationNetworkMessageValidationResult.InvalidGeneration;
            if (intent.EntityId == 0UL)
                return AnimationNetworkMessageValidationResult.InvalidEntity;
            if (intent.Operation < AnimationNetworkIntentOperation.Begin ||
                intent.Operation > AnimationNetworkIntentOperation.Resync)
            {
                return AnimationNetworkMessageValidationResult.InvalidOperation;
            }
            if (intent.Loop != AnimationLoopMode.Clamp &&
                intent.Loop != AnimationLoopMode.Loop &&
                intent.Loop != AnimationLoopMode.PingPong)
            {
                return AnimationNetworkMessageValidationResult.InvalidLoop;
            }
            if ((intent.Flags & ~IntentFlagMask) != 0)
                return AnimationNetworkMessageValidationResult.InvalidFlags;
            if (intent.SourceCommandId == 0u)
                return AnimationNetworkMessageValidationResult.InvalidCommandCorrelation;

            bool resyncFlag = (intent.Flags & AnimationNetworkIntentFlags.Resynchronization) != 0;
            if ((intent.Operation == AnimationNetworkIntentOperation.Resync) != resyncFlag)
                return AnimationNetworkMessageValidationResult.InvalidFlags;

            if (intent.Operation == AnimationNetworkIntentOperation.Stop)
            {
                return !intent.DefinitionId.IsValid &&
                       intent.SpeedQ16 == 0u &&
                       intent.WeightQ8 == 0 &&
                       intent.SectionId == 0
                    ? AnimationNetworkMessageValidationResult.Valid
                    : AnimationNetworkMessageValidationResult.InvalidDefinition;
            }

            if (!intent.DefinitionId.IsValid)
                return AnimationNetworkMessageValidationResult.InvalidDefinition;
            if (intent.SpeedQ16 == 0u || intent.SpeedQ16 > AnimationNetworkProtocol.MaximumSpeedQ16)
                return AnimationNetworkMessageValidationResult.InvalidSpeed;
            if (intent.WeightQ8 == 0)
                return AnimationNetworkMessageValidationResult.InvalidWeight;

            return AnimationNetworkMessageValidationResult.Valid;
        }

        public static AnimationNetworkMessageValidationResult Validate(
            in AnimationNetworkIntentAcknowledgement acknowledgement)
        {
            if (acknowledgement.StreamEpoch == 0u)
                return AnimationNetworkMessageValidationResult.InvalidEpoch;
            if (acknowledgement.IntentGeneration == 0u)
                return AnimationNetworkMessageValidationResult.InvalidGeneration;
            if (acknowledgement.EntityId == 0UL)
                return AnimationNetworkMessageValidationResult.InvalidEntity;
            if (acknowledgement.SourceCommandId == 0u)
                return AnimationNetworkMessageValidationResult.InvalidCommandCorrelation;
            if (acknowledgement.Status < AnimationNetworkAcknowledgementStatus.Accepted ||
                acknowledgement.Status > AnimationNetworkAcknowledgementStatus.ResyncRequired)
            {
                return AnimationNetworkMessageValidationResult.InvalidStatus;
            }
            if ((acknowledgement.Flags & ~AcknowledgementFlagMask) != 0)
                return AnimationNetworkMessageValidationResult.InvalidFlags;

            return AnimationNetworkMessageValidationResult.Valid;
        }

        public static AnimationNetworkMessageValidationResult Validate(in AnimationNetworkResyncRequest request)
        {
            if (request.StreamEpoch == 0u)
                return AnimationNetworkMessageValidationResult.InvalidEpoch;
            if (request.RequestSequence == 0u)
                return AnimationNetworkMessageValidationResult.InvalidCommandCorrelation;
            if (request.EntityId == 0UL)
                return AnimationNetworkMessageValidationResult.InvalidEntity;
            if (request.Reason < AnimationNetworkResyncReason.MissingIntent ||
                request.Reason > AnimationNetworkResyncReason.HostMigration)
            {
                return AnimationNetworkMessageValidationResult.InvalidReason;
            }

            return AnimationNetworkMessageValidationResult.Valid;
        }
    }
}
