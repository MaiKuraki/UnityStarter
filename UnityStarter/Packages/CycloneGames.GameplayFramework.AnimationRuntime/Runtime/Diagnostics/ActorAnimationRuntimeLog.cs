using System;
using CycloneGames.Logging;

namespace CycloneGames.GameplayFramework.AnimationRuntime
{
    internal static class ActorAnimationRuntimeLog
    {
        internal const string Category = "CycloneGames.GameplayFramework.AnimationRuntime";

        internal static readonly LogChannel Channel = LogChannel.Create(Category);

        internal static LogChannel Create(ILogWriter logWriter)
        {
            return LogChannel.Create(
                Category,
                logWriter ?? throw new ArgumentNullException(nameof(logWriter)));
        }
    }
}
