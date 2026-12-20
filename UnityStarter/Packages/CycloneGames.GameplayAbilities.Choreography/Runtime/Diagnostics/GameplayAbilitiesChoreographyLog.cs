using System;
using CycloneGames.Logging;

namespace CycloneGames.GameplayAbilities.Choreography
{
    internal static class GameplayAbilitiesChoreographyLog
    {
        internal const string Category = "CycloneGames.GameplayAbilities.Choreography";

        internal static readonly LogChannel Channel = LogChannel.Create(Category);

        internal static LogChannel Create(ILogWriter logWriter)
        {
            return LogChannel.Create(
                Category,
                logWriter ?? throw new ArgumentNullException(nameof(logWriter)));
        }
    }
}
