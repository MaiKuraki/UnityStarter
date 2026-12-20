using System;
using CycloneGames.Logging;

namespace CycloneGames.Networking.LiteNetLib
{
    internal static class NetworkingLiteNetLibAdapterLog
    {
        internal const string Category = "CycloneGames.Networking.Adapter.LiteNetLib";

        internal static readonly LogChannel Channel = LogChannel.Create(Category);

        internal static LogChannel Create(ILogWriter logWriter)
        {
            return LogChannel.Create(
                Category,
                logWriter ?? throw new ArgumentNullException(nameof(logWriter)));
        }
    }
}
