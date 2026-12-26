using System;
using CycloneGames.Logging;

namespace CycloneGames.UIFramework.Samples.URPComposition
{
    internal static class URPCompositionSampleLog
    {
        internal const string Category = "CycloneGames.UIFramework.Sample.URP";
        internal static readonly LogChannel Channel = LogChannel.Create(Category);

        internal static LogChannel Create(ILogWriter logWriter)
        {
            return LogChannel.Create(
                Category,
                logWriter ?? throw new ArgumentNullException(nameof(logWriter)));
        }
    }
}
