using System;
using CycloneGames.Logging;

namespace CycloneGames.UIFramework.Stage3D
{
    internal static class Stage3DLog
    {
        internal const string Category = "CycloneGames.UIFramework.Stage3D";
        internal static readonly LogChannel Channel = LogChannel.Create(Category);

        internal static LogChannel Create(ILogWriter logWriter)
        {
            return LogChannel.Create(
                Category,
                logWriter ?? throw new ArgumentNullException(nameof(logWriter)));
        }
    }
}
