using System;
using CycloneGames.Logging;

namespace CycloneGames.SceneManagement.Samples
{
    internal static class SceneManagementSamplesLog
    {
        internal const string Category = "CycloneGames.SceneManagement.Samples";

        internal static readonly LogChannel Channel = LogChannel.Create(Category);

        internal static LogChannel Create(ILogWriter logWriter)
        {
            return LogChannel.Create(
                Category,
                logWriter ?? throw new ArgumentNullException(nameof(logWriter)));
        }
    }
}
