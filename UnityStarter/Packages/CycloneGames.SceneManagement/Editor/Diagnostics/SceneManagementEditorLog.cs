using System;
using CycloneGames.Logging;

namespace CycloneGames.SceneManagement.Editor
{
    internal static class SceneManagementEditorLog
    {
        internal const string Category = "CycloneGames.SceneManagement.Editor";

        internal static readonly LogChannel Channel = LogChannel.Create(Category);

        internal static LogChannel Create(ILogWriter logWriter)
        {
            return LogChannel.Create(Category, logWriter ?? throw new ArgumentNullException(nameof(logWriter)));
        }
    }
}
